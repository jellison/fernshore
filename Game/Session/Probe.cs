using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

// Opt-in process tests. Tools/session_test.py creates separate, disposable
// directories. Inputs run through the same menus, protocol and host checks.
public partial class Expedition {
    async void ProbeSession(string mode){
        try {
            async Task Tick(int count=1){
                for(int i=0;i<count;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            }
            async Task Until(Func<bool> ok,string message,int limit=420){
                while(!ok() && limit-->0)await Tick();
                if(!ok()) throw new InvalidOperationException(message+" · "+Notice+" · "+NetStatus);
                GD.Print("PASS  "+message);
            }
            void KeyPress(Key k){
                foreach(bool state in new[]{true,false}){
                    using var input=new InputEventKey{Keycode=k,PhysicalKeycode=k,Pressed=state};
                    Input.ParseInputEvent(input);Input.FlushBufferedEvents();
                }
            }
            await Tick(6);
            if(mode=="guest-coast"){
                await Until(()=>IsGuest && Survival && Seed==417 && HasActiveTame && Dino==null,
                    "Sandbox traveler joined a live survival coast",1200);
                var local=localBackup.State;
                var mount=herd.Single(t=>t.State.Pack.Gear=="saddle");
                await AimAt(mount.Body.Position+Vector3.Up*1.2f);
                KeyPress(Key.E);
                await Until(()=>Mounted && RideHerd(me)==mount && SeatId==null,"Guest rode a shared earned mount");
                KeyPress(Key.E);
                await Until(()=>!Mounted && Walker.CollisionLayer!=0,"Guest dismounted back to foot");
                KeyPress(Key.H);KeyPress(Key.L);
                await Until(()=>IsGuest && IsPaused && Survival,"Switching the host's mode is disabled");
                DisconnectSession();
                await Until(()=>!IsGuest && !Survival && WorldId==local.World && Seed==932 &&
                    DinoId==local.Frame.Dino.Id && Starter!=null && Stock.TimberLeft==44,
                    "Client returned to its original private sandbox");
            }else if(mode=="modes"){
                string fresh=WorldId;
                await Until(()=>Survival && Seed==417 && Have("wood")==0,"First launch starts empty");
                await AimAt(Surface(Xz(field.Spots[0]),.23f));KeyPress(Key.E);await Tick(3);
                await Until(()=>Have("wood")==2,"Gathered before switching");
                KeyPress(Key.H);KeyPress(Key.L);await Tick(3);
                await Until(()=>!Survival && Seed==417 && Have("wood")==0,"Bracken world has a separate satchel");
                KeyPress(Key.H);KeyPress(Key.N);KeyPress(Key.N);await Tick(3);
                string second=WorldId;
                await Until(()=>!Survival && Seed==932,"Moved Sandbox to seed 932");
                KeyPress(Key.H);KeyPress(Key.L);await Tick(3);
                await Until(()=>Survival && Seed==417 && WorldId==fresh && Have("wood")==2,"Recovered Survival and the original satchel");
                KeyPress(Key.H);KeyPress(Key.P);await Tick(3);
                KeyPress(Key.H);KeyPress(Key.P);await Tick(3);
                await Until(()=>Survival && WorldId==fresh && Have("wood")==2 && !Training,"Temporary rescue did not alter Survival");
                KeyPress(Key.H);KeyPress(Key.L);await Tick(3);
                await Until(()=>!Survival && Seed==932 && WorldId==second,"Each mode remembers its last seed");
            }else if(mode=="resume"){
                await Until(()=>Seed==417 && Stock.TimberLeft==40 && Starter!=null && Starter.Open && Mounted
                    && Land.CaptureEdits().Count>0,"Reopened while mounted with open gate, edited soil and correct stock",4);
                string id=WorldId;string d=DinoId;string gate=Starter.Id;
                KeyPress(Key.E);
                await Until(()=>!Mounted,"Dismounted after reload");
                ChangeCoast(932,false);
                await Until(()=>WorldId!=id && Seed==932 && Stock.TimberLeft==44,"Independent world on second seed",5);
                ChangeCoast(417,false);
                await Until(()=>WorldId==id&&DinoId==d&&Starter.Id==gate&&Stock.TimberLeft==40&&Starter.Open,
                    "Returned to original world with the same animal and gate",5);
            }else{
                bool guest=mode=="guest";
                if(guest)await Until(()=>IsGuest && Seed==417 && PlayerCount>0,"Game client received a live world",1200);
                if(IsPaused)SetPause(false);
                async Task Gather(int index,string item,int count){
                    var patch=field.Spots[index];
                    await AimAt(Surface(Xz(patch),.23f));
                    await Until(()=>plant?.Id==patch.Id,"Located "+item);
                    KeyPress(Key.E);
                    await Until(()=>Have(item)==count && Known(item) && field.Spots[index].Ready>Seconds,
                        "Gathered "+item+" and learned the material");
                }
                Vector2 landing=Flat(Walker.Position);
                await Gather(0,"wood",2);
                await Walk(new(-4,5.3f));await Gather(1,"stone",2);await Gather(48,"wood",4);
                KeyPress(Key.C);KeyPress(Key.Key8);KeyPress(Key.Key7);KeyPress(Key.Tab);
                await Until(()=>Have("hoe")==1 && Have("hammer")==1 && Have("wood")==2,
                    "Crafted both construction tools and kept two driftwood");
                await WieldFromBag("hoe",Key.Key2);
                Issue(new Operation("level",X:-5,Z:9));
                await Until(()=>Land.CaptureEdits().Count>0,"Brush updates in game with the hoe equipped");
                KeyPress(Key.Q);await Until(()=>HeldItem==null,"Put the hoe away");
                await Walk(landing);await WieldFromBag("hammer",Key.Key1);
                SetCamera(.175f,-.04f);
                Input.ActionPress("walk_w");
                await Until(()=>Walker.Position.Z<1.9f&&Focus==Starter,"Walked to the gate");
                Input.ActionRelease("walk_w");
                await Tick(25);
                KeyPress(Key.R);
                await Until(()=>Starter?.Site.Kind==Piece.StockGate && Stock.TimberLeft==40,"Widened gate for four timber");
                KeyPress(Key.Q);await Until(()=>HeldItem==null,"Put the hammer away");
                await Tick(3);
                KeyPress(Key.E);
                await Until(()=>Starter.Open,"Opened widened gate");
                KeyPress(Key.J);
                await Until(()=>Following,"Bracken follows the right player");
                await Until(()=>DinoDistance<4.1f,"Follower reaches player");
                KeyPress(Key.J);
                await Until(()=>!Following,"Stopped follow order");
                SetCamera(-Mathf.Pi*.5f,-.05f);
                await Tick(6);KeyPress(Key.E);
                await Until(()=>Mounted && Walker.CollisionLayer==0,"Rider, camera and collision change together");
                if(guest) {
                    KeyPress(Key.F);
                    await Until(()=>Hud.PackOpen&&CargoName=="Bracken"&&!IsPaused,"Guest accessed Bracken's pack while riding");
                    TransferAmount("wood",true,2);
                    await Until(()=>Have("wood")==0&&PackCount("wood")==2,"Guest moved both driftwood to the mounted pack");
                    TransferAmount("wood",false,2);
                    await Until(()=>Have("wood")==2&&PackCount("wood")==0,"Guest recovered both driftwood from the mounted pack");
                    KeyPress(Key.Tab);
                    await Until(()=>!Hud.SatchelOpen&&Mounted,"Closing the guest inventory leaves the rider in place");
                    Input.ActionPress("walk_s");await Tick(20);Input.ActionRelease("walk_s");
                    await Tick(8);KeyPress(Key.E);await Until(()=>!Mounted,"Dismounted from the guest client");
                    var shared=WorldId;
                    DisconnectSession();
                    await Until(()=>!IsGuest && Seed==932 && WorldId!=shared && Stock.TimberLeft==44 && !Starter.Open &&
                        Land.CaptureEdits().Count==0 && Have("wood")==0 && !Known("wood"),"Restored private coast after leaving shared world",10);
                }else{
                    KeyPress(Key.F5);
                    await Until(()=>SaveStatus.StartsWith("Saved"),"Manual save while in the saddle");
                }
            }
            RequestExit();
        } catch(Exception e){GD.PrintErr("FAIL  "+e);RequestExit(1);}
    }
}
