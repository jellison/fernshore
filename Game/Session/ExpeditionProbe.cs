using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;

// Only started by the loopback, disposable save runner. A prepared load on
// the bend is the fixture. The hunter chooses targets through ordinary senses.
public partial class Expedition {
    async void ExpeditionProbe(string mode){
        try{
            async Task Step(int count=1){
                for(int n=0;n<count;n++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            }
            void Tap(Key key){
                foreach(bool state in new[]{true,false}){
                    using var press=new InputEventKey{Keycode=key,PhysicalKeycode=key,Pressed=state};
                    Input.ParseInputEvent(press);Input.FlushBufferedEvents();
                }
            }
            void Check(bool ok,string label){
                if(!ok)throw new InvalidOperationException($"{label} | {Notice} | {Hunt.Mode} at {Hunt.Pos} | {Walker.Position} | {Hint}");
                GD.Print("PASS  "+label);
            }
            async Task Until(Func<bool> ok,string label,int frames){
                while(!ok()&&frames-->0)await Step();
                Check(ok(),label);
            }
            async Task WalkTo(Vector2 p,bool sprint,float near=.5f){
                int limit=420;
                Input.ActionPress("walk_w");
                if(sprint)Input.ActionPress("run");
                while(Flat(Walker.Position).DistanceTo(p)>near&&limit-->0){
                    SetCamera(Face(p-Flat(Walker.Position)),-.06f);
                    await Step();
                }
                Input.ActionRelease("walk_w");Input.ActionRelease("run");
                if(limit<=0)throw new Exception($"Trail blocked {Walker.Position} to {p} ({Hunt.Mode})");
            }
            await Step(3);
            if(mode=="risk-practice"){
                var real=WorldId;
                Tap(Key.H);Tap(Key.P);await Step(5);
                Check(Training&&WorldId!=real&&Have("saddle")==1,"H then P starts isolated practice");
                Tap(Key.H);Tap(Key.P);await Step(5);
                Check(!Training&&WorldId==real&&TameCount==0&&BagWeight==0,"Returning from practice restores the original save");
            }else{
                var b=herd[0];
                string id=b.State.Id;
                Wound W()=>InjuryOf(id);
                if(mode=="risk-begin"){
                    ReadyTrial();
                    await Until(()=>Hunt.Mode=="warning"&&Hunt.Target==id,"Patrol sights Ochre and gives warning",80);
                    await Until(()=>W()?.Stage=="critical","Unanswered lunges bring down the loaded tame",1500);
                    Check(b.State.Pack.Items["timber"]==24&&W().Until-Seconds>149,"Critical state keeps the full cargo and a 150-second deadline");
                    Tap(Key.H);double old=Seconds;await Step(20);
                    Check(IsPaused&&Seconds==old,"Solo pause preserves the rescue window");Tap(Key.H);
                }else if(mode=="risk-rescue"){
                    double start=Seconds;
                    Check(W().Stage=="critical"&&W().Until-start>148,"Closed coast lost no rescue time");
                    Tap(Key.Z);await Step(2);
                    Check(Hunt.Target==me.Id,"The whistle pulls the hunter off Ochre");
                    foreach(float z in new[]{-31f}){
                        if(Hunt.Mode is "distracted" or "return")break;
                        await WalkTo(new(Land.Trail(z),z),true,1);
                        if(Walker.Position.DistanceTo(b.Body.Position)>13)break;
                    }
                    for(int j=0;j<240&&Flat(hunter.Position-b.Body.Position).Length()<=8;j++)await Step();
                    Check(Flat(hunter.Position-b.Body.Position).Length()>8,"Solo distraction creates space for treatment");
                    double clear=Seconds;
                    // Use the visible commit twice. Returning during the first
                    // short recoil would lead the hunter right back to Ochre.
                    for(int round=0;round<3;round++){
                        for(int i=0;i<310&&Hunt.Mode is "chase" or "recover";i++)await Step();
                        if(Hunt.Mode is "distracted" or "return")break;
                        if(Hunt.Mode=="windup"){
                            SetCamera(Face(Flat(hunter.Position-Walker.Position)),0);
                            for(int i=0;i<38&&Hunt.Time>.22f;i++)await Step();
                            Input.ActionPress("walk_d");Tap(Key.Ctrl);await Step(9);Input.ActionRelease("walk_d");
                        }
                        for(int i=0;i<72&&Hunt.Mode is "windup" or "lunge";i++)await Step();
                    }
                    Check(Hunt.Mode is "distracted" or "return","Solo player breaks pursuit before circling back");
                    foreach(float z in new[]{-17f,-22,-27,-32,-37,-40}){
                        if(Walker.Position.Z>z+.8f)await WalkTo(new(Land.Trail(z),z),true,.95f);
                    }
                    await WalkTo(b.Pos,false,2.58f);await Step(14);
                    SetCamera(Face(b.Pos-Flat(Walker.Position)),-.35f);await Step(3);
                    double back=Seconds;
                    Tap(Key.E);await Step(3);
                    Check(Danger.Aid.Count==1,"E starts aid without an advance charge");
                    await Until(()=>W().Stage=="stable","The original solo hauler is stabilized",135);
                    GD.Print($"TIMING  Divert {clear-start:0.00} s | break away and return {back-clear:0.00} s | treatment {Seconds-back:0.00} s");
                    Check(Have("bloom")==2&&Have("reed")==2&&W().Hp>0,"Only one Fiber and one Sunbloom were consumed");
                    Check(Seat(me,true,b)!=null,"The stabilized animal cannot be ridden");
                }else if(mode=="risk-loss"){
                    Check(W().Stage=="critical","Same casualty opened on the loss branch");
                    var frozen=Hunt.Pos;var state=Hunt.Mode;var remaining=Hunt.Time;await Step(40);
                    Check(frozen==Hunt.Pos&&Hunt.Mode==state&&remaining==Hunt.Time,"Off-screen attack stays frozen while rescue time advances");
                    await Until(()=>Dead(id),"Unattended critical injury expires during play",200);
                    Check(frozen==Hunt.Pos&&Hunt.Target==null,"The unseen attacker did not advance before the casualty expired");
                    Check(Danger.Caches.Single().Items["timber"]==24&&Danger.Caches.Single().Items["harness"]==1,
                        "Death leaves one pack and its cargo");
                }else if(mode=="risk-end"){
                    Check(Dead(id)&&TameCount==0&&Danger.Caches.Count==1,"Reopening the loss branch preserves permanent death");
                    Check(MountAnimal(me,id)!=null&&FindPack(id).Pack.Items.Count==0,"Dead tame cannot be mounted or looted twice");
                }else if(mode=="risk-safe"){
                    Check(W().Stage=="stable"&&W().Until-Seconds>8,"Restart preserves stabilization");
                    await Until(()=>W().Stage=="wounded","Rescued animal stands after a protected wait",570);
                    Check(b.State.Pack.Items["timber"]==24&&b.State.Trait=="Contented","Same trait and cargo survive rescue");
                    Tap(Key.Q);await Step(3);
                    Check(b.State.Leader==PlayerId,"Wounded tame can follow home");
                }else throw new Exception(mode);
            }
            Check(SaveWorld(),"Saved and validated expedition");RequestExit();
        }catch(Exception e){GD.PrintErr("FAIL  "+e);RequestExit(1);}
    }
}
