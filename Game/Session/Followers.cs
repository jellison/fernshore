using Godot;
using System;
using System.Collections.Generic;
using static System.MathF;

public partial class Expedition {
    // Follow orders belong to players. Paths, places in a queue and obstruction
    // reports are derived on the authority, never restored as permanent orders.
    sealed class Follower {
        public string Id, Leader, Problem;
        public Vector2 Position;
        public Segment Gate;
        public float Side, Stall;
        public int Layout=-1, Ground=-1;
        public double Joined, Recheck;
        public bool Settled, Failed, Skirt, Waiting;
        public float Wanted;
        public Vector2 Goal;
        public readonly List<Vector2> Corners=new();
        // A longer way round, where it leads, and what to say without one.
        public Footing.Quest Quest;
        public bool Round;
        public Vector2 Toward;
        public string Reason;
        public double Retry, Around;
        public void Replan(){
            Straight(); Recheck=0; Settled=false; Retry=0;
        }
        public void Straight(){
            Corners.Clear(); Failed=false; Round=false; Reason=null; Forget();
        }
        public void Forget(){
            if(Quest!=null)Quest.Dropped=true;
            Quest=null;
        }
    }
    sealed class Column {
        public Vector2 Heading, Last;
        public readonly List<Vector2> Tracks=new(TrailLength);
        public readonly List<Follower> Members=new(5);
    }
    const int TrailLength=160,GateMemory=36;
    readonly Dictionary<string,Follower> followers=new();
    Dictionary<string,string> guestTrouble;

    void ResetRoutes(){followers.Clear();guestTrouble=null;}
    void ResetFollower(string id){
        if(id==null)return;
        if(followers.Remove(id,out var f))f.Forget();
        if(id==DinoId)Blocked=false;
    }
    public int FollowingCount=>CountFollowers(PlayerId);
    public string FollowProblem(string id){
        if(id==null)return null;
        if(IsGuest)return guestTrouble?.GetValueOrDefault(id);
        return followers.TryGetValue(id,out var f)?f.Problem:null;
    }
    public string BlockedId {
        get {
            if(Following && FollowProblem(DinoId)!=null)return DinoId;
            foreach(var b in herd)
                if(b.State.Leader==PlayerId && FollowProblem(b.State.Id)!=null)return b.State.Id;
            return null;
        }
    }
    public string BlockedName=>BlockedId is {} id?AnimalName(id):null;
    public string BlockedAdvice=>FollowProblem(BlockedId);
    Dictionary<string,string> RouteReport(){
        Dictionary<string,string> report=null;
        foreach(var f in followers.Values)
            if(f.Problem!=null)(report??=new())[f.Id]=f.Problem;
        return report;
    }

    void PrepareFollowers(){
        // Use actual travel, so looking around or turning the camera in camp
        // cannot shuffle the herd. A dismount changes no follower identities.
        foreach(var u in players.Values){
            var column=u.Escort;
            var p=Flat(u.Body.Position);
            var delta=p-column.Last;
            if(column.Tracks.Count==0 || delta.LengthSquared()>64){
                column.Tracks.Clear();column.Tracks.Add(p);
                column.Heading=Vector2.Zero;column.Last=p;
            }else if(delta.LengthSquared()>.16f){
                var heading=delta.Normalized();
                column.Heading=column.Heading.Dot(heading)<-.45f?heading:
                    column.Heading.Lerp(heading,.43f).Normalized();
                column.Last=p;
                if(column.Tracks[^1].DistanceSquaredTo(p)>1){
                    if(column.Tracks.Count==TrailLength)column.Tracks.RemoveAt(0);
                    column.Tracks.Add(p);
                }
            }
            column.Members.Clear();
        }
        void Assign(string id,string leader,Vector2 at){
            if(leader==null || !players.TryGetValue(leader,out var owner)){
                if(id!=null && followers.Remove(id,out var old))old.Forget();
                return;
            }
            if(!followers.TryGetValue(id,out var f)||f.Leader!=leader)
                followers[id]=f=new Follower{Id=id,Leader=leader};
            f.Position=at;
            var group=owner.Escort;
            if(group.Heading==Vector2.Zero){
                var towards=Flat(owner.Body.Position)-at;
                group.Heading=towards.LengthSquared()>.01f?towards.Normalized():Vector2.Up;
            }
            group.Members.Add(f);
            if(f.Layout!=Stock.LayoutVersion || f.Ground!=Land.GroundVersion){
                // What it says stands until it has looked again, or the message would
                // flicker while somebody builds or uses the hoe.
                f.Replan();f.Layout=Stock.LayoutVersion;f.Ground=Land.GroundVersion;
                f.Gate=null;f.Stall=0;
            }
            FindCrossing(f,owner);
        }
        if(!Survival)Assign(DinoId,LeaderId,Flat(Dino.Position));
        foreach(var b in herd)Assign(b.State.Id,b.State.Leader,b.Pos);
    }

