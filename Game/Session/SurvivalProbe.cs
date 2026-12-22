using Godot;
using System;
using System.Linq;
using System.IO;
using System.Threading.Tasks;

// Tools/survival_test.py, survival_haul_test.py and trail_test.py use disposable worlds.
// Movement, gathering, construction and taming use the same controls as FieldProbe.
public partial class Expedition {
    async void SurvivalProbe(string mode){
        bool trailRun=mode=="survival-trail",hauling=trailRun || mode=="survival-haul";
        string shots=trailRun && DisplayServer.GetName()!="headless"?OS.GetEnvironment("FERNSHORE_TRAIL_SHOTS"):null;
        bool capture=!string.IsNullOrEmpty(shots);
        bool clip=capture && OS.GetCmdlineUserArgs().Contains("--trail-film");
        bool filming=false;
        int frameIndex=0;
        void ChooseFrame(){if(filming)RenderingServer.RenderLoopEnabled=(frameIndex++%2)==0;}
        void SaveFrame(){
            if(!filming)return;
            using var frame=GetViewport().GetTexture().GetImage();
            string path=Path.Combine(shots,$"run{frameIndex/2:000}.jpg");
            if(frame.SaveJpg(path,.977f)!=Error.Ok)throw new IOException(path);
        }
        try{
            if(capture){
                Directory.CreateDirectory(shots);
                RenderingServer.RenderLoopEnabled=false;
            }
            await Step(8);
            var b=herd[0];var a=b.State;
            var chest=new Vector2(3,10);
            var shelter=new Vector2(-4,5);
            Expect(Survival&&DinoId==null&&Starter==null&&Stock.Survival&&Stock.TimberLeft==0,
                "Survival coast has no starter mount, gate or free timber");
            if(mode=="survival-delivered"){
                Expect(a.Leader==PlayerId&&a.Pack.Gear=="harness"&&a.Pack.Items.Count==0&&
                    Stock.LargestHaul==24&&Stock.Parts.Single(p=>p.Site.Kind==Piece.Chest).Items["timber"]==24,
                    "Restored the follower, empty harness and complete inland delivery");
            }else if(mode=="survival-resume"){
                Expect(Mounted&&a.Rider==PlayerId&&a.Pack.Gear=="saddle"&&a.Pack.Items["timber"]==2,
                    "Restored the earned mount, saddle, rider and cargo");
                Expect(Stock.Parts.Count==2&&Stock.Sheltered(shelter)&&Known("saddle")&&SlotItem(7)=="axe",
                    "Shelter, discoveries and hotbar survived restart");
                Tap(Key.E);await Step(4);
                Expect(!Mounted&&a.Rider==null&&Walker.CollisionLayer!=0,"Returned to foot beside the earned tame");
                await AimAt(b.Body.Position+Vector3.Up*1.32f);Tap(Key.F);await Step(3);
                Expect(Hud.PackOpen&&CargoId==a.Id&&UnloadReady,"The pack is within range of the restored chest");
                Unload();await Step(3);
                Expect(PackCount("timber")==0&&Stock.Parts.Single(p=>p.Site.Kind==Piece.Chest).Items["timber"]==2&&
                    Stock.LargestHaul==2,"Unloaded both timber into the chest after restart");
                Tap(Key.Tab);
            }else{
                Expect(Stock.Parts.Count==0&&me.Bag.Count==0&&field.Discoveries.Length==0&&
                    herd.Count==4&&TameCount==0&&field.Spots.Count(p=>p.Shore)==4,
                    "Empty hands, bare ground, four shore windfalls and four wild Parasaurs");
                if(mode!="survival-new"){
                    if(!hauling && mode is not ("survival-calm" or "survival-dart"))throw new ArgumentException(mode);
                    // These two disposable routes need an uninterrupted start.
                    // Let the hunter rest while the player prepares a dart on
                    // 932 or brings a pack to the encounter on 417.
                    if(trailRun||mode=="survival-dart"){
                        State("distracted",65);
                        GD.Print("FIXTURE  Resting Utahraptor at its natural spawn for 65 seconds");
                    }
                    await Landfall();
                    if(mode=="survival-dart")await Sedate();
                    else await CalmTame(b);
                    if(hauling)await Haul();
                    else await RideHome();
                }
            }
            Expect(SaveWorld(),"Saved the survival coast");
            RequestExit();

            // Draw one ordinary player view at the current simulation time.
            // Captures never reposition the camera, animals or player.
            async Task View(string name){
                if(!capture)return;
                RenderingServer.RenderLoopEnabled=true;
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var frame=GetViewport().GetTexture().GetImage();
                string path=Path.Combine(shots,name+".png");
                if(frame.SavePng(path)!=Error.Ok)throw new IOException(path);
                if(!filming)RenderingServer.RenderLoopEnabled=false;
            }

            // Find actual seed-specific sites, with no dependency on patch IDs
            // or the order that the generator happened to append resources.
            int Plot(string kind,float x,float z)=>Enumerable.Range(0,field.Spots.Length)
                .Where(i=>field.Spots[i].Kind==kind).MinBy(i=>Xz(field.Spots[i]).DistanceSquaredTo(new(x,z)));
            void Hover(string item){
                using var pointer=new InputEventMouseMotion{Position=Hud.GridItem(item).GetCenter()};
                Hud.InventoryInput(pointer);
            }
            async Task Build(Key key,Piece kind,Vector2 center){
                if(SlotItem(0)!="hammer")await WieldFromBag("hammer",Key.Key1);
                else { Tap(Key.Key1);await Step(3); }
                Click(MouseButton.Right);
                Expect(HeldItem=="hammer"&&Hud.BuildOpen,"Hammer opens the build menu with right click");
                Tap(key);await AimAt(Surface(center));
                Expect(Valid&&Proposal.Kind==kind&&Proposal.Xz==center,"Snapped "+kind+" with enough nearby timber");
                Click();await Step(4);Tap(Key.Q);await Step(3);
                Expect(HeldItem==null&&Mode==Tool.Explore&&Stock.Parts.Any(p=>p.Site.Kind==kind&&p.Site.Xz==center)&&Have("timber")==0,
                    "Built "+kind+" from harvested timber");
            }
            async Task Landfall(){
                await Pick(Plot("wood",-2.65f,6.2f));
                await Walk(new(-4,5.3f));await Pick(Plot("stone",-5.6f,5.4f));
                await Pick(Plot("wood",-6,7.8f));
                await Walk(new(-5.4f,3.3f));await Pick(Plot("reed",-7,2.1f));
                await Walk(new(-2.45f,2.25f));await Pick(Plot("bloom",-3.2f,.26f));
                int first=Plot("timber",4,5);
                await Walk(new(4,7.25f));await AimAt(Surface(Xz(field.Spots[first]),.22f));
                Expect(plant?.Id==field.Spots[first].Id&&Known("axe")&&!Known("saddle"),
                    "Local driftwood, flint and fiber leave the saddle undiscovered");
                Tap(Key.E);await Step(3);
                Expect(Have("timber")==0&&patchArt[first].Gatherable,"Bare hands cannot harvest a windfall");
                Tap(Key.C);Tap(Key.Key6);Tap(Key.Key8);Tap(Key.Tab);await Step(3);
                Expect(Have("axe")==1&&Have("hoe")==1&&Have("stone")==0&&Have("wood")==2,
                    "Crafted an axe and a hoe from foraged supplies");
                await Walk(new(5.6f,6.7f));await Pick(Plot("stone",8,5.5f));
                if(!hauling)await Pick(Plot("wood",5.5f,8.1f));
                Tap(Key.C);Tap(Key.Key7);Tap(Key.Tab);await Step(3);
                Expect(Have("hammer")==1&&Have("stone")==1&&Have("wood")== (hauling?1:3),
                    "Hammer consumed one flint and one driftwood");
                await Walk(new(4,7.25f));
                await WieldFromBag("axe",Key.Key8);
                await Pick(first);
                Expect(Known("saddle")&&Have("timber")==4&&BagWeight<=Cargo.Limit,
                    "A first cut unlocks the saddle and yields a portable bundle");
                await Build(Key.Key0,Piece.Chest,chest);
                await Walk(new(5.5f,1.5f));await Pick(Plot("timber",7,0));
                await Walk(new(3,7.4f));await AimAt(Surface(chest,.4f));
                Tap(Key.F);await Step(3);
                Expect(Hud.ChestOpen,"Opened the chest in the world");
                Hover("timber");Tap(Key.T);await Step(2);
                Expect(Have("timber")==0&&PackCount("timber")==4,"Stored the second bundle in the chest");
                Tap(Key.Tab);await Step(3);
                await Walk(new(-6,9));await Pick(Plot("timber",-8,9));
                await Build(Key.Key6,Piece.Shelter,shelter);
                Expect(Stock.Sheltered(shelter)&&Stock.Parts.Single(p=>p.Site.Kind==Piece.Chest).Items.Count==0,
                    "Shelter consumed four carried and four stored timber");
                await View("Shelter");
                // Walk around the shelter's side to the last coastal windfall.
                await Walk(new(-7.6f,2));await Walk(new(-6.3f,-3.5f));
                if(hauling){
                    Tap(Key.C);Tap(Key.Key4);Tap(Key.Tab);await Step(3);
                    Expect(Have("harness")==1&&Have("reed")==0&&Have("timber")==0,
                        "Made a pack harness and left the fourth shore windfall untouched");
                    await Walk(new(-2,-7));
                    return;
                }
                await Pick(Plot("timber",-5,-5));
                if(mode=="survival-dart")await Pick(Plot("reed",-8.3f,-3.7f));
                await Walk(new(-6,-6.8f));await Pick(Plot("reed",-8.1f,-8.4f));
                Tap(Key.C);Tap(Key.Key5);Tap(Key.Tab);await Step(3);
                Expect(Have("saddle")==1&&Have("wood")==1&&
                    Have("reed")== (mode=="survival-dart"?3:0)&&Have("timber")==2&&Have("hoe")==1,
                    "Saddle consumes two driftwood, six fiber and two timber, keeping the hoe");
            }
            async Task Sedate(){
                await Pick(Plot("poppy",-5.4f,-7.6f));
                Tap(Key.C);Tap(Key.Key2);Tap(Key.Key3);Tap(Key.Tab);await Step(3);
                Expect(Have("pipe")==1&&Have("dart")==1&&Have("reed")==0,"Crafted a pipe and a single dart");
                await Walk(b.Pos+Vector2.Down*8.5f);
                await WieldFromBag("pipe",Key.Key7);
                await AimAt(b.Body.Position+Vector3.Up*1.35f);
                Expect(subject==b&&ShotReady,"Clear shot on a wild Parasaur");
                Click();await Step(3);Tap(Key.Key7);
                Expect(a.Mood=="resting"&&Have("dart")==0,"Used exactly one dart");
                await Walk(b.Pos+Vector2.Down*3.25f);
                await Step(500);await AimAt(b.Body.Position+Vector3.Up);
                Tap(Key.E);await Step(4);
                Expect(a.Trait=="Resilient"&&Have("bloom")==2,"Guarded and fed the sleeping Parasaur");
            }
            async Task Haul(){
                Vector2 Trail(float z)=>new(Land.Trail(z),z);
                Vector2[] trail={Trail(-14),new(1.6f,-22),Trail(-29),Trail(-35),Trail(-40)};
                var logs=Enumerable.Range(0,field.Spots.Length)
                    .Where(i=>field.Spots[i] is {Kind:"timber",Shore:false})
                    .OrderByDescending(i=>field.Spots[i].Z).ToArray();
                async Task AimHauler(){
                    var target=b.Body.Position+Vector3.Up*1.37f;
                    if(!shoulder){await AimAt(target);return;}
                    // The trunk remains targetable after the first cut. Center the
                    // offset shoulder ray on the pack instead of aiming from the eyes.
                    var delta=target-(Walker.Position+Vector3.Up*1.65f);
                    float range=Flat(delta).Length();
                    float swing=Mathf.Asin(Mathf.Min(1,.91f/range));
                    SetCamera(Face(Flat(delta))+swing,Mathf.Atan2(delta.Y,range*Mathf.Cos(swing)));
                    await Step(3);
                }
                async Task OpenPack(){
                    await AimAt(b.Body.Position+Vector3.Up*1.35f);Tap(Key.F);await Step(3);
                    Expect(Hud.PackOpen&&CargoId==a.Id,"Opened "+b.Name+"'s pack on the trail");
                }
                Expect(logs.Length==4&&!baselineRun,"Located four inland windfalls with live wildlife");
                await AimAt(b.Body.Position+Vector3.Up*1.32f);
                await View("Companion");
                Tap(Key.J);await Step(3);await OpenPack();Equip("harness");
                Expect(a.Leader==PlayerId&&Gear=="harness"&&Have("harness")==0,"Fitted the harness and called the follower");
                Tap(Key.Tab);
                foreach(var point in trail)await Walk(point);
                for(int i=0;i<logs.Length;i++){
                    var log=field.Spots[logs[i]];
                    await Walk(new((log.X+Land.Trail(log.Z))*.5f,log.Z+1.85f));await Step(65);
                    await Pick(logs[i]);
                    if(trailRun){
                        // Use the shoulder view on the first pickup and the
                        // return leg. Switch back to first person for danger.
                        if(i is 0 or 3)Tap(Key.V);
                        await AimHauler();
                        Expect(subject==b && !Hud.SatchelOpen && TrailTransferHint?.StartsWith("T ")==true,
                            "The selected hauler offers a field transfer");
                        if(i==0 && capture){
                            await View("Load");
                            Tap(Key.H);Tap(Key.J);await Step(3);
                            await View("Notes");
                            Tap(Key.Escape);await Step(2);
                        }
                        Tap(Key.T);await Step(3);
                        Expect(!Hud.SatchelOpen && a.Pack.Items["timber"]==6*(i+1) && Have("timber")==0,
                            "T loaded inland bundle "+(i+1)+" without opening inventory");
                        if(i==0){
                            await View("Next");
                            Tap(Key.V);
                        }
                        if(i==1){
                            // Wait for normal perception to select the prey.
                            // The hunter's rest expires on the simulation clock.
                            for(int n=0;n<65*60 && Hunt.Mode is "distracted" or "patrol";n++)await Step();
                            if(clip){
                                filming=true;
                                GetTree().ProcessFrame+=ChooseFrame;
                                RenderingServer.FramePostDraw+=SaveFrame;
                            }
                            try{await Evade();}
                            finally{
                                if(clip){
                                    GetTree().ProcessFrame-=ChooseFrame;
                                    RenderingServer.FramePostDraw-=SaveFrame;
                                    filming=false;RenderingServer.RenderLoopEnabled=false;
                                }
                            }
                        }
                        if(i==3)await View("FullPack");
                    }else{
                        await OpenPack();Hover("timber");Tap(Key.T);await Step(3);
                        Expect(PackCount("timber")==6*(i+1)&&Have("timber")==0,"Loaded inland bundle "+(i+1));
                        Tap(Key.Tab);
                    }
                }
                // Step past the follower before turning back down the trail.
                var here=Flat(Walker.Position);
                await Walk(here+new Vector2(here.X>=b.Pos.X?2.4f:-2.4f,0));
                await Walk(Trail(-50));await Walk(Trail(-45));
                foreach(var point in trail.Reverse())await Walk(point);
                await Walk(new(0,-3));await Walk(new(2,7));await Step(105);
                if(trailRun){
                    await AimHauler();
                    Expect(subject==b && a.Leader==PlayerId && !Hud.SatchelOpen &&
                        a.Pack.Items["timber"]==24 && Stock.LargestHaul==0 && TrailTransferHint?.StartsWith("T ")==true,
                        "Returned with the loaded follower and a valid unload destination");
                    await View("Arrival");
                    Tap(Key.T);await Step(3);
                    Expect(!Hud.SatchelOpen && a.Pack.Items.Count==0 && Stock.LargestHaul==24 &&
                        Stock.Parts.Single(p=>p.Site.Kind==Piece.Chest).Items["timber"]==24,
                        "T delivered the entire pack to the built chest");
                    await View("Delivery");
                    return;
                }
                await OpenPack();
                Expect(a.Leader==PlayerId&&UnloadReady&&PackCount("timber")==24&&Stock.LargestHaul==0,
                    "Returned to the chest with the full harness");
                Unload();await Step(3);
                Expect(PackCount("timber")==0&&Stock.Parts.Single(p=>p.Site.Kind==Piece.Chest).Items["timber"]==24&&
                    Stock.LargestHaul==24,"Delivered 24 timber into the hand-built chest in a single trip");
                Tap(Key.Tab);
            }
            // Timber in the pack makes this follower easier to detect. Keep moving only after the hunter loses interest.
            async Task Evade(){
                await AimAt(hunter.Position+Vector3.Up);
                Expect(Hunt.Target==a.Id && Hunt.Mode is "warning" or "chase",
                    "The Utahraptor spots the laden follower as it resumes roaming");
                await View("Pursuit");
                Tap(Key.Z);await Step(3);
                Expect(Hunt.Target==PlayerId && Hunt.Mode=="chase","Z draws pursuit away from the half-full pack");
                for(int turn=0;turn<2;turn++){
                    for(int n=0;n<300 && Hunt.Mode is "chase" or "recover";n++)await Step();
                    Expect(Hunt.Mode=="windup" && Hunt.Target==PlayerId,"The predator commits to the player");
                    await AimAt(hunter.Position+Vector3.Up);
                    for(int n=0;n<45 && Hunt.Time>.17f;n++)await Step();
                    if(turn==0)await View("Dodge");
                    Input.ActionPress("walk_a");
                    try{Tap(Key.Ctrl);await Step(9);}finally{Input.ActionRelease("walk_a");}
                    for(int n=0;n<60 && Hunt.Mode is "windup" or "lunge";n++)await Step();
                    Expect(Hunt.Misses==turn+1 && Health==100 && DodgeCooldown>0,
                        "A timed left dodge avoids strike "+(turn+1));
                }
                for(int n=0;n<130 && Hunt.Mode=="recover";n++)await Step();
                Expect(Hunt.Mode=="distracted" && Hunt.Target==null && a.Leader==PlayerId &&
                    !Down(a.Id) && a.Pack.Items["timber"]==12 && Have("timber")==0,
                    "The hunter breaks off with both bundles safe and the follow order intact");
            }
            async Task RideHome(){
                await AimAt(b.Body.Position+Vector3.Up*1.32f);
                Tap(Key.E);await Step(4);
                Expect(!Mounted&&a.Rider==null&&Notice.Contains("saddle"),"Carrying a saddle is insufficient to ride");
                Tap(Key.F);await Step(3);
                Expect(Hud.PackOpen&&CargoId==a.Id,"Opened the newly earned tame's inventory");
                Equip("saddle");await Step(3);
                Hover("timber");Tap(Key.T);await Step(3);
                Expect(Gear=="saddle"&&Have("saddle")==0&&PackCount("timber")==2&&Have("timber")==0,
                    "Fitted the saddle and loaded the remaining timber");
                Tap(Key.Tab);await Step(3);Tap(Key.E);await Step(4);
                Expect(Mounted&&a.Rider==PlayerId,"Mounted "+b.Name);
                var start=b.Pos;
                await Walk(new(0,-3));await Walk(new(2,5));
                Expect(b.Pos.Y>start.Y+10&&Flat(Walker.Position).DistanceTo(b.Pos)<.1f&&b.Pos.DistanceTo(chest)<StorageReach,
                    "Rode back to camp carrying the last of the harvested timber");
            }
        }catch(Exception e){GD.PrintErr("FAIL  "+e);RequestExit(1);}
        finally{if(capture)RenderingServer.RenderLoopEnabled=true;}
    }
}
