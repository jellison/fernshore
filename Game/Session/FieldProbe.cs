using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;
using static CoastKit;

// Tools/acquisition_test.py runs this route from a fresh profile in a temporary
// directory. No teleport, grant, direct tame or artificial clock in the route.
public partial class Expedition {
    async void ProbeField(string mode){
        try{
            async Task Step(int n=1){
                for(int i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            }
            void Expect(bool ok,string message){
                if(!ok)throw new InvalidOperationException($"{message} | {Walker.Position} | {Hint} | {Notice} | {herd[0].State.Mood}");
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
                if(limit<=0)throw new Exception($"Path blocked going to {target} from {Walker.Position}");
            }
            async Task Pick(int index){
                var spot=field.Spots[index];
                await AimAt(Surface(Xz(spot),spot.Kind is "wood" or "stone"?.22f:.63f));
                Expect(plant?.Id==spot.Id,"Can identify "+Materials[spot.Kind].Label+" on foot");
                int n=Have(spot.Kind);
                Tap(Key.E);await Step(3);
                Expect(Known(spot.Kind)&&Have(spot.Kind)==n+Materials[spot.Kind].Yield && !patchArt[index].Visible,
                    "Gathered "+spot.Kind+" once and learned the material");
            }
            await Step(8);
            var b=herd[0];var a=b.State;
            if(mode=="field-new"){
                Expect(herd.Count==4 && TameCount==0 && me.Bag.Count==0 && field.Discoveries.Length==0,"Four distinct wild animals and empty hands");
            }else if(mode=="field-retry"){
                Expect(a.Trust==1 && a.Quality==85 && a.Trait==null && Have("bloom")==2,
                    "Retry restores the partial feeding, lost quality and unspent supplies");
                await AimAt(b.Body.Position+Vector3.Up);
                Tap(Key.G);await Step(4);
                Expect(a.Trust==0 && a.Quality==85 && Have("bloom")==2,"Ending an approach releases the method without reroll or refund");
            }else if(mode=="field-reload"){
                Expect(a.Trait!=null&&a.Bonus.Sum()==6&&a.Leader==PlayerId&&a.Quality==100,"Full bonus, trait and follow order restored");
                await AimAt(b.Body.Position+Vector3.Up*1.3f);
                Tap(Key.F);await Step(4);
                Expect(a.Leader==null&&a.Mood=="wait","Returning player can stop the same follower");
            }else{
                bool prepared=mode=="field-dart";
                if(prepared){
                    await Pick(0);
                    await Walk(new(-4,5.3f));await Pick(1);
                    await Walk(new(-5.4f,3.3f));await Pick(2);
                    Tap(Key.B);await Step();
                    Expect(IsPaused&&Hud.SatchelOpen&&Known("knife")&&Known("pipe")&&!Known("dart"),"Satchel reflects material discovery");
                    Tap(Key.Key1);Tap(Key.Key2);Tap(Key.Key1);Tap(Key.B);await Step(2);
                    Expect(Have("knife")==1&&Have("pipe")==1&&Have("wood")==0&&Have("reed")==1,"Knife and pipe paid once, duplicate tool prevented");
                }
                await Walk(new(-2.45f,2.25f));await Pick(3);
                await AimAt(Surface(new(-2,-3),1.65f));
                Tap(Key.R);await Step(4);Tap(Key.E);await Step(16);
                Expect(Starter.Open && Stock.TimberLeft==40,"Walkable route through widened gate");
                await Walk(new(-2,-6.25f));
                if(prepared){
                    await Walk(new(-3.6f,-6.4f));await Pick(5);
                    Tap(Key.B);Tap(Key.Key3);Tap(Key.B);await Step(4);
                    Expect(Have("dart")==1 && Have("reed")==0 && Have("poppy")==1,"Field-crafted one sleep dart");
                    await Walk(b.Pos+Vector2.Down*8.5f);
                    await AimAt(b.Body.Position+Vector3.Up*1.35f);
                    Expect(subject==b,"Aim selects the individual at range");
                    Tap(Key.T);await Step(3);Tap(Key.T);await Step(2);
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
                await AimAt(b.Body.Position+Vector3.Up*1.32f);
                Tap(Key.E);await Step(4);
                Expect(!Mounted&&Notice.Contains("saddle"),"No bareback riding after earning a companion");
                Tap(Key.F);await Step(3);
                Expect(a.Leader==PlayerId,"Follow order uses the newly tamed animal");
                await Walk(new(-2,1.3f));await Step(165);
                Expect(b.Pos.Y > -3 && a.Bonus.Sum()==6 && a.Quality==100,"Tame followed through the open gate at full quality");
                GD.Print($"RESULT  {b.Name} {a.Id} {a.Trait} | bonus {string.Join("/",a.Bonus)} | flowers left {Have("bloom")}");
            }
            Expect(SaveWorld(),"Valid world saved");
            RequestExit();
        } catch(Exception e){ GD.PrintErr("FAIL  "+e);RequestExit(1); }
    }
}