    void FindCrossing(Follower f,Member owner){
        var end=Flat(owner.Body.Position);
        if(f.Gate!=null){
            var g=f.Gate.Site;
            if(g.Local(end).Y*f.Side>0 && g.Local(f.Position).Y*f.Side<1.52f)return;
            f.Gate=null;f.Problem=null;f.Replan();
        }
        // Honor a crossing the player actually chose. If that opening is too
        // small, prefer a usable livestock gate on the same run of fence.
        float best=1;
        foreach(var gate in Stock.Parts){
            var site=gate.Site;
            if(!site.IsGate)continue;
            var a=site.Local(f.Position);var b=site.Local(end);
            if(a.Y*b.Y>=0 || Abs(a.Y)>15)continue;
            float t=a.Y/(a.Y-b.Y);
            if(t>best)continue;
            float cut=Abs(Mathf.Lerp(a.X,b.X,t));
            if(cut>2.2f){
                if(cut>5.5f || !UsedGate(owner.Escort,site,b.Y))continue;
            }
            best=t;f.Gate=gate;f.Side=Sign(b.Y);
        }
        if(f.Gate==null)return;
        if(f.Gate.Gap<2*DinoRadius){
            var site=f.Gate.Site;
            float closest=12.1f;
            foreach(var alt in Stock.Parts){
                if(!alt.Site.IsGate || alt.Gap<2*DinoRadius || alt.Site.Turned!=site.Turned)continue;
                var offset=site.Local(alt.Site.Xz);
                if(Abs(offset.Y)>.1f || Abs(offset.X)>=closest)continue;
                closest=Abs(offset.X);f.Gate=alt;
            }
        }
        f.Joined=Seconds;f.Replan();
    }
    static bool UsedGate(Column group,Site site,float side){
        for(int i=group.Tracks.Count-1;i>Math.Max(0,group.Tracks.Count-GateMemory);i--){
            var a=site.Local(group.Tracks[i]);var b=site.Local(group.Tracks[i-1]);
            if(a.Y*side>=0 && b.Y*side<0)return Abs(a.X)<2;
        }
        return false;
    }
    int QueuePosition(Follower f){
        int index=0;
        foreach(var other in followers.Values){
            if(other==f || other.Gate!=f.Gate)continue;
            float d=other.Position.DistanceSquaredTo(f.Gate.Site.Xz);
            float mine=f.Position.DistanceSquaredTo(f.Gate.Site.Xz);
            if(other.Joined<f.Joined || other.Joined==f.Joined &&
                (d<mine || d==mine && string.CompareOrdinal(other.Id,f.Id)<0))index++;
        }
        return index;
    }
    Vector2 Destination(Follower f,Member leader,out float stop,out float maxSpeed,out string obstruction){
        var group=leader.Escort;
        var target=Flat(leader.Body.Position);
        bool bracken=f.Id==DinoId;
        maxSpeed=bracken?7.8f:8.5f;
        stop=bracken?3.05f:3.15f;
        obstruction=null;
        if(f.Gate is {} gate){
            var site=gate.Site;
            var axis=site.Axis;
            var normal=new Vector2(-axis.Y,axis.X)*f.Side;
            var local=site.Local(f.Position);
            int queue=QueuePosition(f);
            float entry=gate.Gap<2*DinoRadius?1.52f:2.12f;
            maxSpeed=bracken?3.1f:3.45f;
            stop=.08f;
            if(gate.Gap<2*DinoRadius)obstruction=gate.Open?"Widen the gate":"Open the gate";
            if(queue>0){
                // Stagger the waiting animals so their long tails clear the
                // head behind them. Center the queue in a narrow corridor.
                var middle=site.Xz-normal*(entry+queue*4.25f);
                var staggered=middle+axis*((queue%2==1?-1:1)*1.4f);
                return ClearFootprint(staggered,null)?staggered:middle;
            }
            if(obstruction!=null)return site.Xz-normal*entry;
            if(local.Y*f.Side<-.85f && Abs(local.X)>.32f)return site.Xz-normal*entry;
            return site.Xz+normal*2.18f;
        }
        if(group.Members.Count<=1)return target;
        int slot=group.Members.IndexOf(f);
        var forward=group.Heading;
        var right=new Vector2(-forward.Y,forward.X);
        int row=slot/2;
        float lane=(slot%2==0?-1:1)*1.86f;
        if(slot%2==0 && slot+1==group.Members.Count)lane=0;
        var offset=right*lane-forward*(3.05f+3.9f*row);
        var place=target+offset;
        // Do not put a slot back through the opening the herd just crossed.
        if(ClearStride(target,place,null)){
            stop=.3f;return place;
        }
        // Collapse to a line on the leader's real route on bends and in
        // constricted terrain. Keep the last destination inside the coast.
        float gap=3.05f+2.6f*slot;
        var prev=target;
        for(int i=group.Tracks.Count-1;i>=0;i--){
            var mark=group.Tracks[i];
            float length=prev.DistanceTo(mark);
            if(length>=gap){
                var sample=prev.MoveToward(mark,gap);
                if(ClearFootprint(sample,null)){stop=.4f;return sample;}
                break;
            }
            prev=mark;gap-=length;
        }
        return target;
    }

