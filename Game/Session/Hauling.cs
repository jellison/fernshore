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
    bool Accessible(Member u,Carrier c)=>c.Body!=null && !Riding(u) &&
        u.Body.Position.DistanceSquaredTo(c.Body.Position)<=PackReach*PackReach &&
        Sight(u,c.Body.Position+Vector3.Up*1.3f);
    Carrier FindPack(string id){
        if(id==DinoId)return Bracken;
        foreach(var b in herd)if(b.State.Id==id && b.State.Trait!=null)return CompanionPack(b);
        return default;
    }
    // Lock one identity for the whole menu. A follower walking past an open
    // cargo screen can never redirect a transfer intended for a different tame.
    public void SelectCargo(){
        cargoId=null;preview=default;
        if(Mounted)return;
        if(subject?.State.Trait!=null && Accessible(me,CompanionPack(subject))){cargoId=subject.State.Id;return;}
        float best=float.PositiveInfinity;
        void Consider(Carrier c){
            float dist=Walker.Position.DistanceTo(c.Body.Position);
            if(dist>=best||!Accessible(me,c))return;
            best=dist;cargoId=c.Id;
        }
        Consider(Bracken);
        foreach(var b in herd)if(b.State.Trait!=null)Consider(CompanionPack(b));
    }
    // The HUD can query a dozen items in the same draw. Test sight once, then
    // recheck independently on the authority for every actual transaction.
    ulong previewFrame=ulong.MaxValue;
    Carrier preview;
    Carrier Selected {
        get {
            ulong frame=Engine.GetProcessFrames();
            if(previewFrame==frame && preview.Id==cargoId && preview.Body!=null)return preview;
            previewFrame=frame;
            var c=FindPack(cargoId);
            return preview=Accessible(me,c)?c:default;
        }
    }
    bool NearStack(Member u)=>!Riding(u) && Flat(u.Body.Position).DistanceTo(Camp.Depot)<=6;
    bool CanUnload(Member u,Carrier c)=>NearStack(u) && c.Rider==null && c.Body!=null &&
        Flat(c.Body.Position).DistanceTo(Camp.Depot)<=9 && c.Pack.Items.GetValueOrDefault("timber")>0;
    public bool AtStockpile=>NearStack(me);
    public bool UnloadReady=>CanUnload(me,Selected);
    public string CargoName=>Selected.Name;
    public bool PackBusy=>Selected.Rider!=null;
    public string Gear=>Selected.Pack?.Gear;
    public int PackCount(string key)=>Selected.Pack?.Items.GetValueOrDefault(key)??0;
    public int PackWeight=>Selected.Pack is {} pack?Cargo.Weight(pack.Items):0;
    public int PackCapacity(string gear)=>Cargo.Capacity(gear,Selected.Animal);
    public int BagWeight=>Cargo.Weight(me.Bag);
    Beast ActiveHerd=>RideHerd(me)??herd.Find(b=>b.State.Leader==PlayerId);
    public string ActiveName=>SeatId==PlayerId?"Bracken":ActiveHerd?.Name??"Bracken";
    public bool ActiveBlocked=>ActiveHerd==null && Blocked;
    public bool ShowBrackenCall=>!Mounted && SeatId==null && ActiveHerd==null && Inspected?.Trait==null;
    public string ActiveStatus {
        get {
            var b=SeatId==PlayerId?null:ActiveHerd;
            var pack=b?.State.Pack??brackenPack;
            int timber=pack.Items.GetValueOrDefault("timber");
            string info=timber>0?"   ·   "+timber+" timber":"";
            if(Mounted)return "Riding   ·   "+Cargo.Kg(Cargo.Weight(pack.Items)+BagWeight)+" / "+
                Cargo.Kg(Cargo.Capacity("saddle",b?.State));
            if(b!=null)return "Following   ·   "+Mathf.RoundToInt(Walker.Position.DistanceTo(b.Body.Position))+" m"+info;
            return (SeatId!=null?"Ridden":Blocked?"Blocked":Following?"Following":LeaderId!=null?"With a friend":"Waiting")+
                "   ·   "+Mathf.RoundToInt(DinoDistance)+" m";
        }
    }
    public string GearIssue(string gear)=>GearProblem(me,Selected,gear);
    public void Equip(string gear)=>Issue(new Operation("equip",cargoId,Item:gear,Expected:Gear));
    public void Transfer(string kind,bool toPack,bool all)=>Issue(new Operation("transfer",cargoId,Item:kind,
        Incoming:toPack,Count:!all?1:toPack?Have(kind):PackCount(kind)));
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
        var target=FindPack(op.Id);
        if(!Accessible(u,target))return "Stand within reach of the tame";
        if(target.Rider!=null)return "Wait until the rider dismounts";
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
            if(!CanUnload(u,target))return "Bring the loaded pack to the stockpile";
            int n=pack.Items["timber"];
            if(op.Count!=0 && n!=op.Count)return "Cargo changed   ·   Check the pack";
            if(!Stock.Exchange(n))return "Stockpile full";
            pack.Items.Remove("timber");
            note=target.Name+" delivered "+n+" timber   ·   "+Stock.TimberLeft+" at camp";
            Changed();return null;
        }
        if(op.Op!="transfer"||op.Item==null||op.Count is <=0 or >Cargo.MaxStack)return "Choose a stack";
        var source=op.Incoming?u.Bag:pack.Items;
        var dest=op.Incoming?pack.Items:u.Bag;
        if(source.GetValueOrDefault(op.Item)<op.Count)return "Stack changed   ·   Check the pack";
        if(!Cargo.HasRoom(dest,op.Item,op.Count))return "Stack full";
        if(op.Incoming && Cargo.Weight(pack.Items)+Cargo.Mass(op.Item)*op.Count>Cargo.Capacity(pack.Gear,target.Animal))
            return "Over capacity   ·   Try moving one";
        Cargo.Add(source,op.Item,-op.Count);
        Cargo.Add(dest,op.Item,op.Count);
        note=(op.Incoming?"Loaded ":"Took ")+op.Count+" "+Cargo.Label(op.Item);
        return null;
    }

    // The camp ledger tracks material in structures even at a distant site.
    // Bring timber in by hand there. Move refunds back into the same satchel.
    int BuildBudget(Member u,Site site)=>u.Bag.GetValueOrDefault("timber")+(Camp.InRange(site)?Stock.TimberLeft:0);
    string BuildFrom(Member u,Site site,int cost,Func<string> build){
        if(cost>BuildBudget(u,site))return Camp.InRange(site)?"Need more timber":"Carry timber here   ·   Outside camp";
        int brought=Camp.InRange(site)?Math.Max(0,cost-Stock.TimberLeft):cost;
        if(brought<0 && !Cargo.HasRoom(u.Bag,"timber",-brought))return "Make room for the refund";
        if(brought>0 && !Stock.Exchange(brought))return "Stockpile full";
        string problem=build();
        if(problem!=null){
            if(brought>0)Stock.Exchange(-brought);
            return problem;
        }
        if(brought<0)Stock.Exchange(brought);
        if(brought!=0)Cargo.Add(u.Bag,"timber",-brought);
        return null;
    }
}
