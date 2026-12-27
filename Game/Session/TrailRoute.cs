using Godot;
using System;
using System.Collections.Generic;
using static System.MathF;

public partial class Expedition {
    // Plan on the same coast, solids and opening widths used by construction.
    // The small clearance margin leaves room for actual turn acceleration.
    bool ClearFootprint(Vector2 p,Follower avoid,float radius=DinoRadius+.07f){
        if(!Dry(p) || Trees.Blocked(p.X,p.Y,radius) || !Stock.Passable(p,radius))return false;
        if(avoid==null)return true;
        if(crowd.Count>0){
            foreach(var (at,own) in crowd){
                var gap=at.DistanceSquaredTo(p);
                if(gap<4.08f && gap<=own)return false;
            }
            return true;
        }
        // Allow an already crowded animal to take a step away from its neighbour.
        bool Near(string id,Vector2 point){
            var separation=point.DistanceSquaredTo(p);
            return separation<4.08f && id!=avoid.Id && !Dead(id) &&
                separation<=point.DistanceSquaredTo(avoid.Position);
        }
        if(!Survival && Near(DinoId,Flat(Dino.Position)))return false;
        foreach(var b in herd)if(Near(b.State.Id,b.Pos))return false;
        return true;
    }

    bool ClearStride(Vector2 a,Vector2 b,Follower avoid,float radius=DinoRadius+.07f){
        float distance=a.DistanceTo(b);
        int steps=Math.Max(1,(int)Ceiling(distance/.38f));
        float rise=distance/steps*.97f+.01f;
        float level=Land.Height(a.X,a.Y);
        for(int i=1;i<=steps;i++){
            var point=a.Lerp(b,(float)i/steps);
            float y=Land.Height(point.X,point.Y);
            if(Abs(y-level)>rise || !ClearFootprint(point,avoid,radius))return false;
            level=y;
        }
        return true;
    }

    Footing footing;
    // Some way up or down nearly every face is shorter than this. An animal
    // that would have to go farther stays and says so.
    const float LongestWay=170;
    // Corners were placed with full clearance. Allow for a wide turn.
    const float Brush=DinoRadius-.08f;

    bool NextTurn(Follower f,Member leader,Vector2 goal,float stop,out Vector2 next){
        var pos=f.Position;
        var avoid=f.Skirt?f:null;
        next=goal;
        f.Waiting=false;
        // Bypass the planner on a clear run. Revisit a moving goal on a
        // short cadence and invalidate immediately when ground or gates change.
        bool moved=f.Goal.DistanceSquaredTo(goal)>2.25f;
        bool update=moved || Seconds>=f.Recheck;
        if(f.Failed && !update)return false;
        if(update){
            f.Goal=goal;f.Recheck=Seconds+.18;
            // A line may be clear for one stride at a time and still run along
            // the shoulder of a face, where a wide body slides off.
            if(ClearStride(pos,goal,avoid) && footing.Clear(pos,goal,.3f,1.2f)){f.Straight();return true;}
        }
        var path=f.Corners;
        if(f.Round)KeepRound(f,goal,stop,update);
        else if(path.Count>0 && (moved || update && !ClearStride(pos,path[^1],avoid,DinoRadius)))
            path.Clear();
        bool turning=path.Count>0;
        while(path.Count>0 && pos.DistanceSquaredTo(path[^1])<.18f)path.RemoveAt(path.Count-1);
        if(path.Count==0){
            if(f.Quest is {Done:false}){f.Waiting=true;return true;}
            if(!update && f.Quest==null && (!turning || ClearStride(pos,goal,avoid)))return true;
            f.Failed=f.Round=false;
            // Neighbours move and a gate has a queue, so search those locally.
            // A full search that finds nothing is dear, so leave some time
            // before the next one when it is only neighbours in the way.
            if(path.Count==0 && (f.Gate!=null || f.Skirt && Seconds>=f.Around) &&
                !FindDetour(f,goal,stop,avoid) && f.Gate==null)f.Around=Seconds+.6;
            if(path.Count==0 && f.Gate==null && Seconds>=f.Retry){
                var found=f.Quest??AskRound(f,goal,stop);
                if(!found.Done){f.Waiting=true;return true;}
                f.Quest=null;
                if(found.Found)TakeRound(f,found);
                else {
                    // The land may also be shaped a little steeper than any
                    // way the seed made. Check that close by.
                    if(Abs(Land.Height(pos.X,pos.Y)-Land.Height(goal.X,goal.Y))<3.5f)FindDetour(f,goal,stop,avoid);
                    f.Reason=found.Sealed?"Clear a path":"No way round nearby";
                    if(path.Count==0)f.Retry=Seconds+(found.Sealed?.5:3);
                }
            }
            // The answer of the last search stands until the next one, so that an
            // animal with no way keeps saying the same thing.
            if(path.Count>0)f.Reason=null;
            // The leader's own steps still lead there, however far that is.
            else if(f.Gate==null)Retrace(f,leader,avoid);
            if(path.Count==0){
                // A player can stand closer to a wall than an animal. If we
                // can approach on this side, stop in reach instead of pacing.
                if(stop>2 && pos.DistanceTo(goal)<stop+.4f && ClearStride(pos,goal,null,PlayerRadius))return true;
                f.Failed=true;f.Recheck=Seconds+.78;f.Skirt=false;
                return false;
            }
        }
        if(path.Count>0)next=path[^1];
        return true;
    }

