using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;
using static CoastKit;

// Tools/acquisition_test.py and Tools/haul_test.py use disposable profiles.
// Walk, gather, craft, tame and ride through controls. Pack actions use the
// same callbacks as the cargo panel after opening it with the keyboard.
public partial class Expedition {
    // Shared input and movement controls for the field and survival runs.
    async Task Step(int n=1){
        for(int i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
    }
    void Expect(bool ok,string message){
        if(!ok)throw new InvalidOperationException($"{message} | {Walker.Position} | {Hint} | {Notice} | {(herd.Count>0?herd[0].State.Mood:"no animals")}");
        GD.Print("PASS  "+message);
    }
    void Tap(Key k){
        foreach(bool pressed in new[]{true,false}){
            using var e=new InputEventKey{Keycode=k,PhysicalKeycode=k,Pressed=pressed};
            Input.ParseInputEvent(e);Input.FlushBufferedEvents();
        }
    }
    async Task AimAt(Vector3 p){
        var delta=p-(Walker.Position+Vector3.Up*1.65f);
        SetCamera(Face(Flat(delta)),Mathf.Atan2(delta.Y,Flat(delta).Length()));
        await Step(3);
    }
    async Task Walk(Vector2 target){
        int limit=380;
        Input.ActionPress("walk_w");
        while(Flat(Walker.Position).DistanceTo(target)>.43f && --limit>0){
            SetCamera(Face(target-Flat(Walker.Position)),-.03f);
            await Step();
        }
        Input.ActionRelease("walk_w");
        await Step(16);
        if(limit<=0)throw new Exception($"Path blocked going to {target} from {Walker.Position}. Animals: "+string.Join(", ",herd.Select(b=>b.Pos)));
    }
    void Click(MouseButton button=MouseButton.Left){
        foreach(bool down in new[]{true,false}){
            using var click=new InputEventMouseButton{ButtonIndex=button,Pressed=down};
            Input.ParseInputEvent(click);Input.FlushBufferedEvents();
        }
    }
    // Exercise the bag UI rather than manufacturing a belt entry. Guests
    // wait for the host to replicate the binding before using the slot.
    async Task WieldFromBag(string item,Key key){
        int slot=(int)key-(int)Key.Key1;
        Tap(Key.Tab);await Step(2);
        using(var pointer=new InputEventMouseMotion{Position=Hud.GridItem(item).GetCenter()})Hud.InventoryInput(pointer);
        Tap(key);Tap(Key.Tab);
        for(int i=0;i<240 && SlotItem(slot)!=item;i++)await Step();
        Expect(SlotItem(slot)==item,"Assigned "+item+" on the hotbar");
        Tap(key);await Step(3);
        for(int i=0;i<240 && HeldItem!=item;i++)await Step();
        Expect(HeldItem==item,"Equipped "+item);
    }
    async Task CalmTame(Beast b){
        var a=b.State;
        for(int i=1;i<=3;i++){
            await Walk(b.Pos+Vector2.Down*4.7f);
            await Step(70);
            await AimAt(b.Body.Position+Vector3.Up*1.35f);
            Expect(subject==b&&a.Mood=="graze","Reading a calm animal for offer "+i);
            Tap(Key.E);await Step(5);
            Expect(a.Mood=="approach"&&Have("bloom")==4-i,"Food remains in hand until approach "+i);
            await Step(160);
            Expect(a.Trust==i && Have("bloom")==3-i,"Accepted offering "+i+" exactly once");
        }
        Expect(a.Trait=="Contented","Three calm approaches earn Contented");
    }
    async Task Pick(int index){
        var spot=field.Spots[index];
        await AimAt(Surface(Xz(spot),spot.Shore||spot.Kind is "wood" or "stone"?.22f:.63f));
        Expect(plant?.Id==spot.Id,"Can identify "+Materials[spot.Kind].Label+" on foot");
        int n=Have(spot.Kind);
        if(spot.Kind=="timber"){
            if(HeldItem!="axe")await WieldFromBag("axe",Key.Key8);
            Click();await Step(20);
        }else{Tap(Key.E);await Step(3);}
        Expect(Known(spot.Kind)&&Have(spot.Kind)==n+(spot.Shore?4:Materials[spot.Kind].Yield) && patchArt[index].Gatherable==(spot.Kind=="timber"),
            "Gathered "+spot.Kind+" once and learned the material");
    }
    async void ProbeField(string mode){
        try{
            await Step(8);
            var b=herd[0];var a=b.State;
            // Follow the same bends in the generated trail on both runs.
            Vector2 Trail(float z)=>new(Land.Trail(z),z);
            Vector2[] route={new(-2,-7),Trail(-14),new(1.6f,-22),Trail(-29),Trail(-35),Trail(-40)};
            var windfalls=Enumerable.Range(0,field.Spots.Length)
                .Where(i=>field.Spots[i].Kind=="timber").OrderByDescending(i=>field.Spots[i].Z).Take(4).ToArray();
            async Task TimberRun(bool alone){
                Expect(windfalls.Length==4,"Found four inland windfalls");
                for(int i=0;i<4;i++){
                    if(alone||i==0)foreach(var v in route)await Walk(v);
                    var s=field.Spots[windfalls[i]];
                    await Walk(new((s.X+Land.Trail(s.Z))*.5f,s.Z+1.85f));
                    await Step(65);
                    await Pick(windfalls[i]);
                    if(alone){
                        Expect(BagWeight<=Cargo.Limit&&BagWeight+18*Cargo.Mass("timber")<=Cargo.Limit,"A full run fits in the satchel");
                        await HomeTrail();
                        Tap(Key.Tab);
                        Expect(Hud.SatchelOpen&&!Hud.PackOpen&&!Hud.Crafting&&!IsPaused&&AtStockpile,
                            "Tab opens personal inventory by the stockpile without pausing");
                        Store(true,true);Tap(Key.Tab);
                        Expect(!Hud.SatchelOpen&&!IsPaused&&Have("timber")==0&&Stock.TimberLeft==40+6*(i+1),"On-foot delivery "+(i+1));
                        if(i<3)await Walk(new(-2,3));
                    }else{
                        await OpenPack();
                        Transfer("timber",true,true);
                        Expect(PackCount("timber")==6*(i+1)&&Have("timber")==0,"Loaded bundle "+(i+1)+" onto "+b.Name);
                        if(i==3){
                            Equip("saddle");
                            Expect(Gear=="saddle","A loaded saddle holds 24 timber");
                            Equip("harness");
                            Equip(null);
                            Expect(Gear=="harness"&&PackCount("timber")==24&&Have("saddle")==1&&Have("harness")==0,
                                "Swapping gear and attempting to strip a loaded harness preserves equipment and cargo");
                        }
                        Tap(Key.Tab);
                    }
                }
            }
            async Task HomeTrail(){
                // Return on the trail centreline, then pass through the gate.
                if(Walker.Position.Z < -52)await Walk(Trail(-50));
                if(Walker.Position.Z < -47)await Walk(Trail(-45));
                foreach(var v in route.Reverse())await Walk(v);
                await Walk(new(-2,3));await Walk(new(.5f,7));await Step(105);
            }
            async Task OpenPack(){
                await AimAt(b.Body.Position+Vector3.Up*1.35f);
                Tap(Key.F);await Step(2);
                Expect(Hud.SatchelOpen&&Hud.PackOpen&&!Hud.Crafting&&!IsPaused&&CargoName==b.Name,
                    "F opens both inventories for "+b.Name+" without pausing");
            }
            async Task OpenPassage(){
                await WieldFromBag("hammer",Key.Key1);
                await AimAt(Surface(new(-2,-3),1.65f));
                Tap(Key.R);await Step(4);Tap(Key.Q);await Step(3);
                Expect(HeldItem==null && Starter.Site.Kind==Piece.StockGate,"Widened gate with the hammer and stowed it");
                Tap(Key.E);await Step(16);
                Expect(Starter.Open && Stock.TimberLeft==40,"Walkable route through widened gate");
            }
            if(mode=="field-new"){
                Expect(herd.Count==4 && TameCount==0 && me.Bag.Count==0 && field.Discoveries.Length==0,"Four distinct wild animals and empty hands");
            }else if(mode=="field-rider"){
                Expect(Mounted&&a.Rider==PlayerId&&a.Pack.Gear=="saddle"&&Stock.TimberLeft==64,"Restart restores the earned mount and all 24 delivered timber");
                Tap(Key.E);await Step(4);
                Expect(!Mounted&&a.Rider==null&&Walker.CollisionLayer!=0,"Dismount restores the player after reload");
            }else if(mode=="field-return"){
                await OpenPack();
                Expect(Gear=="harness"&&PackCount("timber")==24&&a.Leader==PlayerId&&Stock.TimberLeft==40,
                    "Restart kept the loaded harness, follower and distant camp balances");
                Tap(Key.Tab);await Step(3);
                // Step to the side of the follower before turning back.
                var here=Flat(Walker.Position);
                await Walk(here+new Vector2(here.X>=b.Pos.X?2.4f:-2.4f,0));
                await HomeTrail();
                Expect(b.Pos.Y>0&&a.Leader==PlayerId,"The loaded Parasaur reached camp through the open gate");
                await OpenPack();
                Unload();
                Expect(Stock.TimberLeft==64&&PackCount("timber")==0&&Have("timber")==0,"One pack delivery added all 24 timber to nearby storage");
                Equip("saddle");
                Expect(Gear=="saddle"&&Have("harness")==1&&Have("saddle")==0,"Switching equipment returns the harness to the satchel");
                Tap(Key.Tab);await Step(3);
                await AimAt(b.Body.Position+Vector3.Up*1.35f);
                Tap(Key.E);await Step(4);
                Expect(Mounted&&a.Rider==PlayerId&&a.Leader==null,"Mounted the same newly saddled animal");
                var start=b.Pos;SetCamera(Mathf.Pi,-.22f);
                Tap(Key.F);await Step(2);
                Expect(Hud.PackOpen&&CargoName==b.Name&&!IsPaused,"F targets the earned mount while riding");
                Input.ActionPress("walk_w");await Step(40);Input.ActionRelease("walk_w");await Step(20);
                Expect(Hud.PackOpen&&CargoName==b.Name&&b.Pos.DistanceTo(start)>2.5f&&Flat(Walker.Position).DistanceTo(b.Pos)<.1f,
                    "Direct control moves animal and rider together with both inventories open");
                Tap(Key.Tab);
                Expect(!Hud.SatchelOpen&&!Hud.PackOpen&&Mounted,"Tab closes both inventories without dismounting");
            }else if(mode=="field-foot"){
                await Pick(0);await Walk(new(-4,5.3f));await Pick(1);
                Tap(Key.C);Tap(Key.Key6);Tap(Key.Key7);Tap(Key.Tab);await Step(2);
                Expect(Have("axe")==1 && Have("hammer")==1,"Crafted axe and hammer on foot");
                var start=Flat(Walker.Position);
                Tap(Key.Tab);
                await Walk(new(-2.45f,2.25f));
                Expect(Hud.SatchelOpen&&!Hud.PackOpen&&!IsPaused&&Flat(Walker.Position).DistanceTo(start)>1,
                    "A player can walk with the inventory open");
                Tap(Key.Tab);await OpenPassage();
                await TimberRun(true);
            }else if(mode=="field-retry"){
                Expect(a.Trust==1 && a.Quality==85 && a.Trait==null && Have("bloom")==2,
                    "Retry restores the partial feeding, lost quality and unspent supplies");
                await AimAt(b.Body.Position+Vector3.Up);
                Tap(Key.G);await Step(4);
                Expect(a.Trust==0 && a.Quality==85 && Have("bloom")==2,"Ending an approach releases the method without reroll or refund");
            }else if(mode=="field-reload"){
                Expect(a.Trait!=null&&a.Bonus.Sum()==6&&a.Leader==PlayerId&&a.Quality==100,"Full bonus, trait and follow order restored");
                await AimAt(b.Body.Position+Vector3.Up*1.3f);
                Tap(Key.J);await Step(4);
                Expect(a.Leader==null&&a.Mood=="wait","Returning player can stop the same follower");
            }else{
                bool prepared=mode=="field-dart", haul=mode=="field-haul";
                await Pick(0);
                await Walk(new(-4,5.3f));await Pick(1);
                if(haul){
                    // The original starter flint pays for the axe and hoe.
                    // Collect a second supply to make the construction tool.
                    foreach(var kind in new[]{"stone","wood"}){
                        int at=Enumerable.Range(0,field.Spots.Length)
                            .Where(i=>field.Spots[i].Kind==kind&&field.Spots[i].Z>10)
                            .MinBy(i=>field.Spots[i].Z);
                        var near=Xz(field.Spots[at]);
                        await Walk(near+Vector2.Up*1.7f);await Pick(at);
                    }
                    await Walk(new(-4,6.5f));
                }
                if(prepared||haul)await Pick(48);
                Tap(Key.C);Tap(Key.Key7);Tap(Key.Tab);await Step(3);
                Expect(Have("hammer")==1,"Crafted a hammer from local driftwood and flint");
                if(prepared||haul){
                    await Walk(new(-5.4f,3.3f));await Pick(2);
                    var beforeCraft=Seconds;
                    Tap(Key.C);await Step(2);
                    Expect(!IsPaused&&Seconds>beforeCraft&&Hud.SatchelOpen&&Hud.Crafting&&Known("hoe")&&Known("pipe")&&!Known("dart"),
                        "C opens live crafting with discovered recipes");
                    if(haul){
                        Tap(Key.Key8);Tap(Key.Key4);Tap(Key.Key6);Tap(Key.Tab);await Step(2);
                        Expect(Have("hoe")==1&&Have("axe")==1&&Have("harness")==1,"Made a hoe, axe and pack harness on foot");
                    }else{
                        Tap(Key.Key8);Tap(Key.Key2);Tap(Key.Key8);Tap(Key.Tab);await Step(2);
                        Expect(Have("hoe")==1&&Have("pipe")==1&&Have("wood")==1&&Have("reed")==1,"Hoe and pipe paid once, duplicate tool prevented");
                    }
                }
                await Walk(new(-2.45f,2.25f));await Pick(3);
                await OpenPassage();
                await Walk(new(-2,-6.25f));
                if(haul){
                    await Walk(new(-5.8f,-7.8f));await Pick(7);
                    Tap(Key.C);Tap(Key.Key5);Tap(Key.Tab);await Step(2);
                    Expect(Have("saddle")==1&&Have("wood")==1&&Have("reed")==0,"Crafted a saddle without a starting mount");
                }
                if(prepared){
                    await Walk(new(-3.6f,-6.4f));await Pick(5);
                    Tap(Key.C);Tap(Key.Key3);Tap(Key.Tab);await Step(4);
                    Expect(Have("dart")==1 && Have("reed")==0 && Have("poppy")==1,"Field-crafted one sleep dart");
                    await Walk(b.Pos+Vector2.Down*8.5f);
                    await AimAt(b.Body.Position+Vector3.Up*1.35f);
                    Expect(subject==b,"Aim selects the individual at range");
                    Tap(Key.T);await Step(2);
                    Expect(Have("dart")==1&&a.Mood!="resting","A crafted pipe alone never fires on T");
                    Tap(Key.Tab);await Step(2);
                    using(var pointer=new InputEventMouseMotion{Position=Hud.GridItem("pipe").GetCenter()})Hud.InventoryInput(pointer);
                    Tap(Key.Key7);Tap(Key.Tab);Tap(Key.Key7);await Step(4);
                    Expect(HeldItem=="pipe" && ShotReady,"Bound and equipped the pipe with a clear line of fire");
                    Click();
                    await Step(3);Tap(Key.Key7);await Step(2);
                    Expect(a.Mood=="resting"&&Have("dart")==0,"One dart sedates one target");
                    await Walk(b.Pos+Vector2.Down*3.25f);
                    await AimAt(b.Body.Position+Vector3.Up);
                    Tap(Key.E);await Step(2);
                    Expect(a.Trait==null&&Have("bloom")==3,"Early feeding blocked without losing food");
                    await Step(500);await AimAt(b.Body.Position+Vector3.Up);
                    Tap(Key.E);await Step(4);
                    Expect(a.Trait=="Resilient"&&Have("bloom")==2,"Guarded and fed asleep for Resilient");
                }else{
                    if(mode=="field-interrupt"){
                        await Walk(b.Pos+Vector2.Down*4.7f);await AimAt(b.Body.Position+Vector3.Up);
                        Tap(Key.E);await Step(4);
                        Input.ActionPress("walk_s");await Step(16);Input.ActionRelease("walk_s");await Step(130);
                        Expect(a.Visitor==null && a.Quality==85 && Have("bloom")==3 && a.Trait==null,
                            "Breaking an offer costs quality without consuming the flower");
                        await Walk(b.Pos+Vector2.Down*4.7f);
                        await AimAt(b.Body.Position+Vector3.Up);Tap(Key.E);await Step(160);
                        Expect(a.Trust==1 && a.Quality==85 && Have("bloom")==2 && SaveWorld(),
                            "Re-approach preserves this individual and records a partial feeding");
                        RequestExit();return;
                    }
                    await CalmTame(b);
                }
                await AimAt(b.Body.Position+Vector3.Up*1.32f);
                Tap(Key.E);await Step(4);
                Expect(!Mounted&&Notice.Contains("saddle"),"No bareback riding after earning a companion");
                Tap(Key.J);await Step(3);
                Expect(a.Leader==PlayerId,"Follow order uses the newly tamed animal");
                if(haul){
                    await OpenPack();Equip("harness");
                    Expect(Gear=="harness"&&Have("harness")==0,"Fitted harness to newly earned companion");
                    Tap(Key.Tab);await Step(3);Tap(Key.E);await Step(4);
                    Expect(!Mounted&&Notice.Contains("saddle"),"Pack harness does not grant riding");
                    await TimberRun(false);
                }else{
                    await Walk(new(-2,1.3f));await Step(165);
                    Expect(b.Pos.Y > -3 && a.Bonus.Sum()==6 && a.Quality==100,"Tame followed through the open gate at full quality");
                }
                GD.Print($"RESULT  {b.Name} {a.Id} {a.Trait} | bonus {string.Join("/",a.Bonus)} | flowers left {Have("bloom")}");
            }
            Expect(SaveWorld(),"Valid world saved");
            RequestExit();
        } catch(Exception e){ GD.PrintErr("FAIL  "+e);RequestExit(1); }
    }
}
