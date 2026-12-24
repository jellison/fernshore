using Godot;
using System;
using System.Collections.Generic;
using static System.MathF;

// How much room a ground animal has at every point of the loaded land, and the
// way round when something is in between. It is read from the ground, trunks,
// rocks and buildings as they are now, so a dug bank or a felled tree counts
// and nothing here knows how the land was made. Only the authority uses it.
//
// A search costs steps, never time, so the same world gives the same answer on
// any machine. All of them share a fixed number of steps in each tick.
sealed class Footing {
    // One tick may spend this many steps. Searches from earlier ticks leave the
    // rest to new ones, so that a short way is found as soon as it is asked for.
    const int StepsPerTick=2600,Continued=1700,MapCost=350;
    // No number of long searches may hold up a short one. The search with the
    // fewest steps so far goes next, a turn at a time, and the latest one also
    // gets what is left of the tick while it is brief. The oldest has its own
    // part of every tick, so long ones always get done as well.
    const int Turn=300,Brief=4500,Oldest=600,Spares=3;
    const float Pitch=.5f;
    const int Row=(int)(Coast.Tile/Pitch),Shift=6;
    // Room is kept in centimetres up to this limit.
    const int Most=150;
    // A search covers a square this many points wide, or 176 m.
    const int Span=352,Plots=Span/Row+2;
    // Steeper than this and nothing walks it. The ways between levels are
    // gentler everywhere. See Relief.cs.
    const float Steepest=Coast.Climbable;

    sealed class Plot {
        public readonly byte[] Room=new byte[Row*Row];
        public int Version;
    }
    static readonly Plot Closed=new();

    public sealed class Quest {
        public Vector2 From,To;
        // Half the width of the animal, and the longest way it would take.
        public float Room,Limit;
        // Whether the goal can be met from here. Only asked within Near of it.
        public float Near;
        public Func<Vector2,bool> Meets,Leaves;
        public bool Done,Found;
        // Walled in on either side, rather than too far round.
        public bool Sealed;
        // Corners with the next one last.
        public List<Vector2> Way;
        public float Length;
        public bool Dropped;
    }
    // Working storage for one search.
    sealed class Desk {
        public Quest Job;
        public int X,Z,Stamp,Version,Spent;
        // Everything the search has cost, including what it had to start over.
        public int Used;
        public bool Begun;
        public readonly Plot[] Maps=new Plot[Plots*Plots];
        public readonly float[] Cost=new float[Span*Span];
        public readonly int[] Seen=new int[Span*Span],Goal=new int[Span*Span];
        public readonly byte[] From=new byte[Span*Span];
        public readonly PriorityQueue<int,float> Open=new();
    }

    readonly Coast land;
    readonly Flora trees;
    readonly Camp stock;
    readonly Dictionary<Vector2I,Plot> plots=new();
    // Searches in the order they were asked for, and desks nobody is using.
    readonly List<Desk> running=new();
    readonly Stack<Desk> idle=new();
    readonly Queue<int> pool=new();
    int budget=StepsPerTick;
    public Footing(Coast ground,Flora flora,Camp camp){land=ground;trees=flora;stock=camp;}

    int Version=>unchecked(land.GroundVersion*31+stock.LayoutVersion*17+trees.CutVersion);

    // Trunks and rocks reach a little way into the next tile.
    public void Forget(Vector2I tile){
        for(int z=-1;z<=1;z++)for(int x=-1;x<=1;x++)
            if(x==0 && z==0)plots.Remove(tile);
            else if(plots.TryGetValue(tile+new Vector2I(x,z),out var plot))plot.Version=~Version;
    }

    public void Tick(){
        foreach(var desk in running.FindAll(d=>d.Job.Dropped))Clear(desk);
        budget=Continued;
        if(running.Count>0)Work(running[0],Oldest);
        while(budget>0 && running.Count>0){
            var next=running[0];
            foreach(var desk in running)if(desk.Used<next.Used)next=desk;
            Work(next,Turn);
        }
        budget=Math.Max(0,budget)+StepsPerTick-Continued;
        if(running.Count>0 && running[^1].Used<Brief)Work(running[^1],budget);
    }
    // Starts at once if this tick has steps left, so a short way is usually
    // there on return.
    public Quest Ask(Quest q){
        var desk=Seat(q);
        running.Add(desk);
        Work(desk,budget);
        return q;
    }
    // An animal waiting for an answer to an offer cannot be told later.
    public Quest Now(Quest q){
        int kept=budget;
        budget=int.MaxValue;
        Work(Seat(q),budget);
        budget=kept;
        return q;
    }
    Desk Seat(Quest q){
        if(!idle.TryPop(out var desk))desk=new();
        desk.Job=q;desk.Used=0;desk.Begun=false;
        return desk;
    }
    void Clear(Desk d){
        d.Job=null;
        running.Remove(d);
        if(idle.Count<Spares)idle.Push(d);
    }