    // Join the newest footprint in reach, even one that first leads away. At
    // the last one before a leap or a narrow gap there is nothing left to
    // follow. Never direct a mount to a point suitable only for the walker.
    void Retrace(Follower f,Member leader,Follower avoid){
        var pos=f.Position;
        var marks=leader.Escort.Tracks;
        for(int i=marks.Count-1;i>=0;i--){
            if(marks[i].DistanceSquaredTo(pos)>100 || !ClearStride(pos,marks[i],avoid))continue;
            if(marks[i].DistanceSquaredTo(pos)>.5f)f.Corners.Add(marks[i]);
            return;
        }
    }

    Footing.Quest AskRound(Follower f,Vector2 goal,float stop){
        f.Toward=goal;
        var from=f.Position;
        return f.Quest=footing.Ask(new(){From=from,To=goal,Room=DinoRadius,Limit=LongestWay,Near=3.1f,
            Meets=p=>ClearStride(p,goal,null,Brush) || stop>2 && p.DistanceTo(goal)<stop && ClearStride(p,goal,null,PlayerRadius),
            Leaves=p=>StepsClear(from,p,.5f)});
    }
    // From the top of a ledge or the shoulder of a face, any step that isn't
    // a drop is better than staying.
    bool StepsClear(Vector2 from,Vector2 to,float radius)=>ClearStride(from,to,null,radius) ||
        (!ClearFootprint(from,null,radius) || Land.Steep(from,.5f)) &&
        Abs(Land.Height(from.X,from.Y)-Land.Height(to.X,to.Y))<1.05f*from.DistanceTo(to)+.3f;
    // Whether the ground between two points climbs or drops more steeply than
    // anything on legs can take.
    bool Cliff(Vector2 a,Vector2 b,float grade=1.05f){
        int steps=Math.Max(1,(int)Ceiling(a.DistanceTo(b)/.5f));
        float most=a.DistanceTo(b)/steps*grade+.02f,last=Land.Height(a.X,a.Y);
        for(int i=1;i<=steps;i++){
            var p=a.Lerp(b,(float)i/steps);
            float h=Land.Height(p.X,p.Y);
            if(Abs(h-last)>most)return true;
            last=h;
        }
        return false;
    }
    void TakeRound(Follower f,Footing.Quest found){
        f.Corners.Clear();f.Corners.AddRange(found.Way);
        f.Round=true;
    }
    // The way holds while the leader moves on. Look again once it leads to
    // somewhere the leader has left, and keep walking until the answer comes.
    void KeepRound(Follower f,Vector2 goal,float stop,bool update){
        var path=f.Corners;
        if(f.Quest is {Done:true} found){
            f.Quest=null;
            if(found.Found)TakeRound(f,found);
        }
        if(!update || path.Count==0)return;
        // Cut corners only on ground with room to stand.
        if(path.Count>1 && footing.Clear(f.Position,path[^2],DinoRadius))path.RemoveAt(path.Count-1);
        else if(!footing.Clear(f.Position,path[^1],.8f)){path.Clear();return;}
        if(f.Quest==null && f.Toward.DistanceTo(goal)>Max(3,.25f*f.Position.DistanceTo(path[0])))AskRound(f,goal,stop);
    }

