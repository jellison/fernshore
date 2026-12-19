using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class Expedition
{
    // Shared chests use the camp's existing edit stream. Item dictionaries are
    // outside the timber ledger until material is actually used on a structure.
    public const int ChestCapacity=3000;  // tenths of a kilogram
    public float StorageReach=>12f;
    public bool ChestOpen {get;private set;}
    public static bool ValidChest(Dictionary<string,int> items)=>
        CoastKit.ValidBag(items) && items.Values.All(n=>n>0) && Cargo.Weight(items)<=ChestCapacity;

    Segment FindChest(string id)=>id==null?null:
        Stock.Parts.Find(p=>p.Site.Kind==Piece.Chest && p.Id==id);
    bool CanReachChest(Member player,Segment chest){
        if(chest==null || Riding(player) || chest.Site.DistanceTo(Flat(player.Body.Position))>5.8f)return false;
        // The ray may end inside the target box. Only another obstacle blocks access.
        using var query=PhysicsRayQueryParameters3D.Create(player.Body.Position+Vector3.Up*1.54f,
            chest.Body.Position+Vector3.Up*.42f,7);
        var hit=GetWorld3D().DirectSpaceState.IntersectRay(query);
        return hit.Count==0 || hit["collider"].AsGodotObject()==chest.Body;
    }
    bool OpenChest(Segment chest){
        if(!CanReachChest(me,chest))return false;
        cargoId=chest.Id;
        ChestOpen=true;
        return true;
    }

    // One sight test per rendered frame, even while drawing every grid cell.
    // Authoritative requests always re-resolve the ID and perform their own test.
    Segment chestPreview;
    ulong chestFrame;
    long chestRevision;
    Segment ViewedChest {
        get {
            if(!ChestOpen)return null;
            var frame=Engine.GetProcessFrames();
            if(chestFrame==frame && chestRevision==Revision && chestPreview?.Id==cargoId)return chestPreview;
            chestRevision=Revision;chestFrame=frame;
            var chest=FindChest(cargoId);
            return chestPreview=CanReachChest(me,chest)?chest:null;
        }
    }

    static int ChestLimit(Member player,Segment chest,string item,bool incoming){
        if(chest==null||item==null)return 0;
        var source=incoming?player.Bag:chest.Items;
        var target=incoming?chest.Items:player.Bag;
        int count=Math.Min(source.GetValueOrDefault(item),Cargo.MaxStack-target.GetValueOrDefault(item));
        if(count<=0 || !incoming)return Math.Max(0,count);
        return Math.Min(count,(ChestCapacity-Cargo.Weight(chest.Items))/Cargo.Mass(item));
    }
    static string ChestStamp(Member player,Segment chest,string item)=>
        FormattableString.Invariant($"chest|{player.Bag.GetValueOrDefault(item)}|{chest.Items.GetValueOrDefault(item)}");
    string ChestTransfer(Member player,Segment chest,Operation op,out string note){
        note=null;
        if(!CanReachChest(player,chest))return "Move closer to the chest";
        if(op.Item==null || op.Count is <=0 or >Cargo.MaxStack)return "Choose a stack";
        if(op.Expected!=ChestStamp(player,chest,op.Item))return "Stack changed   ·   Check the chest";
        if(op.Count>ChestLimit(player,chest,op.Item,op.Incoming))return "Check the stack size and available room";
        int n=op.Incoming?op.Count:-op.Count;
        Cargo.Add(player.Bag,op.Item,-n);
        Cargo.Add(chest.Items,op.Item,n);
        note=(op.Incoming?"Stored ":"Took ")+op.Count+" "+Cargo.Label(op.Item);
        Changed();
        return null;
    }

    // Reach is measured in plan view. The crafting center follows the player.
    // Construction uses the proposed site, so a preview and a host commit agree.
    bool Supplies(Segment p,Vector2 center)=>p.Site.Kind==Piece.Chest &&
        p.Site.Xz.DistanceSquaredTo(center)<=StorageReach*StorageReach;
    // Drawing the recipe list asks for the same ingredients several times.
    // Cache references only for the HUD, never for authoritative transactions.
    readonly List<Segment> recipeChests=new();
    long recipeRevision;
    string recipeCamp;
    Vector2 recipeCenter;
    List<Segment> RecipeChests {
        get {
            if(me==null||Stock==null){recipeChests.Clear();recipeCamp=null;return recipeChests;}
            var center=Flat(me.Body.Position);
            if(Stock.StackId==recipeCamp && Revision==recipeRevision && center==recipeCenter)return recipeChests;
            recipeCenter=center;recipeRevision=Revision;recipeCamp=Stock.StackId;
            recipeChests.Clear();
            foreach(var p in Stock.Parts)if(Supplies(p,center))recipeChests.Add(p);
            return recipeChests;
        }
    }
    public int NearbyChestCount=>RecipeChests.Count;
    public Vector2? NearestChestPosition {
        get {
            if(me==null || Stock==null)return null;
            var center=Flat(me.Body.Position);
            Vector2? nearest=null;
            float best=float.PositiveInfinity;
            foreach(var part in Stock.Parts){
                if(part.Site.Kind!=Piece.Chest)continue;
                float distance=part.Site.Xz.DistanceSquaredTo(center);
                if(distance>=best)continue;
                nearest=part.Site.Xz;
                best=distance;
            }
            return nearest;
        }
    }
    int StoredNear(Vector2 center,string key){
        int count=0;
        foreach(var p in Stock.Parts)if(Supplies(p,center))count+=p.Items.GetValueOrDefault(key);
        return count;
    }
    public int CraftCount(string key){
        int total=Have(key);
        foreach(var chest in RecipeChests)total+=chest.Items.GetValueOrDefault(key);
        return total;
    }
    // Resolve ties consistently, including after serialization and reconnects.
    Segment[] Sources(Vector2 center)=>Stock.Parts.Where(c=>Supplies(c,center))
        .OrderBy(c=>c.Site.Xz.DistanceSquaredTo(center)).ThenBy(c=>c.Id,StringComparer.Ordinal).ToArray();

    // A preview only needs total space. On commit, recheck both positions
    // and allocate the whole load in distance order before moving any timber.
    string PlanUnload(Member u,Carrier pack,int timber,List<(Segment Chest,int Count)> transfers=null){
        if(pack.Rider!=null || Riding(u))return "Dismount to unload";
        var carrier=Flat(pack.Body.Position);
        var player=Flat(u.Body.Position);
        bool nearby=false;
        IEnumerable<Segment> candidates=transfers==null?Stock.Parts:Sources(carrier);
        foreach(var chest in candidates){
            if(!Supplies(chest,carrier) || !Supplies(chest,player))continue;
            nearby=true;
            int room=(ChestCapacity-Cargo.Weight(chest.Items))/Cargo.Mass("timber");
            if(room<=0)continue;
            int n=Math.Min(timber,room);
            transfers?.Add((chest,n));
            timber-=n;
            if(timber==0)return null;
        }
        if(nearby)return "Make room for "+timber+" more timber in nearby chests";
        return Stock.Parts.Exists(p=>p.Site.Kind==Piece.Chest)
            ?"Bring the pack within "+StorageReach+" m of a chest":"Build a timber chest to unload this pack";
    }

    static int TakeUpTo(Dictionary<string,int> bag,string key,int n){
        int amount=Math.Min(n,bag.GetValueOrDefault(key));
        if(amount>0)Cargo.Add(bag,key,-amount);
        return n-amount;
    }
    string CraftFrom(Member player,Recipe plan,out string note){
        note=null;
        var bag=player.Bag;
        var sources=Sources(Flat(player.Body.Position));
        int Available(string key)=>bag.GetValueOrDefault(key)+sources.Sum(c=>c.Items.GetValueOrDefault(key));
        if(plan.NeedsKnife && Available("knife")==0)return "Make a flint knife first";
        if(plan.Product!="dart" && bag.GetValueOrDefault(plan.Product)>0)return "Tool already in your satchel";
        if(!Cargo.HasRoom(bag,plan.Product,1))return "Satchel is full";
        // Validate every ingredient before changing any inventory. This executes
        // serially on the game thread, even for simultaneous guest requests.
        foreach(var (key,n) in plan.Cost)
            if(Available(key)<n)return "Need "+n+" "+Cargo.Label(key);
        bool shared=false;
        foreach(var (key,n) in plan.Cost){
            int left=TakeUpTo(bag,key,n);
            if(left==0)continue;
            shared=true;
            foreach(var source in sources){
                left=TakeUpTo(source.Items,key,left);
                if(left==0)break;
            }
        }
        Cargo.Add(bag,plan.Product,1);
        note="Made   ·   "+plan.Label;
        if(shared)Changed();
        return null;
    }

    int BuildBudget(Member u,Site site)=>u.Bag.GetValueOrDefault("timber")+
        (Stock.SuppliesAt(site)?Stock.TimberLeft:0)+StoredNear(site.Xz,"timber");

    // Stock.Exchange brings external timber across the camp ledger boundary.
    // Reserve it before the edit, but do not debit a chest or the player until
    // the edit succeeds. Changed() is called once by the outer build operation.
    string BuildFrom(Member u,Site site,int cost,Func<string> build){
        bool local=Stock.SuppliesAt(site);
        int external=local?Math.Max(0,cost-Stock.TimberLeft):cost;
        if(external==0)return build();
        var sources=Sources(site.Xz);
        var deltas=new List<(Segment Chest,int Change)>();
        int left=external;
        foreach(var source in sources){
            // Never route a refund into the very chest being dismantled.
            if(site.Kind==Piece.Chest && source.Site==site)continue;
            int amount=left>0?Math.Min(left,source.Items.GetValueOrDefault("timber")):
                -Math.Min(-left,(ChestCapacity-Cargo.Weight(source.Items))/Cargo.Mass("timber"));
            if(amount!=0)deltas.Add((source,-amount));
            left-=amount;
            if(left==0)break;
        }
        if(left>u.Bag.GetValueOrDefault("timber"))return "Need more timber nearby";
        if(left<0 && !Cargo.HasRoom(u.Bag,"timber",-left))return "Make room for the refund";
        if(external>0 && !Stock.Exchange(external))return "Stockpile full";
        var problem=build();
        if(problem!=null){
            if(external>0)Stock.Exchange(-external);
            return problem;
        }
        if(external<0)Stock.Exchange(external);
        foreach(var delta in deltas)Cargo.Add(delta.Chest.Items,"timber",delta.Change);
        if(left!=0)Cargo.Add(u.Bag,"timber",-left);
        return null;
    }
}
