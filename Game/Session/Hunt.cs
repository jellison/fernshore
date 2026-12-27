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
    // Every hunter with a body in the scene. The rest of a continent's
    // population waits in Population.cs until somebody comes near.
    readonly List<Stalker> hunters=new();
    sealed class Stalker {
        public HunterState State;
        public CharacterBody3D Body;
        public RaptorVisual Skin;
        // Short-lived sensory history belongs to the authority. If a chase is
        // restored behind cover, wait for sight or a call before moving again.
        public Vector2? LastPrey;
        // A way round a face, with the next corner last. It is worked out again
        // after a restore, like everything else here.
        public readonly List<Vector2> Way=new();
        public Footing.Quest Quest;
        public Vector2 Toward;
        public bool Open;
        public double Look,Rough;
        // Where the prey stood that it could not get to.
        public Vector2? Shunned;
        public void Forget(){
            if(Quest!=null)Quest.Dropped=true;
            Quest=null;Way.Clear();
        }
        public Vector2 Pos=>Flat(Body.Position);
        public Vector2 Heading=>new(-Sin(State.Angle),-Cos(State.Angle));
        public bool Rushing=>State.Mode is "chase" or "windup" or "lunge";
        public bool Committed=>State.Mode is "windup" or "lunge";
        public void Remember(Vector3 at)=>LastPrey=Flat(at);
    }
    int heard;
    readonly Dictionary<string,RecoveryArt> bundles=new();
    bool Baseline=>loopback && OS.GetCmdlineUserArgs().Contains("--baseline") &&
        OS.GetCmdlineUserArgs().Any(a=>a.StartsWith("--probe=field-"));
    bool baselineRun;
    public string AnimalName(string id)=>!Survival && id==DinoId?"Bracken":herd.Find(b=>b.State.Id==id)?.Name;
    public Vector3 AnimalPosition(string id)=>!Survival && id==DinoId?Dino.Position:herd.Find(b=>b.State.Id==id)?.Body.Position??Vector3.Zero;
    Wound InjuryOf(string id)=>id!=null?Danger?.Wounds.GetValueOrDefault(id):null;
    bool Down(string id)=>InjuryOf(id)?.Down==true;
    bool Impaired(string id)=>InjuryOf(id)?.Stage=="wounded";
    bool Dead(string id)=>InjuryOf(id)?.Stage=="dead";
    bool HunterOccupies(Vector2 at,float radius)=>hunters.Exists(s=>s.Body.IsInsideTree()&&s.Pos.DistanceTo(at)<radius+.56f);
    Stalker NearestHunter(Vector3 at,float range=float.PositiveInfinity){
        Stalker best=null;
        foreach(var s in hunters){
            float d=s.Body.Position.DistanceTo(at);
            if(d>=range)continue;
            best=s;range=d;
        }
        return best;
    }
    bool Hunted(string id)=>hunters.Exists(s=>s.State.Target==id);
    bool Threatened(Member u)=>hunters.Exists(s=>s.State.Mode is "warning" or "chase" or "lunge" or "windup" or "recover" &&
        s.Body.Position.DistanceTo(u.Body.Position)<30);
    Stalker AddHunter(HunterState state){
        // Hunters block one another, so two of them cannot share one spot.
        var body=Person("Utahraptor",.53f,1.94f,32,7|32,Lying(state.Pos,.04f));
        var s=new Stalker{State=state,Body=body};
        body.Rotation=new(0,state.Angle,0);
        if(!Dedicated)body.AddChild(s.Skin=new RaptorVisual{Ground=(x,z)=>Underfoot(x,z,body.Position.Y)});
        hunters.Add(s);
        return s;
    }
    void RemoveHunter(Stalker s){
        s.Forget();hunters.Remove(s);
        island.RemoveChild(s.Body);s.Body.QueueFree();
    }
    void StartDanger(){
        heard=0;Danger=new();bundles.Clear();hunters.Clear();
        baselineRun=Baseline;
    }
    // The practice coast and the regression scenarios use one hunter in a
    // known place. Continents fill themselves. See Population.cs.
    void StageHunter(){
        var at=MeadowSite(new Vector2(Land.Trail(-49)+3.2f,-49),.62f,v=>v.Y< -40 && v.X>Land.Trail(v.Y)+1);
        var state=new HunterState{Pos=new Point(Surface(at,.04f)),Angle=2.7f};
        state.Pos=new Point(AddHunter(state).Body.Position);
    }
    void RestoreDanger(DangerState state){
        AcceptDanger(state,true);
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
                else if(w.Stage=="wounded")Tell(AnimalName(id)+" can walk again   ·   J   Lead home",4);
                else if(w.Stage=="stable")Tell(AnimalName(id)+" stabilized   ·   Guard the recovery",4);
            }
        }
        // The live list owns every hunter from here on.
        Danger=state.With(new());
        ReceiveHunters(state.Hunters,first);
        if(first)heard=Danger.Serial;
        ApplyCasualties();
    }
    // Snapshots carry the hunters near one player. They come and go as that
    // player travels, so match them by identity.
    void ReceiveHunters(List<HunterState> states,bool first){
        foreach(var s in hunters.ToArray())if(first||!states.Exists(h=>h.Id==s.State.Id))RemoveHunter(s);
        foreach(var state in states){
            if(first && !IsGuest && Land.Continental){dormantHunters.Add(state);continue;}
            var s=hunters.Find(s=>s.State.Id==state.Id);
            if(s!=null){s.State=state;continue;}
            AddHunter(state).Body.Position=state.Pos.Vec();
        }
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
        float k=Min(1,dt*23);
        foreach(var s in hunters){
            var h=s.State;
            if(IsGuest){
                var target=h.Pos.Vec();
                s.Body.Position=s.Body.Position.DistanceSquaredTo(target)>9?target:s.Body.Position.Lerp(target,k);
                s.Body.Rotation=new(0,Mathf.LerpAngle(s.Body.Rotation.Y,h.Angle,k),0);
            }
            // On a continent it shows for as long as it has a body, past the end
            // of the fog and from the air. It still acts only inside WatchRadius.
            s.Body.Visible=!baselineRun&&(Land.Continental||s.Body.Position.DistanceTo(Walker.Position)<=WatchRadius);
            float duration=h.Mode switch{"warning"=>Warning,"windup"=>Windup,"lunge"=>Leap,"recover"=>h.Struck?HitPause:PauseAfter,_=>1};
            if(s.Body.Visible)s.Skin.Pose(dt,h.Speed,h.Mode,Math.Clamp(1-h.Time/duration,0,1));
        }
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
            marker.Position=Lying(c.Pos,.02f);
        }
    }
    void State(Stalker s,string mode,float time=0){
        var h=s.State;
        h.Mode=mode;h.Time=time;h.Blocked=0;h.RoamGoal=null;
        s.Forget();s.Shunned=null;s.Look=0;
        if(mode=="warning"||mode=="windup")Cue(mode,s.Body.Position);
        if(mode=="lunge"){h.Struck=false;Cue("snap",s.Body.Position);}
        if(mode is "patrol" or "distracted"){
            s.LastPrey=null;h.Target=null;h.Lost=h.Pursuit=h.Misses=0;
        }
    }
    bool See(Stalker s,Vector3 target){
        using var trace=PhysicsRayQueryParameters3D.Create(s.Body.Position+Vector3.Up*1.55f,target+Vector3.Up*1.13f,7);
        return GetWorld3D().DirectSpaceState.IntersectRay(trace).Count==0;
    }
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
    Vector2 RoamHunter(Stalker s){
        var h=s.State;
        var here=s.Pos;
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
        var rng=new System.Random(unchecked(Seed*8387+h.RoamStep*104729+h.Salt));
        var preferred=s.Heading.Rotated((rng.NextSingle()-.5f)*3.6f);
        float length=7+10*rng.NextSingle();
        float side=rng.Next(2)==0?1:-1;
        if(Stroll(s,preferred,length,side,12))return Flat(h.RoamGoal.Value.Vec())-here;
        h.Time=1.25f; // Recheck a blocked pen without scanning every frame.
        return default;
    }
    // Pick a clear walk near this heading.
    bool Stroll(Stalker s,Vector2 preferred,float length,float side,int turns){
        var here=s.Pos;
        for(int i=0;i<2*turns;i++){
            // Try both sides before turning around, then shorter paths in tight spaces.
            int n=i%turns;
            var dir=preferred.Rotated(((n+1)/2)*(n%2==0?side:-side)*PI/6);
            var at=here+dir*(i<turns?length:3.5f);
            if(!ClearStride(here,at,null,.62f))continue;
            s.State.RoamGoal=new Point(Surface(at));
            return true;
        }
        s.State.RoamGoal=null;
        return false;
    }

    // About seven seconds at a run. A hunter leaves prey that is farther round.
    const float LongestHunt=70,HunterRoom=.62f;
    enum Course { Open,Round,Unsure,None }
    // A face stops a hunter as surely as it stops the player, so it takes the
    // way round if there is one. Trees and walls are left to its footwork.
    Course Approach(Stalker s,Vector2 to,float longest,out Vector2 next){
        next=to;
        var here=s.Pos;
        bool look=Seconds>=s.Look;
        if(look){
            s.Look=Seconds+.1;
            // A bank may be gentle enough and still have rocks built into it.
            if(s.State.Blocked>.3f && ByFace(here))s.Rough=Seconds+6;
            s.Open=ClearStride(here,to,null,.55f) && footing.Clear(here,to,.2f,1.2f) ||
                s.Way.Count==0 && Seconds>=s.Rough && !Cliff(here,to,Coast.Climbable+.06f);
            if(s.Open)s.Forget();
        }
        if(s.Open)return Course.Open;
        var way=s.Way;
        while(way.Count>0 && here.DistanceSquaredTo(way[^1])<.7f)way.RemoveAt(way.Count-1);
        if(look && way.Count>1 && footing.Clear(here,way[^2],HunterRoom+.2f))way.RemoveAt(way.Count-1);
        else if(look && way.Count>0 && !footing.Clear(here,way[^1],.5f))way.Clear();
        if(s.Quest==null && (way.Count==0 || s.Toward.DistanceTo(to)>Max(3,.25f*here.DistanceTo(way[0])))){
            s.Toward=to;
            s.Quest=footing.Ask(new(){From=here,To=to,Room=HunterRoom,Limit=longest,Near=3.1f,
                Meets=p=>ClearStride(p,to,null,.3f),Leaves=p=>StepsClear(here,p,.4f)});
        }
        if(s.Quest is {Done:true} found){
            s.Quest=null;
            if(found.Found){way.Clear();way.AddRange(found.Way);}
            else if(way.Count==0)return Cliff(here,to)?Course.None:Course.Open;
        }
        if(way.Count==0)return Course.Unsure;
        next=way[^1];
        return Course.Round;
    }
    bool ByFace(Vector2 at){
        for(int i=0;i<8;i++)
            if(Land.Steep(at+Vector2.FromAngle(i*PI/4)*1.2f,.4f,Coast.Climbable))return true;
        return false;
    }
    // Out of reach. Pace once below the prey, then turn and walk off.
    void Abandon(Stalker s,Vector2 prey){
        var h=s.State;
        State(s,"distracted",8);
        s.Shunned=prey;
        h.RoamStep=h.RoamStep==int.MaxValue?1:h.RoamStep+1;
        float side=h.RoamStep%2==0?1:-1;
        Stroll(s,(prey-s.Pos).Normalized().Rotated(side*1.5f),4.5f,side,5);
    }
    // The rest of the time after giving up. An ordinary distraction stands.
    Vector2 WalkOff(Stalker s){
        var h=s.State;
        if(h.RoamGoal is not {} goal)return default;
        var leg=Flat(goal.Vec())-s.Pos;
        if(leg.LengthSquared()>.64f && h.Blocked<.5f)return leg;
        h.Blocked=0;
        if(s.Shunned is not {} prey){h.RoamGoal=null;return default;}
        s.Shunned=null;
        Stroll(s,(s.Pos-prey).Normalized(),12,1,7);
        return default;
    }
    void Detect(Stalker s){
        var h=s.State;
        var hunter=s.Body;
        float best=float.MaxValue;
        string chosen=null;
        void Sense(string id,Vector3 p,float noise,bool tame){
            var diff=Flat(p-hunter.Position);
            float d=diff.Length();
            if(d>19||Abs(p.Y-hunter.Position.Y)>6)return;
            float facing=diff.Normalized().Dot(s.Heading);
            float radius=(facing>.17f?13:5)+noise;
            if(d>radius||!See(s,p))return;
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
        if(chosen!=null){h.Target=chosen;h.Misses=0;h.Pursuit=h.Lost=0;State(s,"warning",Warning);}
    }
    void RiskTick(float dt){
        if(baselineRun)return;
        TickPopulations();
        // Handle bleeding even when all players have left this encounter.
        Triage(dt);
        // Hunters act only within view. Anything parked farther away is safe.
        foreach(var s in hunters)
            if(Settled(s.Pos) && players.Values.Any(u=>u.Body.Position.DistanceSquaredTo(s.Body.Position)<=WatchRadius*WatchRadius))Stalk(s,dt);
            else s.State.Speed=0;
    }
    void Stalk(Stalker s,float dt){
        var h=s.State;
        var hunter=s.Body;
        h.Health.Recover(Seconds);
        var here=s.Pos;
        Vector2 motion=default;
        void Turn(Vector2 dir,float rate){
            if(dir.LengthSquared()>.001f)h.Angle=Mathf.RotateToward(h.Angle,Face(dir),dt*rate);
        }
        void Go(Vector2 diff,float speed,bool charted=false){
            var heading=diff.Normalized();
            // Don't run off a face or into one. Already on it, any way will do.
            bool onFace=Land.Steep(here,.3f,1.1f);
            bool Clear(Vector2 dir){
                float level=Land.Height(here.X,here.Y);
                for(float step=.62f;step<Min(2.3f,diff.Length()+.05f);step+=.55f){
                    var at=here+dir*step;
                    float rise=Land.Height(at.X,at.Y);
                    if(Abs(rise-level)>1.1f*(step>.62f?.55f:.62f)+.05f && !onFace)return false;
                    level=rise;
                    if(Trees.Blocked(at.X,at.Y,.59f)||!Stock.Passable(at,.54f)||!Dry(at))return false;
                }
                return true;
            }
            if(!charted && !Clear(heading)){
                float turn=Sign(heading.AngleTo(s.Heading))>=0?1:-1;
                for(int n=1;n<=5;n++){
                    var v=heading.Rotated(turn*n*.36f);
                    if(Clear(v)){heading=v;break;}
                    v=heading.Rotated(-turn*n*.36f);
                    if(Clear(v)){heading=v;break;}
                }
            }
            Turn(heading,speed>5?8.5f:3.2f);
            var d=s.Heading;
            float align=Max(0,d.Dot(heading));
            motion=d*speed*align;
        }
        h.PreyRest=Max(0,h.PreyRest-dt);
        // Tick idle pauses, but never shorten the very first warning frame.
        bool startingPatrol=h.Mode=="patrol";
        if(startingPatrol){
            h.Time=Max(0,h.Time-dt);
            Detect(s);
        }
        bool found=TargetPos(h.Target,out var target);
        Beast prey=found?herd.Find(b=>b.State.Id==h.Target && b.State.Trait==null):null;
        if(h.Target!=null&&(!found||prey?.State.Mood=="resting"))State(s,"distracted",3);
        var offset=Flat(target)-here;
        if(found && h.Mode is "warning" or "chase"){
            if(See(s,target)){
                s.Remember(target);
                h.Lost=0;
            }else{
                // A moving player out of sight cannot steer the pursuer.
                h.Lost+=dt;
                offset=(s.LastPrey??here)-here;
            }
        }
        if(!startingPatrol && !(h.Mode=="warning" && h.Lost>0))h.Time=Max(0,h.Time-dt);
        float range=offset.Length();
        switch(h.Mode){
            case "patrol":{
                var route=RoamHunter(s);
                if(route!=Vector2.Zero)Go(route,1.45f+.19f*(h.RoamStep%4));
                break;
            }
            case "warning":
                Turn(offset,3.7f);
                // A passing tree trunk should not end the encounter or
                // let the hunter finish its warning behind cover.
                if(range>19||h.Lost>.35f)State(s,"distracted",2);
                else if(h.Time<=0 && h.Lost==0)State(s,"chase");
                break;
            case "chase":
                h.Pursuit=Min(60,h.Pursuit+dt);
                // Close enough to leap comes first, whatever lies between.
                bool near=h.Lost==0 && prey==null && range<=3.65f && Abs(hunter.Position.Y-target.Y)<2.35f;
                Vector2 next=default;
                var course=near?Course.Open:Approach(s,here+offset,
                    prey!=null?Max(4,(2.6f-h.Pursuit)*ChaseSpeed):LongestHunt,out next);
                if(course is Course.Round or Course.Unsure){
                    // It loses sight of the prey on the way and may first run
                    // away from it. Look around for a moment on arrival.
                    h.Lost=Min(h.Lost,1.2f);
                    if(h.Blocked>1.2f||range>40||(prey!=null&&h.Pursuit>=2.6f)){State(s,"distracted",5.5f);break;}
                    if(course==Course.Unsure){Turn(offset,6);break;}
                    var leg=next-here;
                    float bend=s.Way.Count>1?1-leg.Normalized().Dot((s.Way[^2]-next).Normalized()):0;
                    Go(leg,Min(ChaseSpeed,Max(4.5f,ChaseSpeed-5*bend+1.6f*(leg.Length()-1))),true);
                    break;
                }
                if(h.Lost>2.2f||h.Blocked>1.2f||range>26||(prey!=null&&h.Pursuit>=2.6f)){
                    State(s,"distracted",5.5f);break;
                }
                if(course==Course.None){Abandon(s,here+offset);break;}
                if(h.Lost>0){
                    // Search only as far as the last observed or heard point.
                    // Slow down there and stop short of a closed passage.
                    if(range>.6f){
                        Turn(offset,6);
                        var at=here+s.Heading*.45f;
                        if(Dry(at)&&Stock.Passable(at,.54f)&&!Trees.Blocked(at.X,at.Y,.59f))
                            motion=s.Heading*Min(ChaseSpeed,range*3)*Max(0,s.Heading.Dot(offset.Normalized()));
                    }
                }else if(prey!=null){
                    // Wild encounters are short chases, not tame injuries.
                    // Leave a cornered grazer a chance to scatter, then rest.
                    if(range<2.65f){
                        Scatter(prey,here,true,true);
                        State(s,"distracted",4);
                    }else Go(offset,ChaseSpeed);
                }else if(near){
                    // Lead a running player only before committing. A change
                    // of direction after the crouch can still evade the leap.
                    var aim=offset;
                    if(players.TryGetValue(h.Target,out var person)){
                        var speed=Flat(person.Body.Velocity);
                        var across=speed.Slide(offset.Normalized());
                        aim+=across.LimitLength(7.5f)*Min(.38f,range*.14f);
                    }
                    Turn(aim,11);
                    if(range<.4f||s.Heading.Dot(aim.Normalized())>.98f){
                        h.Angle=range>.08f?Face(aim):h.Angle;
                        State(s,"windup",Windup);
                    }
                }else Go(offset,ChaseSpeed);
                break;
            case "windup":
                // Carry the charge into the crouch without steering on a
                // dodging player. A stationary target takes the same leap.
                if(h.Time<=0)State(s,"lunge",Leap);
                else if(range>2.25f)motion=s.Heading*6.6f;
                break;
            case "lunge":
                motion=s.Heading*LeapSpeed;
                break;
            case "recover":
                if(h.Time<=0){
                    if(h.Misses>=2||range>18)State(s,"distracted",h.Misses>=2?12:6);
                    else State(s,"chase");
                }
                break;
            case "distracted":
                if(h.Health.Hp==0 && h.Time>7)Go(s.Heading*10,5.5f);
                else if(WalkOff(s) is var path && path!=Vector2.Zero)Go(path,2.6f);
                if(h.Time<=0)State(s,"patrol");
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
            float forward=delta.Dot(s.Heading);
            bool person=players.ContainsKey(h.Target);
            if(!h.Struck && forward>=-.55f && forward<(person?1.55f:2.12f) &&
                Abs(delta.Cross(s.Heading))<(person?.93f:1.5f)&&Abs(target.Y-hunter.Position.Y)<2.2f&&See(s,target)){
                h.Struck=true;
                Bite(s,h.Target);
            }
            // MoveAndSlide is good for walking, but the first wall impact
            // ends a committed leap. Otherwise it can slide around a post
            // and score a bite on the far side while keeping its old heading.
            if(h.Mode=="lunge" && (h.Time<=0 || hunter.IsOnWall())){
                if(!h.Struck)h.Misses++;
                State(s,"recover",h.Struck?HitPause:PauseAfter);
            }
        }
    }
}
