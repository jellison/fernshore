using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class Expedition {
    PackData brackenPack;
    string cargoId;
    const float PackReach=5.75f;
    readonly record struct Carrier(string Id,string Name,CharacterBody3D Body,HerdPose Animal,string Rider,PackData Pack);
    Carrier Bracken=>new(DinoId,"Bracken",Dino,null,SeatId,brackenPack);
    Carrier CompanionPack(Beast b)=>new(b.State.Id,b.Name,b.Body,b.State,b.State.Rider,b.State.Pack);
    bool Accessible(Member u,Carrier c){
        if(c.Body==null||c.Pack==null||Down(c.Id))return false;
        if(Riding(u))return c.Rider==u.Id && c.Body==RideBody(u);
        return u.Body.Position.DistanceSquaredTo(c.Body.Position)<=PackReach*PackReach &&
            Sight(u,c.Body.Position+Vector3.Up*1.3f);
    }
    Carrier FindPack(string id){
        if(!Survival && id==DinoId)return Bracken;
        foreach(var b in herd)if(b.State.Id==id && b.State.Trait!=null)return CompanionPack(b);
        return default;
    }
    // Lock one identity for the whole menu. A follower walking past an open
    // cargo screen can never redirect a transfer intended for a different tame.
    public string CargoId=>cargoId;
    public bool CanAccessCargo=>NearbyOpen?!Mounted&&NearbyChestCount>0:ChestOpen?ViewedChest!=null:Selected.Body!=null;
    public void ClearCargo(){cargoId=null;preview=default;NearbyOpen=ChestOpen=false;chestPreview=null;}
    public bool SelectCargo(){
        ClearCargo();
        bool Choose(Carrier c){
            if(!Accessible(me,c))return false;
            cargoId=c.Id;return true;
        }
        if(Mounted)return RideHerd(me) is {} mount?Choose(CompanionPack(mount)):!Survival && Choose(Bracken);
        if(Focus?.Site.Kind==Piece.Chest)return OpenChest(FindChest(Focus.Id));
        // A direct hit wins even when a closer companion is following us.
        // canRide alone also matches Bracken behind the camera.
        using var ray=PhysicsRayQueryParameters3D.Create(Camera.Position,
            Camera.Position-Camera.Basis.Z*17,23);
        var hit=GetWorld3D().DirectSpaceState.IntersectRay(ray);
        if(hit.Count!=0){
            var body=hit["collider"].AsGodotObject();
            if(!Survival && body==Dino)return Choose(Bracken);
            foreach(var p in Stock.Parts)if(body==p.Body && p.Site.Kind==Piece.Chest)return OpenChest(p);
            foreach(var b in herd)if(body==b.Body)
                return b.State.Trait!=null && Choose(CompanionPack(b));
        }
        // The inspection system also catches a head outside the collision capsule.
        if(subject!=null)return subject.State.Trait!=null && Choose(CompanionPack(subject));
        float best=float.PositiveInfinity;
        void Consider(Carrier c){
            var offset=c.Body.Position-Walker.Position;
            if(offset.LengthSquared()>=best || Flat(offset).Normalized().Dot(Flat(Facing))<.5f)return;
            if(Choose(c))best=offset.LengthSquared();
        }
        if(!Survival)Consider(Bracken);
        foreach(var b in herd)if(b.State.Trait!=null)Consider(CompanionPack(b));
        return cargoId!=null;
    }
    // The HUD can query a dozen items in the same draw. Test sight once, then
    // recheck independently on the authority for every actual transaction.
    ulong previewFrame=ulong.MaxValue;
    Carrier preview;
    Carrier Selected {
        get {
            if(cargoId==null || ChestOpen)return default;
            ulong frame=Engine.GetProcessFrames();
            if(previewFrame==frame && preview.Id==cargoId && preview.Body!=null)return preview;
            previewFrame=frame;
            var c=FindPack(cargoId);
            return preview=Accessible(me,c)?c:default;
        }
    }
    bool NearStack(Member u)=>!Survival && !Riding(u) && Flat(u.Body.Position).DistanceTo(Camp.Depot)<=6;
    string UnloadProblem(Member u,Carrier c,List<(Segment Chest,int Count)> transfers=null){
        int timber=c.Pack?.Items.GetValueOrDefault("timber")??0;
        if(timber<=0 || c.Pack.Gear==null)return "Load timber first";
        if(Survival)return PlanUnload(u,c,timber,transfers);
        return NearStack(u) && c.Rider==null && Flat(c.Body.Position).DistanceTo(Camp.Depot)<=9
            ?null:"Bring the loaded pack to the stockpile";
    }
    public bool AtStockpile=>NearStack(me);
    public string UnloadHint=>UnloadProblem(me,Selected);
    public bool UnloadReady=>UnloadHint==null;
    public string CargoName=>NearbyOpen?"Nearby chests":ChestOpen?"Timber chest":Selected.Name;
    public bool PackBusy=>Selected.Rider is {} rider && rider!=PlayerId;
    public string Gear=>Selected.Pack?.Gear;
    public int PackCount(string key)=>NearbyOpen?CraftCount(key)-Have(key):(ChestOpen?ViewedChest?.Items:Selected.Pack?.Items)?.GetValueOrDefault(key)??0;
    public int PackWeight=>NearbyOpen?RecipeChests.Sum(c=>Cargo.Weight(c.Items)):(ChestOpen?ViewedChest?.Items:Selected.Pack?.Items) is {} items?Cargo.Weight(items):0;
    public int PackCapacity(string gear)=>NearbyOpen?NearbyChestCount*ChestCapacity:ChestOpen?ChestCapacity:Cargo.Capacity(gear,Selected.Animal);
    public int BagWeight=>Cargo.Weight(me.Bag);
    Beast ActiveHerd {
        get {
            if(me==null)return null;
            if(!Survival)return SeatId==PlayerId?null:RideHerd(me)??herd.Find(b=>b.State.Leader==PlayerId);
            if(RideHerd(me) is {} mount)return mount;
            // Keep the focused tame while inspecting or managing its pack, then
            // prefer our follower. A waiting tame still matters on the trip home.
            Beast focused=null,follower=null,nearest=null;
            float best=float.PositiveInfinity;
            foreach(var b in herd){
                var animal=b.State;
                if(animal.Trait==null || Dead(animal.Id))continue;
                if(animal.Id==cargoId)return b;
                if(subject==b)focused=b;
                if(animal.Leader==PlayerId)follower??=b;
                float distance=Walker.Position.DistanceSquaredTo(b.Body.Position);
                if(distance>=best)continue;
                best=distance;nearest=b;
            }
            return focused??follower??nearest;
        }
    }
    public string ActiveTameId=>ActiveHerd?.State.Id??(Survival?null:DinoId);
    public bool HasActiveTame=>ActiveTameId is {} id && !Dead(id);
    public string ActiveName=>ActiveHerd?.Name??(Survival?"":"Bracken");
    public bool ActiveBlocked=>ActiveTameId is {} id && FollowProblem(id)!=null;
    public bool ShowBrackenCall=>!Survival && !Mounted && SeatId==null && ActiveHerd==null && Inspected?.Trait==null;
    public string ActiveStatus {
        get {
            var b=ActiveHerd;
            if(b==null && Survival)return "";
            var pack=b?.State.Pack??brackenPack;
            int timber=pack.Items.GetValueOrDefault("timber");
            string info=timber>0?"   ·   "+timber+" timber":"";
            if(Mounted)return "Riding   ·   "+Cargo.Kg(Cargo.Weight(pack.Items)+BagWeight)+" / "+
                Cargo.Kg(Cargo.Capacity("saddle",b?.State));
            if(b!=null){
                string state=b.State.Rider!=null?"Ridden":FollowProblem(b.State.Id)!=null?"Blocked":b.State.Leader==PlayerId?"Following":
                    b.State.Leader!=null?"With a friend":"Waiting";
                return state+"   ·   "+Mathf.RoundToInt(Walker.Position.DistanceTo(b.Body.Position))+" m"+info;
            }
            return (SeatId!=null?"Ridden":FollowProblem(DinoId)!=null?"Blocked":Following?"Following":LeaderId!=null?"With a friend":"Waiting")+
                "   ·   "+Mathf.RoundToInt(DinoDistance)+" m";
        }
    }
    public string GearIssue(string gear)=>GearProblem(me,Selected,gear);
    public void Equip(string gear)=>Issue(new Operation("equip",cargoId,Item:gear,Expected:Gear));
    // A mounted rider's bag already counts towards saddle capacity. Shifting
    // items between those two containers keeps the total mass constant.
    static int TransferLimit(Member u,Carrier c,string item,bool toPack){
        if(item==null || c.Pack?.Gear==null || c.Rider!=null && c.Rider!=u.Id)return 0;
        var items=c.Pack.Items;
        var from=toPack?u.Bag:items;
        var to=toPack?items:u.Bag;
        int count=Math.Min(from.GetValueOrDefault(item),Cargo.MaxStack-to.GetValueOrDefault(item));
        if(count<=0)return 0;
        int free=Cargo.Capacity(c.Pack.Gear,c.Animal)-Cargo.Weight(items);
        if(c.Rider!=null)return c.Pack.Gear=="saddle" && Cargo.Weight(u.Bag)<=free ? count:0;
        return toPack?Math.Min(count,Math.Max(0,free)/Cargo.Mass(item)):count;
    }
    public int Transferable(string item,bool toPack)=>NearbyOpen?NearbyLimit(me,RecipeChests,item,toPack):ChestOpen?ChestLimit(me,ViewedChest,item,toPack):TransferLimit(me,Selected,item,toPack);
    // Bind requests to the gear, rider and two stack counts shown at issue time.
    // This uses the existing command field so v3 save files stay compatible.
    static string StackStamp(Member u,Carrier c,string item)=>
        FormattableString.Invariant($"{c.Pack.Gear}|{c.Rider}|{u.Bag.GetValueOrDefault(item)}|{c.Pack.Items.GetValueOrDefault(item)}");
    public void TransferAmount(string kind,bool toPack,int count){
        if(NearbyOpen){
            Issue(new Operation("nearby",Item:kind,Incoming:toPack,Count:count,Expected:NearbyStamp(me,RecipeChests,kind)));
            return;
        }
        if(ChestOpen){
            var chest=ViewedChest;
            if(chest==null || kind==null){Tell("Stand within reach of the chest");return;}
            Issue(new Operation("transfer",chest.Id,Item:kind,Incoming:toPack,Count:count,
                Expected:ChestStamp(me,chest,kind)));
            return;
        }
        var c=Selected;
        if(c.Body==null || kind==null){Tell("Stand within reach of the tame");return;}
        Issue(new Operation("transfer",c.Id,Item:kind,Incoming:toPack,Count:count,
            Expected:StackStamp(me,c,kind)));
    }
    public void Transfer(string kind,bool toPack,bool all)=>TransferAmount(kind,toPack,
        !all?1:toPack?Have(kind):PackCount(kind));
    public void Store(bool deposit,bool all)=>Issue(new Operation("store",Stock.StackId,Incoming:deposit,
        Count:!all?1:deposit?Have("timber"):Stock.TimberLeft));
    public void Unload()=>Issue(new Operation("unload",cargoId,Count:PackCount("timber")));
    static string GearProblem(Member u,Carrier c,string gear){
        if(c.Pack==null)return "Approach a tame";
        if(c.Rider!=null)return "Dismount first";
        if(gear is not (null or "harness" or "saddle"))return "Incompatible equipment";
        if(gear==c.Pack.Gear)return gear==null?"No gear fitted":"Already fitted";
        int excess=Cargo.Weight(c.Pack.Items)-Cargo.Capacity(gear,c.Animal);
        if(excess>0)return "Unload "+Cargo.Kg(excess)+" first";
        if(gear!=null && u.Bag.GetValueOrDefault(gear)==0)return "Craft a "+gear+" first";
        if(c.Pack.Gear!=null && !Cargo.HasRoom(u.Bag,c.Pack.Gear,1))return "Gear stack full";
        return null;
    }
    string CargoAction(Member u,Operation op,out string note){
        note=null;
        if(op.Op=="store"){
            if(op.Id!=Stock.StackId||!NearStack(u))return "Stand beside the camp stockpile";
            int amount=op.Count;
            if(amount is <1 or >Cargo.MaxStack)return "Choose a quantity";
            if(op.Incoming?u.Bag.GetValueOrDefault("timber")<amount:!Cargo.HasRoom(u.Bag,"timber",amount))
                return "Check your satchel";
            if(!Stock.Exchange(op.Incoming?amount:-amount))return "Check stockpile balance";
            Cargo.Add(u.Bag,"timber",op.Incoming?-amount:amount);
            note=(op.Incoming?"Stored ":"Took ")+amount+" timber";
            Changed();return null;
        }
        if(op.Op=="transfer" && FindChest(op.Id) is {} chest)
            return ChestTransfer(u,chest,op,out note);
        var target=FindPack(op.Id);
        if(!Accessible(u,target))return "Stand within reach of the tame";
        if(target.Rider!=null && target.Rider!=u.Id)return "Wait until the rider dismounts";
        var pack=target.Pack;
        if(op.Op=="equip"){
            if(op.Expected!=pack.Gear)return "Equipment changed   ·   Check the pack";
            var error=GearProblem(u,target,op.Item);
            if(error!=null)return error;
            if(op.Item!=null)Cargo.Add(u.Bag,op.Item,-1);
            if(pack.Gear!=null)Cargo.Add(u.Bag,pack.Gear,1);
            pack.Gear=op.Item;
            note=target.Name+"   ·   "+(pack.Gear==null?"Gear returned":Cargo.Label(pack.Gear)+" fitted");
            return null;
        }
        if(pack.Gear==null)return "Fit a harness or saddle first";
        if(op.Op=="unload"){
            int n=pack.Items.GetValueOrDefault("timber");
            if((Survival || op.Count!=0) && n!=op.Count)return "Cargo changed   ·   Check the pack";
            var transfers=Survival?new List<(Segment Chest,int Count)>():null;
            var problem=UnloadProblem(u,target,transfers);
            if(problem!=null)return problem;
            if(Survival){
                foreach(var (destination,amount) in transfers)Cargo.Add(destination.Items,"timber",amount);
                Stock.RecordHaul(n);
                note=target.Name+" delivered "+n+" timber to "+(transfers.Count==1?"a chest":transfers.Count+" chests");
            }else{
                if(!Stock.Exchange(n))return "Stockpile full";
                note=target.Name+" delivered "+n+" timber   ·   "+Stock.TimberLeft+" at camp";
            }
            pack.Items.Remove("timber");
            Changed();return null;
        }
        if(op.Op!="transfer"||op.Item==null||op.Count is <=0 or >Cargo.MaxStack)return "Choose a stack";
        var source=op.Incoming?u.Bag:pack.Items;
        var dest=op.Incoming?pack.Items:u.Bag;
        if(source.GetValueOrDefault(op.Item)<op.Count ||
           op.Expected!=null && op.Expected!=StackStamp(u,target,op.Item))
            return "Stack changed   ·   Check the pack";
        if(!Cargo.HasRoom(dest,op.Item,op.Count))return "Stack full";
        if(op.Count>TransferLimit(u,target,op.Item,op.Incoming))return "Over capacity   ·   Check the load";
        Cargo.Add(source,op.Item,-op.Count);
        Cargo.Add(dest,op.Item,op.Count);
        note=(op.Incoming?"Loaded ":"Took ")+op.Count+" "+Cargo.Label(op.Item);
        return null;
    }
}
