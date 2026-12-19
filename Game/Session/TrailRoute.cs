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
        // Allow an already crowded animal to take a step away from its neighbour.
        bool Near(string id,Vector2 point){
            var separation=point.DistanceSquaredTo(p);
            return id!=avoid.Id && !Dead(id) && separation<4.08f &&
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

    bool NextTurn(Follower f,Member leader,Vector2 goal,float stop,out Vector2 next){
        var pos=f.Position;
        var avoid=f.Skirt?f:null;
        next=goal;
        // Bypass the planner on a clear run. Revisit a moving goal on a
        // short cadence and invalidate immediately when ground or gates change.
        bool moved=f.Goal.DistanceSquaredTo(goal)>2.25f;
        bool update=moved || Seconds>=f.Recheck;
        if(f.Failed && !update)return false;
        if(update){
            f.Goal=goal;f.Recheck=Seconds+.18;
            if(ClearStride(pos,goal,avoid)){
                f.Failed=false;f.Corners.Clear();return true;
            }
        }
        var path=f.Corners;
        if(path.Count>0 && (moved || update && !ClearStride(pos,path[^1],avoid,DinoRadius)))
            path.Clear();
        bool turning=path.Count>0;
        while(path.Count>0 && pos.DistanceSquaredTo(path[^1])<.18f)path.RemoveAt(path.Count-1);
        if(path.Count==0){
            if(!update && (!turning || ClearStride(pos,goal,avoid)))return true;
            f.Failed=false;
            // Try recent footsteps before searching around a bend. Never
            // direct a mount to a point suitable only for the walker.
            if(f.Gate==null && pos.DistanceTo(goal)>7){
                var marks=leader.Escort.Tracks;
                for(int i=marks.Count-1;i>=0;i--){
                    var trail=marks[i];
                    if(goal.DistanceTo(trail)+1.25f>=goal.DistanceTo(pos))continue;
                    if(ClearStride(pos,trail,avoid)){path.Add(trail);break;}
                }
            }
            if(path.Count==0 && !FindDetour(f,goal,stop,avoid)){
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

    // A bounded local A* search around obstructions. Grid origin is the
    // follower's current position, so no centering step can move it through
    // a fence. Costs and closed cells are shared scratch space on the host.
    readonly PriorityQueue<Vector2I,float> openRoute=new();
    readonly Dictionary<Vector2I,(float Cost,Vector2I From)> visitedRoute=new();
    readonly HashSet<Vector2I> closedRoute=new();
    bool FindDetour(Follower f,Vector2 goal,float stop,Follower avoid){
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
}