    Vector2 SteerFollower(string id,CharacterBody3D body,Member leader,float dt){
        var f=followers[id];
        var p=f.Position;
        var goal=Destination(f,leader,out float stop,out float cap,out string obstacle);
        if(f.Wanted>.9f && Flat(body.GetRealVelocity()).LengthSquared()<.09f)f.Stall+=dt;
        else f.Stall=0;
        if(f.Stall>.5f && !f.Skirt){f.Skirt=true;f.Replan();}
        if(f.Stall>1.3f){f.Stall=0;f.Replan();}
        if(MakeWay(f,leader) is {} aside){
            f.Settled=false;f.Problem=null;f.Wanted=0;
            return aside;
        }
        if(f.Settled && goal.DistanceTo(p)<stop+.5f && f.Goal.DistanceTo(goal)<.55f){
            f.Problem=obstacle;f.Wanted=0;return Vector2.Zero;
        }
        f.Settled=false;
        if(!NextTurn(f,leader,goal,stop,out var next)){
            f.Problem=obstacle??f.Reason??"Clear a path";f.Wanted=0;return Vector2.Zero;
        }
        if(f.Waiting){f.Wanted=0;return Vector2.Zero;}
        f.Problem=f.Stall>1.0f?obstacle??"Clear a path":null;
        var diff=next-p;
        float dist=diff.Length();
        bool direct=f.Corners.Count==0;
        if(direct && dist<stop+.07f){
            f.Settled=true;f.Goal=goal;f.Problem=obstacle;
            f.Wanted=0;f.Skirt=false;return Vector2.Zero;
        }
        // Take a long way round at a run, but slow down for its bends.
        float speed=direct?(dist-stop)*(id==DinoId?2f:2.2f):Min(f.Round?cap:Trot,Sqrt(29*dist));
        if(obstacle!=null && direct && dist<.5f)f.Problem=obstacle;
        f.Wanted=Math.Clamp(speed,0,cap);
        return diff.Normalized()*f.Wanted;
    }

    // A pack animal fills a gap between two rocks. When its leader walks into
    // it, it steps aside, or backs off where there is no room beside it.
    Vector2? MakeWay(Follower f,Member leader){
        var wish=new Vector2(leader.Control.X,leader.Control.Z);
        if(wish.LengthSquared()<.09f || Seconds-leader.LastInput>.5)return null;
        var ride=RideBody(leader);
        var apart=f.Position-Flat((ride??leader.Body).Position);
        if(apart.Length()>DinoRadius+(ride==null?PlayerRadius:DinoRadius)+.4f || apart.Dot(wish)<.6f*apart.Length()*wish.Length())return null;
        wish=wish.Normalized();
        float side=wish.Cross(apart)>=0?1:-1;
        for(int i=0;i<5;i++){
            var way=wish.Rotated(i switch{0=>side*1.35f,1=>side*.8f,2=>-side*1.35f,3=>-side*.8f,_=>0});
            if(ClearStride(f.Position,f.Position+way*1.3f,f,DinoRadius-.05f))return way*(i<4?3.4f:5);
        }
        return null;
    }
}
