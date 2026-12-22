using Godot;
using System;
using System.Linq;
using System.Collections.Generic;
using static System.MathF;

public partial class Expedition {
    public DangerState Danger {get;private set;}
    public float Health=>me?.Hp??100;
    public float DodgeCooldown=>Max(0,(float)((me?.NextDodge??0)-Seconds));
    internal const float Warning=.5f,Windup=.28f;
    const float ChaseSpeed=10f,Leap=.26f,LeapSpeed=19f,PauseAfter=.84f,HitPause=.55f,WatchRadius=92f;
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
    readonly Vector2[] spawnSamples=new Vector2[4];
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
    void SpawnDanger(HunterState restored=null){
        heard=0;lastPrey=null;Danger=new();bundles.Clear();raptor=null;
        baselineRun=Baseline;
        // The other woodland samples only space resources and animals during generation.
        if(!Wilderness)spawnSamples[0]=MeadowSite(new Vector2(Land.Trail(-49)+3.2f,-49),.62f,
            v=>v.Y< -40 && v.X>Land.Trail(v.Y)+1);
        var at=restored==null?spawnSamples[0]:Flat(restored.Pos.Vec());
        hunter=Person("Utahraptor",.53f,1.94f,32,7,at);
        Hunt.Pos=new Point(hunter.Position);
        Hunt.Angle=restored?.Angle??(Wilderness?Face(spawnSamples[1]-spawnSamples[0]):2.7f);
        hunter.Rotation=new(0,Hunt.Angle,0);
        if(!Dedicated)hunter.AddChild(raptor=new RaptorVisual{Ground=Land.Height});
    }
    void RestoreDanger(DangerState state){
        if(state==null)return;
        AcceptDanger(state,true);
        hunter.Velocity=Vector3.Zero;
        // A save can be opened by a new host. A player must still be present
        // at the bedside for treatment to complete.
        if(!IsGuest){
            Danger.Aid.Clear();
            // A pre-P4.12 return has no destination in the new world. Keep the
            // original identity and resume right where the animal was saved.
            if(Hunt.Waypoint!=null){
                // Old grazing walks also aimed at fixed spawn offsets. Discard
                // only those walks, preserving flights, sleep and taming.
                foreach(var b in herd)if(b.State is {Trait:null,Mood:"roam"} a){
                    a.Mood="graze";a.Timer=2;a.Destination=a.Pos;
                }
                Hunt.Waypoint=null;
            }
            if(Hunt.Mode=="return")State("patrol");
            if(Hunt.Mode=="warning")Hunt.Time=Min(Hunt.Time,Warning);
            if(Hunt.Mode=="windup")Hunt.Time=Min(Hunt.Time,Windup);
            if(Hunt.Mode=="lunge")Hunt.Time=Min(Hunt.Time,Leap);
        }
    }
    void AcceptDanger(DangerState state,bool first){
        if(IsGuest&&!first){
            foreach(var (id,w) in state.Wounds){
                var old=InjuryOf(id)?.Stage;
                if(old==w.Stage)continue;
                if(w.Stage=="dead")Tell(AnimalName(id)+" died   ·   "+w.Cause,7);
                else if(w.Stage=="wounded")Tell(AnimalName(id)+" can walk again   ·   J   Lead home",4);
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
        float duration=Hunt.Mode switch{"warning"=>Warning,"windup"=>Windup,"lunge"=>Leap,"recover"=>Hunt.Struck?HitPause:PauseAfter,_=>1};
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
        h.Mode=mode;h.Time=time;h.Blocked=0;h.RoamGoal=null;
        if(mode=="warning"||mode=="windup")Cue(mode,hunter.Position);
        if(mode=="lunge"){h.Struck=false;Cue("snap",hunter.Position);}
        if(mode is "patrol" or "distracted"){
            lastPrey=null;h.Target=null;h.Lost=h.Pursuit=h.Misses=0;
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
    // "patrol" remains the neutral mode on disk and the wire. Every walk
    // starts at the animal's feet, including the one after a failed hunt.
    Vector2 RoamHunter(Vector2 here){
        var h=Hunt;
        if(h.Time>0)return default;
        if(h.RoamGoal is Point goal){
            var leg=Flat(goal.Vec())-here;
            if(leg.LengthSquared()>.64f && leg.LengthSquared()<20*20 && h.Blocked<.65f &&
               ClearFootprint(here+leg.Normalized()*.7f,null,.55f))return leg;
            h.RoamGoal=null;
            h.Blocked=0;
            if(leg.LengthSquared()<=.64f && h.RoamStep%3==0){
                h.Time=1.25f+.45f*(h.RoamStep%5);
                return default;
            }
        }
        h.RoamStep=h.RoamStep==int.MaxValue?1:h.RoamStep+1;
        var rng=new System.Random(unchecked(Seed*8387+h.RoamStep*104729));
        var preferred=Heading.Rotated((rng.NextSingle()-.5f)*3.6f);
        float length=7+10*rng.NextSingle();
        float side=rng.Next(2)==0?1:-1;
        for(int i=0;i<24;i++){
            // Try both sides before turning around, then shorter paths in tight spaces.
            int n=i%12;
            var dir=preferred.Rotated(((n+1)/2)*(n%2==0?side:-side)*PI/6);
            var at=here+dir*(i<12?length:3.5f);
            if(!ClearStride(here,at,null,.62f))continue;
            h.RoamGoal=new Point(Surface(at));
            return at-here;
        }
        h.Time=1.25f; // Recheck a blocked pen without scanning every frame.
        return default;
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
        // A wild chase can carry the hunter into a different clearing.
        // Prey gets a head start during the call. Don't harry the same four
        // grazers continuously, or break a dart tame by targeting a sleeper.
        if(chosen==null && h.PreyRest<=0){
            foreach(var b in herd)if(b.State.Trait==null && b.State.Mood!="resting")
                Sense(b.State.Id,b.Body.Position,0,false);
            if(chosen!=null)h.PreyRest=28;
        }
        if(chosen!=null){h.Target=chosen;h.Misses=0;h.Pursuit=h.Lost=0;State("warning",Warning);}
    }
    void RiskTick(float dt){
        if(baselineRun)return;
        // Handle bleeding even when all players have left this encounter.
        Triage(dt);
        if(!players.Values.Any(u=>u.Body.Position.DistanceSquaredTo(hunter.Position)<=WatchRadius*WatchRadius))return;
        var h=Hunt;
        h.Health.Recover(Seconds);
        var here=Flat(hunter.Position);
        Vector2 motion=default;
        void Turn(Vector2 dir,float rate){
            if(dir.LengthSquared()>.001f)h.Angle=Mathf.RotateToward(h.Angle,Face(dir),dt*rate);
        }
        void Go(Vector2 diff,float speed){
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
            Turn(heading,speed>5?8.5f:3.2f);
            var d=Heading;
            float align=Max(0,d.Dot(heading));
            motion=d*speed*align;
        }
        h.PreyRest=Max(0,h.PreyRest-dt);
        // Tick idle pauses, but never shorten the very first warning frame.
        bool startingPatrol=h.Mode=="patrol";
        if(startingPatrol){
            h.Time=Max(0,h.Time-dt);
            Detect();
        }
        bool found=TargetPos(h.Target,out var target);
        Beast prey=found?herd.Find(b=>b.State.Id==h.Target && b.State.Trait==null):null;
        if(h.Target!=null&&(!found||prey?.State.Mood=="resting"))State("distracted",3);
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
            case "patrol":{
                var route=RoamHunter(here);
                if(route!=Vector2.Zero)Go(route,1.45f+.19f*(h.RoamStep%4));
                break;
            }
            case "warning":
                Turn(offset,3.7f);
                // A passing tree trunk should not end the encounter or
                // let the hunter finish its warning behind cover.
                if(range>19||h.Lost>.35f)State("distracted",2);
                else if(h.Time<=0 && h.Lost==0)State("chase");
                break;
            case "chase":
                h.Pursuit=Min(60,h.Pursuit+dt);
                if(h.Lost>2.2f||h.Blocked>1.2f||range>26||(prey!=null&&h.Pursuit>=2.6f)){
                    State("distracted",5.5f);break;
                }
                if(h.Lost>0){
                    // Search only as far as the last observed or heard point.
                    // Slow down there and stop short of a closed passage.
                    if(range>.6f){
                        Turn(offset,6);
                        var at=here+Heading*.45f;
                        if(Dry(at)&&Stock.Passable(at,.54f)&&!Trees.Blocked(at.X,at.Y,.59f))
                            motion=Heading*Min(ChaseSpeed,range*3)*Max(0,Heading.Dot(offset.Normalized()));
                    }
                }else if(prey!=null){
                    // Wild encounters are short chases, not tame injuries.
                    // Leave a cornered grazer a chance to scatter, then rest.
                    if(range<2.65f){
                        Scatter(prey,here,true,true);
                        State("distracted",4);
                    }else Go(offset,ChaseSpeed);
                }else if(range<=3.65f&&Abs(hunter.Position.Y-target.Y)<2.35f){
                    // Lead a running player only before committing. A change
                    // of direction after the crouch can still evade the leap.
                    var aim=offset;
                    if(players.TryGetValue(h.Target,out var person)){
                        var speed=Flat(person.Body.Velocity);
                        var across=speed.Slide(offset.Normalized());
                        aim+=across.LimitLength(7.5f)*Min(.38f,range*.14f);
                    }
                    Turn(aim,11);
                    if(range<.4f||Heading.Dot(aim.Normalized())>.98f){
                        h.Angle=range>.08f?Face(aim):h.Angle;
                        State("windup",Windup);
                    }
                }else Go(offset,ChaseSpeed);
                break;
            case "windup":
                // Carry the charge into the crouch without steering on a
                // dodging player. A stationary target takes the same leap.
                if(h.Time<=0)State("lunge",Leap);
                else if(range>2.25f)motion=Heading*6.6f;
                break;
            case "lunge":
                motion=Heading*LeapSpeed;
                break;
            case "recover":
                if(h.Time<=0){
                    if(h.Misses>=2||range>18)State("distracted",h.Misses>=2?12:6);
                    else State("chase");
                }
                break;
            case "distracted":
                if(h.Health.Hp==0 && h.Time>7)Go(Heading*10,5.5f);
                if(h.Time<=0)State("patrol");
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
                State("recover",h.Struck?HitPause:PauseAfter);
            }
        }
    }
}
