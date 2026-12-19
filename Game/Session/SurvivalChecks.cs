using Godot;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

public partial class Expedition {
    // The opening must work even while switching from an occupied saddle.
    public async Task<int> CheckSurvival(){
        if(!IsTesting)throw new InvalidOperationException();
        int n=0;
        void Check(bool ok,string label){Expect(ok,label);n++;}
        SetPause(false);
        Rebuild(417);
        await Step(5);
        var old=CaptureFrame().Dino;
        Ride(true);
        Tap(Key.H);Tap(Key.L);await Step(6);
        Check(Survival && !IsPaused && !Mounted && Dino==null && DinoId==null && brackenPack==null &&
            Starter==null && !island.HasNode("TimberStore") && !island.HasNode("Bracken"),
            "Switching from a mounted sandbox leaves no starter actor or depot");
        Check(!HasActiveTame && me.Bag.Count==0 && Stock.Parts.Count==0 && MenuTimber==0 &&
            !SelectCargo() && Walker.IsOnFloor(),"No pack, supplies or camp on the new coast");
        Check(field.Spots.Count(p=>p.Shore)==4 && field.Spots.Where(p=>p.Shore).Sum(TimberYield)==16 &&
            PlanFor("saddle").Cost["timber"]==2 && !Known("saddle"),"Four shore sites and a discovery-gated saddle");
        var image=DiskImage().State;
        Check(RecordFormat.Valid(image) && !RecordFormat.Valid(image with {Frame=image.Frame with {Dino=old}}) &&
            !RecordFormat.Valid(image with {Version=6}) && !RecordFormat.Valid(image with {Camp=image.Camp with {Survival=false}}),
            "The save mode, actor roster and resource sites must agree");
        Check(new[]{"follow","wait","mount","home","store","unload"}.All(op=>
            Execute(me,new Operation(op),out _)!=null && Execute(me,new Operation(op,old.Id),out _)!=null),
            "Stale sandbox actions cannot command a missing tame, use a depot or warp home");
        Tap(Key.H);Tap(Key.P);await Step(4);
        Check(Training&&!Survival && Dino!=null && Starter!=null,"A temporary rescue still has its own prepared scene");
        Tap(Key.H);Tap(Key.L);
        Check(Training && IsPaused,"Practice cannot replace a saved world");
        Tap(Key.P);await Step(5);
        Check(!Training && Survival && !IsPaused && WorldId==image.World && Dino==null && !HasActiveTame &&
            RecordFormat.Valid(Snapshot()),"Practice returns to the unmodified survival coast");

        // Exercise the entire refund path at a location inside the former depot radius.
        var site=Stock.Snap(new Vector2(-2,4),false,Piece.FootGate);
        var place=new Operation("place",X:site.Xz.X,Z:site.Xz.Y,Kind:site.Kind);
        FixtureEquip("hammer");
        Check(Execute(me,place,out _)!=null && Stock.Parts.Count==0,"An equipped hammer cannot spend sandbox timber in Survival");
        int supply=site.Cost+4;
        me.Bag["timber"]=supply;
        Issue(place);
        Check(Stock.Parts.Count==1 && Have("timber")==4 && Stock.TimberLeft==0,"The first gate spends only carried timber");
        var gate=Stock.Parts.Single();
        Widen(gate);
        Check(Have("timber")==0 && gate.Site.Kind==Piece.StockGate && Stock.TimberLeft==0,
            "Widening an earned gate draws four more timber");
        Widen(gate);
        Check(Have("timber")==4 && gate.Site.Kind==Piece.FootGate && Stock.TimberLeft==0,
            "Narrowing immediately refunds four to the player");
        Issue(ForPiece("remove",gate));
        Check(Have("timber")==supply && Stock.Parts.Count==0 && Stock.TimberLeft==0 && Stock.Delivered==0 &&
            RecordFormat.Valid(Snapshot()),"Dismantling returns every timber and leaves a valid world");
        Tap(Key.H);Tap(Key.N);Tap(Key.N);await Step(6);
        Check(Survival && Seed==932 && WorldId!=image.World && Have("timber")==0,"Switch seeds without changing mode or taking supplies");
        Tap(Key.H);Tap(Key.L);await Step(5);
        Check(!Survival && !Training && Dino!=null && Starter!=null && HasActiveTame && Stock.TimberLeft==44 && RecordFormat.Valid(Snapshot()),
            "Sandbox still offers Bracken, the gate and the original store");
        return n;
    }

    // Read a disposable mounted playthrough for --shoot only. The real input
    // route that created it is in SurvivalProbe. Do not modify the save.
    public void StudyReturn(string folder){
        if(!IsTesting||string.IsNullOrWhiteSpace(folder))throw new InvalidOperationException();
        using var sample=new WorldStore(folder);
        var demo=sample.Read(417,true)??throw new FileNotFoundException("Missing survival route");
        profile=sample.Profile;
        Rebuild(417,true);LoadDisk(demo);
        if(!Mounted)throw new InvalidOperationException("Expected mounted homecoming");
        lookBack=true;
        SetCamera(-.04f,-.13f);
    }
}
