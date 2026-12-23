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
        Rebuild(417,true);await Step(6);
        Check(Survival && !IsPaused && !Mounted && Dino==null && DinoId==null && brackenPack==null &&
            Starter==null && !island.HasNode("TimberStore") && !island.HasNode("Bracken"),
            "Starting Survival after a mounted test leaves no starter actor or depot");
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
        Check(Training&&Survival && Dino==null && Starter==null && HasActiveTame,"A temporary rescue still has its own prepared scene");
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
        Tap(Key.Q);me.Bag.Remove("timber");
        var flower=field.Spots.First(p=>p.Kind=="poppy");
        Walker.Position=Surface(Xz(flower)+Vector2.Down,.05f);
        Check(KitAction(me,new Operation("gather",flower.Id),out _)==null&&Have("poppy")==2&&Have("spear")==0,
            "Duskbells can be gathered by hand");
        me.Bag["reed"]=2;me.Bag["wood"]=1;
        field=field with {Discoveries=field.Discoveries.Union(new[]{"reed","wood"}).ToArray()};
        Craft("pipe");
        Check(Have("pipe")==1&&Have("spear")==0&&Have("reed")==0&&Have("wood")==0,
            "A reed pipe needs only 2 fiber and 1 driftwood");
        var treeId=Enumerable.Range(0,Trees.TreeCount).MinBy(i=>Trees.TreePose(i).Origin.DistanceTo(Walker.Position));
        var tree=ForestTree(treeId);
        Walker.Position=Surface(Xz(tree)+Vector2.Down*1.6f,.05f);
        var chop=new Operation("chop",tree.Id);
        await AimAt(Surface(Xz(tree),1f));
        Check(plant?.Id==tree.Id,"Aiming at a forest trunk selects the tree");
        Check(KitAction(me,chop,out _)!=null&&Have("timber")==0,"Standing trees need an axe");
        me.Bag["axe"]=1;
        Tap(Key.E);await Step(20);
        Check(Have("timber")==0&&Execute(me,chop,out _)!=null,"A stowed axe cannot chop");
        BindSlot(6,"axe");SelectSlot(6);await Step(15);
        var seq=localSeq;
        Tap(Key.E);await Step(20);
        Check(localSeq==seq&&Execute(me,new Operation("gather",tree.Id),out _)!=null&&Have("timber")==0,
            "E does nothing at a tree even with the axe equipped");
        var tool=handGear.GetNode<MeshInstance3D>("InHand");
        var rest=tool.Position;
        var sleeve=handGear.GetNode<MeshInstance3D>("AxeSleeve");
        void Hold(bool down){
            using var button=new InputEventMouseButton{ButtonIndex=MouseButton.Left,Pressed=down};
            Input.ParseInputEvent(button);Input.FlushBufferedEvents();
        }
        for(int hit=1;hit<=4;hit++){
            if(hit==3){Tap(Key.V);await Step(6);Check(plant?.Id==tree.Id,"Tree remains targeted in shoulder view");}
            if(hit%2==1)Hold(true);
            await Step(9);
            var edge=new Vector3(-.14f,0,-.25f);
            var raised=tool.Transform*edge;
            if(hit==1)Check(tool.IsVisibleInTree()&&tool.Position.DistanceTo(rest)>.06f&&Have("timber")==0,
                "First-person axe winds up before timber is awarded");
            if(hit==3)Check(traveler.FindChild("FlintAxe",true,false) is MeshInstance3D axe&&axe.IsVisibleInTree(),
                "Third-person traveler swings the equipped axe");
            if(hit%2==0)Hold(false);
            await Step(10);
            if(hit==1){
                var impact=tool.Transform*edge;
                Check(raised.X-impact.X>.32f&&raised.Y-impact.Y>.16f&&
                    sleeve.Visible&&sleeve.Position.DistanceTo(tool.Transform*HandGear.GripWrist)<.001f&&
                    (sleeve.Transform*new Vector3(0,0,.5f)).Y<-.45f,
                    "Axe sweeps across and down with the sleeve attached through impact");
            }
            Check(Have("timber")==6*hit&&
                Trees.Blocked(tree.X,tree.Z,.01f)==(hit<4),"Tree hit "+hit+" pays timber and updates collision");
            if(hit<4)await Step(17);
            if(hit==2){
                await Step(21);
                Check(Have("timber")==12&&ChopPhase(me)==1,"Release stops automatic chopping");
            }
            if(hit==2){
                var partialSave=RecordFormat.Decode<DiskWorld>(RecordFormat.Encode(DiskImage()));
                Check(RecordFormat.Valid(partialSave.State)&&partialSave.State.Field.Cuts[treeId]==2,
                    "A half-cut tree survives save serialization");
            }
        }
        Check(KitAction(me,chop,out _)!=null&&Have("timber")==24,"A felled tree cannot pay twice");
        var falling=Trees.GetChild<MeshInstance3D>(Trees.GetChildCount()-1);
        await Step(48);
        Check(falling.Basis.Y.Normalized().Dot(Vector3.Up)<.95f,"The tree pivots down from its base");
        await Step(115);
        Check(!GodotObject.IsInstanceValid(falling),"The fallen tree disappears");
        var felledSave=RecordFormat.Decode<DiskWorld>(RecordFormat.Encode(DiskImage()));
        Rebuild(417,true);LoadDisk(felledSave);await Step(4);
        Check(!Trees.Blocked(tree.X,tree.Z,.01f)&&KitAction(me,chop,out _)!=null&&Have("timber")==24,
            "A felled tree stays clear after reload");
        Tap(Key.H);Tap(Key.N);Tap(Key.N);await Step(6);
        Check(Survival && Seed==932 && WorldId!=image.World && Have("timber")==0,"Switch seeds without changing mode or taking supplies");
        Tap(Key.H);Tap(Key.L);await Step(5);
        Check(IsPaused&&Survival&&Seed==932&&Dino==null&&Starter==null&&Stock.TimberLeft==0&&RecordFormat.Valid(Snapshot()),
            "The retired mode shortcut leaves Survival unchanged");
        SetPause(false);
        // Craft through the shortcut, then exercise the real mouse and camera inputs.
        field=field with {Discoveries=new[]{"wood","stone","reed","poppy","timber"}};
        me.Bag=new(){{"wood",3},{"stone",1},{"reed",8},{"poppy",1},{"timber",2}};
        Craft("dart");Craft("saddle");
        Check(Have("dart")==1&&Have("saddle")==1&&Have("spear")==0,
            "Darts and saddles need only their materials");
        Tap(Key.C);Tap(Key.Key1);Tap(Key.Tab);await Step(3);
        Check(Have("spear")==1&&Have("wood")==0&&Have("reed")==0&&Have("stone")==0,
            "Shortcut 1 crafts a spear for one driftwood, fiber and flint");
        BindSlot(0,"spear");SelectSlot(0);
        void SetHunter(float distance){
            hunter.Position=Surface(Flat(Walker.Position)+Vector2.Up*distance+Vector2.Right*(shoulder?.91f:0),.03f);
            hunter.Velocity=Vector3.Zero;Hunt.Pos=new(hunter.Position);
            State("distracted",5);SetCamera(0,-.18f);
        }
        SetHunter(4);await Step(14);
        Click();await Step(38);
        Check(Hunt.Health.Hp==100,"A jab cannot reach a distant hunter");
        SetHunter(2);await Step(4);
        var hand=handGear.GetNode<MeshInstance3D>("InHand");
        var ready=hand.Position;
        Click();await Step(7);
        Check(hand.Position.Z>ready.Z+.06f&&Hunt.Health.Hp==100,"First-person spear draws back before contact");
        Click();await Step(9);
        Check(hand.Position.Z<ready.Z-.30f&&Hunt.Health.Hp==75,"A jab hits once at full extension despite a repeated click");
        await Step(22);
        SetHunter(2);Click();await Step(5);Tap(Key.Q);await Step(33);
        Check(Hunt.Health.Hp==75,"Stowing a spear cancels its pending hit");
        SelectSlot(0);Tap(Key.V);SetHunter(2);await Step(5);
        // The shoulder camera looks along a parallel ray 91 cm to the right.
        Click();await Step(16);
        Check(traveler.FindChild("FlintSpear",true,false) is MeshInstance3D weapon&&weapon.IsVisibleInTree()&&
            Hunt.Health.Hp==50,"Shoulder view shows the spear and hits the aimed hunter");
        for(int i=0;i<2;i++){
            await Step(23);SetHunter(2);Click();await Step(16);
        }
        Check(Hunt.Health.Hp==0&&Hunt.Mode=="distracted"&&Hunt.Target==null,
            "Four spear hits break the hunt and drive off the Utahraptor");
        var saved=RecordFormat.Decode<DiskWorld>(RecordFormat.Encode(DiskImage()));
        Check(RecordFormat.Valid(saved.State)&&saved.State.Frame.Danger.Hunters.Single().Health.Hp==0,
            "Spear equipment and wild health survive save serialization");
        Tap(Key.V);await Step(24);
        var wild=herd[0];
        wild.Body.Position=Surface(Flat(Walker.Position)+Vector2.Up*2,.03f);
        wild.State.Pos=new(wild.Body.Position);
        wild.State.Mood="alert";wild.State.Timer=4;
        SetCamera(0,-.12f);Click();await Step(16);
        Check(wild.State.Health.Hp==75,"A close jab hits a wild grazer");
        FinishTame(wild,"Contented");await Step(23);
        wild.Body.Position=Surface(Flat(Walker.Position)+Vector2.Up*2,.03f);
        wild.State.Pos=new(wild.Body.Position);
        Click();await Step(16);
        Check(wild.State.Health.Hp==75&&!Down(wild.State.Id),"A tamed grazer is protected from spear damage");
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
