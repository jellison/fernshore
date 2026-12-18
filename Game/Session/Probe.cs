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
            if(mode=="resume"){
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
                if(guest){
                    var stick=field.Spots[0];
                    Vector3 v=Surface(Xz(stick),.23f)-(Walker.Position+Vector3.Up*1.65f);
                    SetCamera(Face(Flat(v)),Mathf.Atan2(v.Y,Flat(v).Length()));
                    await Until(()=>plant?.Id==stick.Id,"Guest sees the shared driftwood patch");
                    KeyPress(Key.E);
                    await Until(()=>Have("wood")==2&&Known("wood")&&field.Spots[0].Ready>Seconds,
                        "Guest gathered into personal satchel and shared a discovery");
                }
                Issue(new Operation("level",X:-5,Z:9));
                await Until(()=>Land.CaptureEdits().Count>0,"Brush updates in game");
                SetCamera(.175f,-.04f);
                Input.ActionPress("walk_w");
                await Until(()=>Walker.Position.Z<1.9f&&Focus==Starter,"Walked to the gate");
                Input.ActionRelease("walk_w");
                await Tick(25);
                KeyPress(Key.R);
                await Until(()=>Starter?.Site.Kind==Piece.StockGate && Stock.TimberLeft==40,"Widened gate for four timber");
                await Tick(3);
                KeyPress(Key.E);
                await Until(()=>Starter.Open,"Opened widened gate");
                KeyPress(Key.Q);
                await Until(()=>Following,"Bracken follows the right player");
                await Until(()=>DinoDistance<4.1f,"Follower reaches player");
                KeyPress(Key.Q);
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
