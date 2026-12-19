using Godot;
using System;
using System.Linq;
using System.Collections.Generic;
using static System.MathF;

public partial class Expedition {
    public DangerState Danger {get;private set;}
    public float Health=>me?.Hp??100;
    public float DodgeCooldown=>Max(0,(float)((me?.NextDodge??0)-Seconds));
    const float Warning=2.25f,Windup=.68f,Leap=.32f,PauseAfter=1.55f,WatchRadius=92f;
    const double BleedTime=150;
    CharacterBody3D hunter;
    RaptorVisual raptor;
    HunterState Hunt=>Danger.Hunter;
    // Short-lived sensory history belongs to the authority. If a chase is
    // restored behind cover, wait for sight or a call before moving again.
    Vector2? lastPrey;
    void RememberPrey(Vector3 at)=>lastPrey=Flat(at);
    int heard;
    readonly Dictionary<string,RecoveryArt> bundles=new();
    readonly Vector2[] circuit=new Vector2[4];
    bool Baseline=>loopback && OS.GetCmdlineUserArgs().Contains("--baseline") &&
        OS.GetCmdlineUserArgs().Any(a=>a.StartsWith("--probe=field-"));
    bool baselineRun;
    public string AnimalName(string id)=>!Survival && id==DinoId?"Bracken":herd.Find(b=>b.State.Id==id)?.Name;
    public Vector3 AnimalPosition(string id)=>!Survival && id==DinoId?Dino.Position:herd.Find(b=>b.State.Id==id)?.Body.Position??Vector3.Zero;
    Wound InjuryOf(string id)=>id!=null?Danger?.Wounds.GetValueOrDefault(id):null;
    bool Down(string id)=>InjuryOf(id)?.Down==true;
    bool Impaired(string id)=>InjuryOf(id)?.Stage=="wounded";
    bool Dead(string id)=>InjuryOf(id)?.Stage=="dead";
    bool HunterOccupies(Vector2 at,float radius)=>hunter!=null&&IsInstanceValid(hunter)&&hunter.IsInsideTree()&&Flat(hunter.Position).DistanceTo(at)<radius+.56f;
    bool Threatened(Member u)=>Hunt.Mode is "warning" or "chase" or "lunge" or "windup" or "recover" &&
        hunter.Position.DistanceTo(u.Body.Position)<30;
    void SpawnDanger(){
        heard=0;lastPrey=null;Danger=new();bundles.Clear();raptor=null;
        baselineRun=Baseline;
        // OpenHabitat chose a circuit on the original terrain. Rebuilding that
        // circuit before applying saved edits also keeps waypoint indices stable.
        if(!Wilderness)for(int i=0;i<4;i++){
            float z=new float[]{-49,-62,-58,-45}[i];
            float side=new float[]{3.2f,5,12,10}[i];
            var p=new Vector2(Land.Trail(z)+side,z);
            circuit[i]=MeadowSite(p,.62f,v=>v.Y< -40 && v.X>Land.Trail(v.Y)+1);
        }
        hunter=Person("Utahraptor",.53f,1.94f,32,7,circuit[0]);
        Hunt.Pos=new Point(hunter.Position);Hunt.Angle=Wilderness?Face(circuit[1]-circuit[0]):2.7f;Hunt.Waypoint=1;
        hunter.Rotation=new(0,Hunt.Angle,0);
        if(!Dedicated)hunter.AddChild(raptor=new RaptorVisual{Ground=Land.Height});
    }
    void RestoreDanger(DangerState state){
        if(state==null)return;
        AcceptDanger(state,true);
        hunter.Velocity=Vector3.Zero;
        // A save can be opened by a new host. A player must still be present
        // at the bedside for treatment to complete.
        if(!IsGuest)Danger.Aid.Clear();
    }
    void AcceptDanger(DangerState state,bool first){
        if(IsGuest&&!first){
            foreach(var (id,w) in state.Wounds){
                var old=InjuryOf(id)?.Stage;
                if(old==w.Stage)continue;
                if(w.Stage=="dead")Tell(AnimalName(id)+" died   ·   "+w.Cause,7);
                else if(w.Stage=="wounded")Tell(AnimalName(id)+" can walk again   ·   Q   Lead home",4);
                else if(w.Stage=="stable")Tell(AnimalName(id)+" stabilized   ·   Guard the recovery",4);
            }
        }
        Danger=state;
        if(first){
            lastPrey=null;
            hunter.Position=Hunt.Pos.Vec();hunter.Rotation=new(0,Hunt.Angle,0);
            heard=Danger.Serial;
        }
        ApplyCasualties();
    }
    void ApplyCasualties(){
        void Set(CharacterBody3D b,string id,uint normal){
            uint layer=Dead(id)?0u:16u;
            if(b.CollisionLayer==layer)return;
            b.CollisionLayer=layer;b.CollisionMask=layer==0?0:normal;
            b.Visible=layer!=0;
        }
        if(!Survival)Set(Dino,DinoId,31);
        foreach(var b in herd)Set(b.Body,b.State.Id,31);
    }
    void Cue(string kind,Vector3 pos){
        if(Danger.Sounds.Count>=16)Danger.Sounds.RemoveAt(0);
        Danger.Sounds.Add(new SoundCue(++Danger.Serial,kind,new(pos),Seconds));
    }
    void PresentDanger(float dt){
        if(IsGuest){
            float k=Min(1,dt*23);
            hunter.Position=hunter.Position.DistanceSquaredTo(Hunt.Pos.Vec())>9?Hunt.Pos.Vec():hunter.Position.Lerp(Hunt.Pos.Vec(),k);
            hunter.Rotation=new(0,Mathf.LerpAngle(hunter.Rotation.Y,Hunt.Angle,k),0);
        }
        hunter.Visible=!baselineRun&&hunter.Position.DistanceTo(Walker.Position)<=WatchRadius;
        float duration=Hunt.Mode switch{"warning"=>Warning,"windup"=>Windup,"lunge"=>Leap,"recover"=>PauseAfter,_=>1};
        if(hunter.Visible)raptor.Pose(dt,Hunt.Speed,Hunt.Mode,Math.Clamp(1-Hunt.Time/duration,0,1));
        if(heard<Danger.Serial){
            foreach(var e in Danger.Sounds)if(e.Seq>heard&&Seconds-e.AtTime<1.2)audio.Danger(e.Kind,e.At.Vec());
            heard=Danger.Serial;
        }
        foreach(var pair in bundles.ToArray())if(!Danger.Caches.Any(c=>c.Id==pair.Key)){
            pair.Value.QueueFree();bundles.Remove(pair.Key);
        }
        foreach(var c in Danger.Caches){
            if(!bundles.TryGetValue(c.Id,out var marker)){
                marker=new RecoveryArt{Loose=c.Loose};
                island.AddChild(marker);bundles[c.Id]=marker;
            }
            marker.Position=Surface(Flat(c.Pos.Vec()),.02f);
        }
    }
    void State(string mode,float time=0){
        var h=Hunt;
        h.Mode=mode;h.Time=time;h.Blocked=0;
        if(mode=="warning"||mode=="windup")Cue(mode,hunter.Position);
        if(mode=="lunge"){h.Struck=false;Cue("snap",hunter.Position);}
        if(mode is "return" or "distracted"){
            lastPrey=null;h.Target=null;h.Lost=h.Pursuit=h.Misses=0;
            h.Waypoint=Enumerable.Range(0,4).MinBy(i=>circuit[i].DistanceSquaredTo(Flat(hunter.Position)));
        }
    }
    bool See(Vector3 target){
        using var trace=PhysicsRayQueryParameters3D.Create(hunter.Position+Vector3.Up*1.55f,target+Vector3.Up*1.13f,7);
        return GetWorld3D().DirectSpaceState.IntersectRay(trace).Count==0;
    }
    Vector2 Heading=>new(-Sin(Hunt.Angle),-Cos(Hunt.Angle));
    bool TargetPos(string id,out Vector3 target){
        target=default;
        if(id==null||Dead(id))return false;
        if(players.TryGetValue(id,out var player)){
            if(Riding(player))return false;
            target=player.Body.Position;
            return true;
        }
        if(AnimalName(id)==null)return false;
        target=AnimalPosition(id);return true;
    }
    void Detect(){
        var h=Hunt;
        float best=float.MaxValue;
        string chosen=null;
        void Sense(string id,Vector3 p,float noise,bool tame){
            var diff=Flat(p-hunter.Position);
            float d=diff.Length();
            if(d>19||Abs(p.Y-hunter.Position.Y)>6)return;
            float facing=diff.Normalized().Dot(Heading);
            float radius=(facing>.17f?13:5)+noise;
            if(d>radius||!See(p))return;
            float score=d-(tame?3:0);
            if(score<best){best=score;chosen=id;}
        }
        foreach(var u in players.Values)if(!Riding(u))Sense(u.Id,u.Body.Position,
            Flat(u.Body.Velocity).Length()>5.6f?4:Overloaded(u)?2:0,false);
        if(!Survival&&!Down(DinoId))Sense(DinoId,Dino.Position,3,true);
        foreach(var b in herd)if(b.State.Trait!=null&&!Down(b.State.Id))
            Sense(b.State.Id,b.Body.Position,b.State.Pack.Items.Count>0?5:3,true);
        if(chosen!=null){h.Target=chosen;h.Misses=0;h.Pursuit=h.Lost=0;State("warning",Warning);}
    }
    void RiskTick(float dt){
        if(baselineRun)return;
        // Handle bleeding even when all players have left this encounter.
        Triage(dt);
        if(!players.Values.Any(u=>u.Body.Position.DistanceSquaredTo(hunter.Position)<=WatchRadius*WatchRadius))return;
        var h=Hunt;
        var here=Flat(hunter.Position);
        Vector2 motion=default;
        void Turn(Vector2 dir,float rate){
            if(dir.LengthSquared()>.001f)h.Angle=Mathf.RotateToward(h.Angle,Face(dir),dt*rate);
        }
        void Go(Vector2 diff,float speed){
            // Prefer clear ground around the trail bend. Avoid steering a
            // committed leap and never translate through a tree or a gate.
            var goal=here+diff;
            if(!Wilderness && Abs(diff.Y)>5 && Land.TrailDistance(here.X,here.Y)<5 && Land.TrailDistance(goal.X,goal.Y)<5){
                float z=here.Y+Sign(diff.Y)*3.6f;
                diff=new Vector2(Land.Trail(z),z)-here;
            }
            var heading=diff.Normalized();
            bool Clear(Vector2 dir){
                for(float step=.62f;step<Min(2.3f,diff.Length()+.05f);step+=.55f){
                    var at=here+dir*step;
                    if(Trees.Blocked(at.X,at.Y,.59f)||!Stock.Passable(at,.54f)||!Dry(at))return false;
                }
                return true;
            }
            if(!Clear(heading)){
                float turn=Sign(heading.AngleTo(Heading))>=0?1:-1;
                for(int n=1;n<=5;n++){
                    var v=heading.Rotated(turn*n*.36f);
                    if(Clear(v)){heading=v;break;}
                    v=heading.Rotated(-turn*n*.36f);
                    if(Clear(v)){heading=v;break;}
                }
            }
            Turn(heading,6f);
            var d=Heading;
            float align=Max(0,d.Dot(heading));
            motion=d*speed*align;
        }
        bool startingPatrol=h.Mode=="patrol";
        if(startingPatrol)Detect();
        bool found=TargetPos(h.Target,out var target);
        if(h.Target!=null&&!found)State("distracted",5);
        var offset=Flat(target)-here;
        if(found && h.Mode is "warning" or "chase"){
            if(See(target)){
                RememberPrey(target);
                h.Lost=0;
            }else{
                // A moving player out of sight cannot steer the pursuer.
                h.Lost+=dt;
                offset=(lastPrey??here)-here;
            }
        }
        if(!startingPatrol && !(h.Mode=="warning" && h.Lost>0))h.Time=Max(0,h.Time-dt);
        float range=offset.Length();
        switch(h.Mode){
            case "patrol":case "return":{
                var route=circuit[h.Waypoint]-here;
                if(route.Length()<1.6f||h.Blocked>1.3f){
                    h.Waypoint=(h.Waypoint+1)%4;
                    if(h.Mode=="return"&&route.Length()<1.6f&&h.Time<=0)State("patrol");
                    h.Blocked=0;
                }
                Go(route,h.Mode=="return"?3.6f:1.55f);
                break;
            }
            case "warning":
                Turn(offset,3.7f);
                // A passing tree trunk should not end the encounter or
                // let the hunter finish its warning behind cover.
                if(range>19||h.Lost>.35f)State("return",4);
                else if(h.Time<=0 && h.Lost==0)State("chase");
                break;
            case "chase":
                h.Pursuit+=dt;
                if(h.Lost>2.2f||h.Blocked>1.2f||range>24||h.Pursuit>13||(!Wilderness && hunter.Position.Z> -7)){
                    State("distracted",5.5f);break;
                }
                if(h.Lost>0){
                    // Search only as far as the last observed or heard point.
                    // Slow down there and stop short of a closed passage.
                    if(range>.6f){
                        Turn(offset,6);
                        var at=here+Heading*.45f;
                        if(Dry(at)&&Stock.Passable(at,.54f)&&!Trees.Blocked(at.X,at.Y,.59f))
                            motion=Heading*Min(6.65f,range*2)*Max(0,Heading.Dot(offset.Normalized()));
                    }
                }else if(range<=4.7f&&Abs(hunter.Position.Y-target.Y)<2.35f){
                    Turn(offset,8);
                    if(range<.4f||Heading.Dot(offset.Normalized())>.988f){
                        h.Angle=range>.08f?Face(offset):h.Angle;
                        State("windup",Windup);
                    }
                }else Go(offset,6.65f);
                break;
            case "windup":
                // No target tracking once the head dips. The attack sweeps its
                // actual path, so a sidestep works and a wall stops the strike.
                if(h.Time<=0)State("lunge",Leap);
                break;
            case "lunge":
                motion=Heading*13.5f;
                break;
            case "recover":
                if(h.Time<=0){
                    if(h.Misses>=2||h.Pursuit>11||range>14)State("distracted",h.Misses>=2?12:6);
                    else State("chase");
                }
                break;
            case "distracted":
                if(h.Time<=0)State("return",6);
                break;
        }
        hunter.Rotation=new(0,h.Angle,0);
        hunter.Velocity=new(motion.X,hunter.Velocity.Y,motion.Y);
        Drive(hunter,new(motion.X,0,motion.Y),dt,false);
        h.Pos=new(hunter.Position);
        h.Speed=Flat(hunter.GetRealVelocity()).Length();
        h.Blocked=motion.LengthSquared()>1&&h.Speed<.3f?h.Blocked+dt:0;
        if(h.Mode=="lunge"&&found){
            Vector2 delta=Flat(target-hunter.Position);
            float forward=delta.Dot(Heading);
            bool person=players.ContainsKey(h.Target);
            if(!h.Struck && forward>=-.55f && forward<(person?1.55f:2.12f) &&
                Abs(delta.Cross(Heading))<(person?.93f:1.5f)&&Abs(target.Y-hunter.Position.Y)<2.2f&&See(target)){
                h.Struck=true;
                Bite(h.Target);
            }
            // MoveAndSlide is good for walking, but the first wall impact
            // ends a committed leap. Otherwise it can slide around a post
            // and score a bite on the far side while keeping its old heading.
            if(h.Mode=="lunge" && (h.Time<=0 || hunter.IsOnWall())){
                if(!h.Struck)h.Misses++;
                State("recover",PauseAfter);
            }
        }
    }
}