    // A bounded local A* search around obstructions. Grid origin is the
    // follower's current position, so no centering step can move it through
    // a fence. Costs and closed cells are shared scratch space on the host.
    readonly PriorityQueue<Vector2I,float> openRoute=new();
    readonly Dictionary<Vector2I,(float Cost,Vector2I From)> visitedRoute=new();
    readonly HashSet<Vector2I> closedRoute=new();
    bool FindDetour(Follower f,Vector2 goal,float stop,Follower avoid){
        Gather(avoid);
        bool found=Detour(f,goal,stop,avoid);
        crowd.Clear();
        return found;
    }
    bool Detour(Follower f,Vector2 goal,float stop,Follower avoid){
        const float step=.74f;
        var start=f.Position;
        Vector2 World(Vector2I cell)=>start+(Vector2)cell*step;
        openRoute.Clear();visitedRoute.Clear();closedRoute.Clear();
        openRoute.Enqueue(Vector2I.Zero,0);
        visitedRoute[Vector2I.Zero]=(0,default);
        int budget=840;
        while(budget>0 && openRoute.TryDequeue(out var cell,out _)){
            if(!closedRoute.Add(cell))continue;
            --budget;
            Vector2 here=World(cell);
            float remaining=here.DistanceTo(goal);
            if(cell!=Vector2I.Zero && (remaining<3.1f && ClearStride(here,goal,avoid) ||
                stop>2 && remaining<stop && ClearStride(here,goal,null,PlayerRadius))){
                // Save only bends. Each shortcut is swept at full body width.
                var path=f.Corners;
                var previous=here;
                path.Add(here);
                while(cell!=Vector2I.Zero){
                    var parent=visitedRoute[cell].From;
                    if(!ClearStride(World(parent),previous,avoid)){
                        previous=World(cell);
                        if(previous!=path[^1])path.Add(previous);
                    }
                    cell=parent;
                }
                return true;
            }
            for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++){
                var other=cell+new Vector2I(x,y);
                if(closedRoute.Contains(other))continue;
                bool diagonal=x!=0&&y!=0;
                float cost=visitedRoute[cell].Cost+(diagonal?1.414214f:1)*step;
                if(visitedRoute.TryGetValue(other,out var old) && old.Cost<=cost)continue;
                var at=World(other);
                if(!ClearFootprint(at,avoid)){closedRoute.Add(other);continue;}
                if(!ClearStride(here,at,avoid))continue;
                visitedRoute[other]=(cost,cell);
                openRoute.Enqueue(other,cost+at.DistanceTo(goal)*1.05f);
            }
        }
        return false;
    }
    // Where everybody else stands, and how far that is from this animal. A
    // search asks thousands of times, and nobody moves in between.
    readonly List<(Vector2 At,float Own)> crowd=new();
    void Gather(Follower avoid){
        crowd.Clear();
        if(avoid==null)return;
        void Add(string id,Vector2 at){if(id!=avoid.Id && !Dead(id))crowd.Add((at,at.DistanceSquaredTo(avoid.Position)));}
        if(!Survival)Add(DinoId,Flat(Dino.Position));
        foreach(var b in herd)Add(b.State.Id,b.Pos);
    }
}