    // Whether there is room all along a line. The first steps don't count,
    // because an animal may be standing in a tight spot already.
    public bool Clear(Vector2 from,Vector2 to,float room,float spare=0){
        int need=(int)(room*100);
        float length=from.DistanceTo(to);
        if(spare>0)(to,length)=(to.MoveToward(from,spare),Max(0,length-spare));
        for(float at=Min(1.2f,length);;at=Min(at+.35f,length)){
            var p=length>0?from.Lerp(to,at/length):to;
            int x=Mathf.RoundToInt(p.X/Pitch),z=Mathf.RoundToInt(p.Y/Pitch);
            if(PlotAt(new(x>>Shift,z>>Shift)).Room[(z&(Row-1))*Row+(x&(Row-1))]<need)return false;
            if(at>=length)return true;
        }
    }

    Vector2 At(Desk d,int n)=>new Vector2(d.X+n%Span,d.Z+n/Span)*Pitch;
    int RoomAt(Desk d,int x,int z){
        int i=((x+d.X)>>Shift)-(d.X>>Shift),j=((z+d.Z)>>Shift)-(d.Z>>Shift);
        var plot=d.Maps[j*Plots+i]??=PlotAt(new((x+d.X)>>Shift,(z+d.Z)>>Shift));
        return plot.Room[((z+d.Z)&(Row-1))*Row+((x+d.X)&(Row-1))];
    }

    void Begin(Desk d){
        var q=d.Job;
        d.Begun=true;d.Version=Version;d.Spent=0;d.Stamp+=2;d.Open.Clear();
        Array.Clear(d.Maps);
        var middle=(q.From+q.To)*.5f/Pitch;
        d.X=Mathf.RoundToInt(middle.X)-Span/2;d.Z=Mathf.RoundToInt(middle.Y)-Span/2;
        if(q.From.DistanceTo(q.To)>Math.Min(q.Limit,Span*Pitch-8)){End(d);return;}
        int need=(int)Ceiling(q.Room*100);

        bool Each(Vector2 p,float reach,Func<int,Vector2,bool> visit){
            bool any=false;
            int left=Mathf.CeilToInt((p.X-reach)/Pitch)-d.X,right=Mathf.FloorToInt((p.X+reach)/Pitch)-d.X;
            int top=Mathf.CeilToInt((p.Y-reach)/Pitch)-d.Z,bottom=Mathf.FloorToInt((p.Y+reach)/Pitch)-d.Z;
            for(int z=Math.Max(0,top);z<=Math.Min(Span-1,bottom);z++)
            for(int x=Math.Max(0,left);x<=Math.Min(Span-1,right);x++){
                int n=z*Span+x;
                var at=At(d,n);
                if(at.DistanceTo(p)<=reach && RoomAt(d,x,z)>=need && visit(n,at))any=true;
            }
            return any;
        }
        // Every spot the goal can be met from, and the ground around them.
        pool.Clear();
        budget-=60;
        bool met=Each(q.To,q.Near,(n,at)=>{
            if(!q.Meets(at))return false;
            d.Goal[n]=d.Stamp;pool.Enqueue(n);return true;
        });
        // An animal beside a face or a trunk may first have to step clear of it.
        bool left=false;
        foreach(float reach in new[]{.71f,1.5f,2.4f})
            if(met && !left)left=Each(q.From,reach,(n,at)=>{
                float step=at.DistanceTo(q.From);
                if(step>.3f && !q.Leaves(at))return false;
                d.Cost[n]=step*1.5f;d.Seen[n]=d.Stamp;d.From[n]=8;
                d.Open.Enqueue(n,d.Cost[n]+at.DistanceTo(q.To));
                return true;
            });
        if(!met || !left){q.Sealed=true;End(d);return;}
        // A closed pen or a hut is small. Finding that out from the inside is
        // quick, while the way to it would be looked for everywhere.
        int seen=pool.Count;
        bool joined=false;
        while(pool.Count>0 && seen<500 && !joined){
            int n=pool.Dequeue(),x=n%Span,z=n/Span;
            joined=d.Seen[n]==d.Stamp;
            for(int k=0;k<4;k++){
                int i=x+Side[k].X,j=z+Side[k].Z,m=j*Span+i;
                if((uint)i>=Span || (uint)j>=Span || Math.Abs(d.Goal[m])==d.Stamp || RoomAt(d,i,j)<need)continue;
                d.Goal[m]=-d.Stamp;pool.Enqueue(m);seen++;
            }
        }
        budget-=seen/4;
        if(!joined && pool.Count==0){q.Sealed=true;End(d);}
    }
    static readonly (int X,int Z,float Cost)[] Side={
        (1,0,1),(-1,0,1),(0,1,1),(0,-1,1),(1,1,1.4142f),(1,-1,1.4142f),(-1,1,1.4142f),(-1,-1,1.4142f)};

