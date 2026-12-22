using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

public partial class Expedition {
    public async Task<int> CheckTrailTransfer(){
        if(!IsTesting)throw new InvalidOperationException("Use a disposable coast");
        int n=0;
        void Check(bool ok,string label){Expect(ok,label);n++;}
        Rebuild(417,true);SetPause(false);await Step(6);
        me.Bag["timber"]=10;
        FixtureEquip("hammer");
        Issue(new Operation("place",X:3,Z:10,Kind:Piece.Chest));
        Tap(Key.Q);
        var chest=Stock.Parts.Single(p=>p.Site.Kind==Piece.Chest);
        var b=herd[0];var other=herd[1];
        var a=b.State;
        PlaceTestAnimal(b,new(0,4.5f));
        PlaceTestAnimal(other,new(-2.6f,8.3f));
        var pack=a.Pack.Items;
        pack["timber"]=18;pack["reed"]=3;
        me.Bag["stone"]=2;
        SetCamera(Mathf.Pi,0);await Step(3);
        Check(subject==null && !TrailTransfer() && Have("timber")==6,"Looking away cannot choose a nearby animal on the player's behalf");
        await AimAt(b.Body.Position+Vector3.Up*1.32f);
        Check(subject==b && TrailTransferHint=="T   Load 6 timber","The aimed pack wins over a nearer tame and nearby storage");
        Tap(Key.Tab);await Step(2);
        Check(Hud.SatchelOpen && !TrailTransfer() && Have("timber")==6,"Explore transfers leave the inventory shortcut alone");
        Tap(Key.Tab);await Step(3);
        Tap(Key.T);Tap(Key.T);await Step(2);
        Check(!Hud.SatchelOpen && Have("timber")==0 && pack["timber"]==24 && pack["reed"]==3 &&
            Have("stone")==2 && other.State.Pack.Items["timber"]==8 && chest.Items.Count==0,
            "T loads only timber and a double tap cannot reverse the load into a chest");
        await Step(21);
        chest.Items["timber"]=749;
        Check(TrailTransferHint?.Contains("room")==true && TrailTransfer() && pack["timber"]==24 &&
            chest.Items["timber"]==749 && Stock.LargestHaul==0,"A full destination leaves the entire haul in the pack");
        chest.Items.Clear();
        Check(TrailTransferHint?.StartsWith("T   Unload 24")==true,"The storage shortcut appears when both player and pack are close");
        Tap(Key.T);await Step(2);
        Check(!pack.ContainsKey("timber") && chest.Items["timber"]==24 && pack["reed"]==3 &&
            Stock.LargestHaul==24 && !TrailTransfer() && RecordFormat.Valid(Snapshot()),
            "An on-foot unload counts once and leaves a valid survival world");

        me.Bag["timber"]=6;
        int limit=(Cargo.Capacity("harness",a)-Cargo.Weight(pack))/Cargo.Mass("timber");
        pack["timber"]=limit-2;
        Check(TrailTransferHint=="T   Load 2 timber","The shortcut shows the exact amount that fits");
        Tap(Key.T);await Step(3);
        Check(Have("timber")==4 && pack["timber"]==limit && TrailTransferHint?.Contains("full")==true && Cargo.Valid(a.Pack,a),
            "Partial loading preserves the excess and refuses to overfill the harness");
        Danger.Wounds[a.Id]=new Wound{Stage="critical",Hp=0,Until=Seconds+90};
        Check(!TrailTransfer() && Have("timber")==4,"An animal that just collapsed cannot accept cargo");
        Danger.Wounds.Remove(a.Id);
        var friend=RecordFormat.Id();
        a.Leader=friend;
        Check(!TrailTransfer() && Have("timber")==4,"A friend's follower ignores the shortcut");
        a.Leader=null;a.Rider=friend;
        Check(!TrailTransfer() && Have("timber")==4,"Another rider keeps control of their pack");
        a.Rider=null;
        pack.Clear();a.Pack.Gear="saddle";
        Walker.Position=Surface(new(0,11),.04f);
        await AimAt(b.Body.Position+Vector3.Up*1.32f);
        Check(subject==b && TrailTransferHint?.Contains("closer")==true && TrailTransfer() && Have("timber")==4 &&
            pack.Count==0,"Inspecting a distant pack cannot redirect T to a closer one");
        Walker.Position=Surface(new(0,8.3f),.04f);
        await Step(4);
        Check(Seat(me,true,b)==null && TrailTransferHint=="T   Load 4 timber","The rider can stow timber in the selected saddle");
        Tap(Key.T);await Step(23);
        Check(Mounted && Have("timber")==0 && pack["timber"]==4 && TrailTransferHint=="Dismount to unload" &&
            TrailTransfer() && chest.Items["timber"]==24,"Mounted T can load but cannot deliver to a chest");
        Rebuild(417);await Step(4);
        me.Bag["timber"]=6;
        Check(!TrailTransfer() && Have("timber")==6,"Sandbox keeps its stockpile controls");
        return n;
    }
}