    // Search on until there is an answer or this many steps are gone.
    void Work(Desk d,int steps){
        int start=budget,stop=Math.Max(0,budget-steps);
        if(budget>0)Search(d,stop);
        d.Used+=start-budget;
    }
    void Search(Desk d,int stop){
        var q=d.Job;
        // Start, or start over if somebody built, dug or felled something.
        if(!d.Begun || d.Version!=Version){Begin(d);if(q.Done)return;}
        int need=(int)Ceiling(q.Room*100);
        while(budget>stop){
            if(!d.Open.TryDequeue(out int n,out _)){
                // Ran out of ground within a few steps. It is walled in.
                q.Sealed=d.Spent<400;
                End(d);return;
            }
            if(d.Seen[n]==d.Stamp+1)continue;
            d.Seen[n]=d.Stamp+1;
            budget--;d.Spent++;
            if(d.Goal[n]==d.Stamp){Trace(d,n);return;}
            int x=n%Span,z=n/Span;
            float so=d.Cost[n];
            for(int k=0;k<8;k++){
                var (dx,dz,far)=Side[k];
                int i=x+dx,j=z+dz;
                if((uint)i>=Span || (uint)j>=Span)continue;
                int m=j*Span+i;
                if(d.Seen[m]==d.Stamp+1)continue;
                int room=RoomAt(d,i,j);
                if(room<need)continue;
                // Keep off edges where there is space to.
                float cost=so+Pitch*far*(room<need+25?1.5f:room<Most?1.15f:1);
                if(d.Seen[m]==d.Stamp && d.Cost[m]<=cost)continue;
                float left=new Vector2((d.X+i)*Pitch-q.To.X,(d.Z+j)*Pitch-q.To.Y).Length();
                if(cost+left>q.Limit)continue;
                d.Seen[m]=d.Stamp;d.Cost[m]=cost;d.From[m]=(byte)k;
                d.Open.Enqueue(m,cost+left*1.05f);
            }
        }
    }
    void End(Desk d){d.Job.Done=true;Clear(d);}

    void Trace(Desk d,int n){
        var q=d.Job;
        var way=new List<int>();
        for(;;){
            way.Add(n);
            int k=d.From[n];
            if(k==8)break;
            n-=Side[k].Z*Span+Side[k].X;
        }
        // Keep only the bends. The list already runs from the goal.
        q.Way=new(){At(d,way[0])};
        int need=(int)Ceiling(q.Room*100);
        for(int i=0;i<way.Count-1;){
            int next=i+1;
            for(int j=i+2;j<way.Count && j<=i+48 && Straight(d,way[i],way[j],need);j+=j<i+8?1:3)next=j;
            i=next;
            q.Way.Add(At(d,way[i]));
            q.Length+=q.Way[^1].DistanceTo(q.Way[^2]);
        }
        q.Found=true;
        End(d);
    }
    bool Straight(Desk d,int a,int b,int need){
        Vector2 from=new(a%Span,a/Span),to=new(b%Span,b/Span);
        int steps=Mathf.CeilToInt(from.DistanceTo(to)*1.5f);
        for(int i=1;i<steps;i++){
            var p=from.Lerp(to,i/(float)steps);
            if(RoomAt(d,Mathf.RoundToInt(p.X),Mathf.RoundToInt(p.Y))<need)return false;
        }
        return true;
    }

    Plot PlotAt(Vector2I tile){
        if(!land.Holds(tile))return Closed;
        if(!plots.TryGetValue(tile,out var plot))plots[tile]=plot=new Plot{Version=~Version};
        if(plot.Version==Version)return plot;
        plot.Version=Version;
        Measure(tile,plot.Room);
        budget-=MapCost;
        return plot;
    }

    // Start with all the room in the world and take away what is there.
    const int Apron=2,Grid=Coast.Tile+2*Apron+1;
    readonly float[] heights=new float[Grid*Grid];
    void Measure(Vector2I tile,byte[] room){
        Array.Fill(room,(byte)Most);
        const float reach=Most/100f;
        int left=tile.X*Coast.Tile,top=tile.Y*Coast.Tile;
        // Each shape takes room from the points around it, by its own distance.
        void Take(float x0,float z0,float x1,float z1,float round,int floor=0){
            int a=Math.Max(0,Mathf.CeilToInt((x0-round-reach-left)/Pitch)),b=Math.Min(Row-1,Mathf.FloorToInt((x1+round+reach-left)/Pitch));
            int c=Math.Max(0,Mathf.CeilToInt((z0-round-reach-top)/Pitch)),e=Math.Min(Row-1,Mathf.FloorToInt((z1+round+reach-top)/Pitch));
            for(int j=c;j<=e;j++){
                float z=top+j*Pitch,dz=Max(0,Max(z0-z,z-z1));
                for(int i=a;i<=b;i++){
                    float x=left+i*Pitch,dx=Max(0,Max(x0-x,x-x1));
                    float gap=Sqrt(dx*dx+dz*dz)-round;
                    int now=Math.Max(floor,(int)(100*gap));
                    ref byte at=ref room[j*Row+i];
                    if(now<at)at=(byte)Math.Max(0,now);
                }
            }
        }
        for(int j=0;j<Grid;j++)for(int i=0;i<Grid;i++)
            heights[j*Grid+i]=land.Height(left-Apron+i,top-Apron+j);
        for(int j=0;j+1<Grid;j++)for(int i=0;i+1<Grid;i++){
            int n=j*Grid+i;
            float h=heights[n],east=heights[n+1],south=heights[n+Grid],last=heights[n+Grid+1];
            float x=left-Apron+i,z=top-Apron+j;
            if(land.CellGrade(h,east,south,last)>Steepest)Take(x,z,x+1,z+1,0);
            // Deep water only stops the middle of an animal.
            else if(Min(Min(h,east),Min(south,last))<-.4f)Take(x,z,x+1,z+1,-1.2f);
        }
        trees.EachSolid(new Vector2(left,top),Coast.Tile,2+reach,(x,z,radius)=>Take(x,z,x,z,radius));
        foreach(var part in stock.Parts){
            var at=part.Site.Xz;
            const float around=3+reach;
            if(at.X<left-around || at.Y<top-around || at.X>left+Coast.Tile+around || at.Y>top+Coast.Tile+around)continue;
            int a=Math.Max(0,Mathf.CeilToInt((at.X-around-left)/Pitch)),b=Math.Min(Row-1,Mathf.FloorToInt((at.X+around-left)/Pitch));
            int c=Math.Max(0,Mathf.CeilToInt((at.Y-around-top)/Pitch)),e=Math.Min(Row-1,Mathf.FloorToInt((at.Y+around-top)/Pitch));
            // A gate has a width rather than an outline, so ask it about the
            // two sizes of animal instead of measuring.
            for(int j=c;j<=e;j++)for(int i=a;i<=b;i++){
                var p=new Vector2(left+i*Pitch,top+j*Pitch);
                ref byte now=ref room[j*Row+i];
                if(now>Narrow && !Camp.Fits(part,p,.95f))now=Narrow;
                if(now>0 && !Camp.Fits(part,p,.6f))now=0;
            }
        }
    }
    // Enough for a Utahraptor and too little for a Parasaur.
    const int Narrow=90;
}
