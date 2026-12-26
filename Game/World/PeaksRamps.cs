using Godot;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using static System.MathF;

// PROTOTYPE, look E2. Which of the possible ways between levels exist.
//
// The lattice of PeaksClimb.cs could carry a way along most of its edges, and used
// to. Here one land at a time is looked at as a whole. Its level areas are found
// first, then every area gets one ramp, on the shortest way up from the lowland, and
// a large one gets a second as far round it as there is room for. Everything else is
// cliff. The result is worked out for the whole land at once, from the seed alone, so
// it cannot matter which tile asks first or from where a player comes.
public partial class Coast
{
    // An area this large, in square metres, gets a second ramp.
    const float LargeArea=50000;
    // The least walk between two ramps up to the same area, in metres.
    const float RampSpacing=300;
    // A third ramp, only if some of the area would still be this far from one.
    const float LongestWalk=3500;
    // Smaller shelves than this are part of the cliff.
    const float SmallestArea=60;
    // A ledge narrower than this between its cliffs is no way along the mountain.
    const float NarrowLedge=9;
    // Ramps steeper than this on average are taken only where there is no other.
    const float SteepRamp=.42f;
    // How much of a level spot there is at the ends of a ramp.
    const float RampPad=4;
    // How much farther than the old ways a ramp reaches to either side, in metres.
    const float BroadRamp=1;
    // Where faces are cut no deeper than this, one can walk round their ends.
    const float OpenGate=.15f;

    // How often to look for better places for ramps that cannot be walked.
    const int Tries=10;
    // How far a way strays from a straight line, in lattice units.
    const float Wander=.022f;
    // Trees and rocks stay this far from the middle of a ledge, so that none is closed.
    const float OpenStrip=1.5f;
    [ThreadStatic] private static bool _keptClear;

    // PEAKS_STRAIGHT=1 brings back ramps that stand out from the cliff.
    internal static readonly bool AlongCliff=OS.GetEnvironment("PEAKS_STRAIGHT")=="";

    // PEAKS_ALL_WAYS=1 brings back every way, for comparison.
    internal static readonly bool Sparse=Grassy && OS.GetEnvironment("PEAKS_ALL_WAYS")=="";

    // A stretch of a way in lattice units, from T0 to T1 of the line that starts at X, Z,
    // where it is H0 and H1 high.
    // A ramp climbs one face. A level one runs along a ledge from ramp to ramp, and a
    // clear one shows nowhere but keeps knolls from closing the rest of the ledge. An open
    // one only keeps knolls, trees and rocks away and never holds the ground level.
    private readonly record struct Track(float X,float Z,float DX,float DZ,float H0,float H1,float T0,float T1,int Face);
    private const int LevelTrack=int.MinValue,ClearTrack=int.MinValue+1,OpenTrack=int.MinValue+2;
    private static readonly Track[] NoTracks=Array.Empty<Track>();
    private readonly ConcurrentDictionary<Vector2I,Lazy<Network>> _networks=new();

    // The land a point belongs to. Channels keep them apart, see Inland.
    private Vector2I LandOf(int x,int z)
    {
        if(Hinterland(x,z,-1e6f)>0)return default;
        x+=_origin.X;z+=_origin.Y;
        int row=(int)Floor((z+Region/2)/(float)Region);
        float nearest=float.PositiveInfinity;var best=default(Vector2I);
        for(int r=row-1;r<=row+1;r++)
        {
            int col=(int)Floor((x-RowShift(r)+Region/2)/(float)Region);
            for(int c=col-1;c<=col+1;c++)
            {
                var core=Core(c,r);float dx=x-core.X,dz=z-core.Y,d=dx*dx+dz*dz;
                if(d<nearest){nearest=d;best=new(c,r);}
            }
        }
        return best;
    }
    [ThreadStatic] private static Network _trying;
    private Network NetworkOf(Vector2I land)=>_trying ?? _networks.GetOrAdd(land,k=>new(()=>new Network(this,k))).Value;
    private Track[] TracksAt(ClimbMemo memo,int i,int j)
    {
        if(AlongCliff && _surveying)return NoTracks;
        // A cell on the shore belongs to whichever land its corners do.
        for(int n=0;n<4;n++)
        {
            var c=ClimbCoast(memo,i+(n&1),j+(n>>1));
            if(c.Inland>Network.Shore)return NetworkOf(LandOf((int)c.X,(int)c.Z)).At(i,j);
        }
        return NoTracks;
    }
    private static float Unsmooth(float t)=>.5f-Steady.Sin(Steady.Asin(1-2*t)/3);

    private sealed partial class Network
    {
        public const float Shore=20;
        public readonly record struct Edge(int I,int J,bool Down,int A,int B,int Mid,bool Kept,bool Wall,float Length);
        public readonly record struct Ramp(int Edge,int Face,int Low,int High,float Cost,bool Second);
        readonly Coast _land;
        readonly Dictionary<(int,int),List<Track>> _cells=new();
        // Places on the levels: every corner, and the middle of every ledge an edge crosses.
        readonly List<Vector2> _at=new(),_lattice=new();
        readonly List<int> _level=new(),_parent=new();
        readonly List<List<(int To,float Far,int I,int J)>> _next=new();
        readonly List<Edge> _edges=new();
        readonly List<Ramp> _possible=new(),_old=new();
        readonly List<Ramp> _ramps=new();
        readonly List<(int I,int J)> _oldPasses=new();
        // Areas with no ramp up to them, only one out of them.
        readonly HashSet<int> _hollows=new();
        readonly List<int> _left_out=new();
        float[] _size;
        int _root;readonly List<float> After=new();
        public double Milliseconds,Wishes,Heights;public int Corners,Thirds,Unreached,Again;

        public Track[] At(int i,int j)=>_cells.TryGetValue((i,j),out var list)?_flat.GetOrAdd((i,j),_=>list.ToArray()):NoTracks;
        readonly ConcurrentDictionary<(int,int),Track[]> _flat=new();

        int Area(int e){while(_parent[e]!=e)e=_parent[e]=_parent[_parent[e]];return e;}
        int Place(Vector2 at,Vector2 lattice,int level)
        {
            _at.Add(at);_lattice.Add(lattice);_level.Add(level);_parent.Add(_parent.Count);_next.Add(new());
            return _at.Count-1;
        }
        void Join(int a,int b,int i,int j)
        {
            if(a==b)return;
            float far=_at[a].DistanceTo(_at[b]);
            _next[a].Add((b,far,i,j));_next[b].Add((a,far,i,j));
            a=Area(a);b=Area(b);
            if(a!=b)_parent[Math.Max(a,b)]=Math.Min(a,b);
        }
        int LevelOn(in Edge e,int k)
        {
            int a=_level[e.A],b=_level[e.B];
            return k==a?e.A:k==b?e.B:e.Mid+k-Math.Min(a,b)-1;
        }

        public Network(Coast land,Vector2I key)
        {
            var clock=System.Diagnostics.Stopwatch.StartNew();
            _land=land;
            var memo=land.Climbing();var levels=land._levels;
            var core=land.Core(key.X,key.Y)-land._origin;
            const float wider=Spacing/Pace;
            int ci=(int)((core.X*land._bz-core.Y*land._bx)*land._inverse*wider),cj=(int)((core.Y*land._ax-core.X*land._az)*land._inverse*wider);
            int half=(int)((key==default?2950:2050)/(Pace*SkewSin))+2,side=2*half+1;
            var id=new int[side*side];var height=new float[side*side];
            // Each corner is worked out by itself, so the threads cannot get in each other's way.
            Parallel.For(0,side,q=>{
                var mine=land.Climbing();
                for(int p=0;p<side;p++)
                {
                    int i=ci-half+p,j=cj-half+q,n=q*side+p;
                    var c=land.ClimbCoast(mine,i,j);id[n]=-1;height[n]=1e9f;
                    if(c.Inland<-260)continue; // Out at sea nothing holds the land down.
                    height[n]=levels.Tread(land.ClimbWish(mine,i,j));
                    id[n]=c.Inland<=Shore || land.LandOf((int)c.X,(int)c.Z)!=key?-1:0;
                }
            });
            Wishes=clock.Elapsed.TotalMilliseconds;
            // As ClimbCorner does it, for all corners in one go.
            var open=new PriorityQueue<int,(float,int)>();
            for(int n=0;n<height.Length;n++)if(height[n]<1e8f)open.Enqueue(n,(height[n],n));
            while(open.TryDequeue(out int n,out var low))
            {
                float h=low.Item1;if(h>height[n])continue;
                int p=n%side,q=n/side,i=ci-half+p,j=cj-half+q;
                for(int d=0;d<4;d++)
                {
                    int da=d==0?1:d==1?-1:0,db=d==2?1:d==3?-1:0,to=n+da+db*side;
                    if(p+da<0 || p+da>=side || q+db<0 || q+db>=side || height[to]<=h || height[to]>1e8f)continue;
                    bool kept=land.Kept(memo,i-(d==1?1:0),j-(d==3?1:0),d>1,out bool wall);
                    float next=levels.Tread(levels.Ledge(h+(wall?WallClimb:h<30?22:kept?land.KeptRise(memo,h,i,j,i+da,j+db):OpenClimb)));
                    if(next>=height[to])continue;
                    height[to]=next;open.Enqueue(to,(next,to));
                }
            }
            if(OS.GetEnvironment("PEAKS_CHECK")!="")
            {
                int same=0,other=0;
                Parallel.For(0,side*side,n=>{
                    if(id[n]<0)return;
                    var mine=land.Climbing();
                    if(land.ClimbCorner(mine,ci-half+n%side,cj-half+n/side).Height==height[n])System.Threading.Interlocked.Increment(ref same);else System.Threading.Interlocked.Increment(ref other);
                });
                GD.Print($"RAMPS corner heights as before {same}, different {other}");
            }
            Heights=clock.Elapsed.TotalMilliseconds;
            for(int q=0;q<side;q++)for(int p=0;p<side;p++)
            {
                int n=q*side+p;if(id[n]<0)continue;
                var c=land.ClimbCoast(memo,ci-half+p,cj-half+q);
                id[n]=Place(new(c.X,c.Z),new(ci-half+p,cj-half+q),levels.Ledge(height[n]));
            }
            Corners=_at.Count;
            _id=id;_height=height;_side=side;_left=ci-half;_top=cj-half;
            // Edges, the ledges they cross, and where one can walk round the end of a face.
            var edge=new int[side*side*2];Array.Fill(edge,-1);
            for(int q=0;q<side;q++)for(int p=0;p<side;p++)for(int d=0;d<2;d++)
            {
                int n=q*side+p;if(id[n]<0 || (d==0?p:q)+1>=side)continue;
                int m=d==0?n+1:n+side;if(id[m]<0)continue;
                int a=id[n],b=id[m],i=ci-half+p,j=cj-half+q;
                bool kept=land.Kept(memo,i,j,d==1,out bool wall);
                int lo=Math.Min(_level[a],_level[b]),hi=Math.Max(_level[a],_level[b]),mid=_at.Count;
                float ha=levels.Tread(_level[a]),hb=levels.Tread(_level[b]),length=_at[a].DistanceTo(_at[b]);
                for(int k=lo+1;k<hi;k++)
                {
                    float s=Unsmooth((levels.Tread(k)-ha)/(hb-ha));
                    Place(_at[a].Lerp(_at[b],s),_lattice[a].Lerp(_lattice[b],s),k);
                }
                var e=new Edge(i,j,d==1,a,b,mid,kept,wall,length);
                edge[2*n+d]=_edges.Count;_edges.Add(e);
                if(lo==hi){Join(a,b,int.MinValue,0);continue;}
                float low=Min(ha,hb),climb=Abs(ha-hb);
                float most=low<30?22:Math.Max(land.KeptRise(memo,low,i,j,d==0?i+1:i,d==0?j:j+1),0);
                for(int k=lo+1;k<=hi;k++)
                {
                    float s=Unsmooth((levels.Break(k)-ha)/(hb-ha));
                    int under=LevelOn(e,k-1),over=LevelOn(e,k);
                    if(land.GateAt(memo,_at[a].Lerp(_at[b],s),levels.Break(k),i,j,d==1,s)<OpenGate && 1.5f*climb/length<.68f){Join(under,over,int.MaxValue,0);continue;}
                    // As steep as the ground will be, swell and all.
                    var foot=_at[a].Lerp(_at[b],(levels.Tread(k-1)-ha)/(hb-ha));var head=_at[a].Lerp(_at[b],(levels.Tread(k)-ha)/(hb-ha));
                    float steep=Abs(levels.Tread(k)+land.Swelling(head)-levels.Tread(k-1)-land.Swelling(foot))/foot.DistanceTo(head);
                    var ramp=new Ramp(_edges.Count-1,k,under,over,(kept?0:45)+(wall?800:0)+200*steep+4000*Max(0,steep-SteepRamp),false);
                    if(kept)_old.Add(ramp);
                    if(climb<=most+.1f)_possible.Add(ramp);
                }
            }
            // Ledges carry on through the cells between the edges.
            _shares=new();
            Span<int> ring=stackalloc int[4];
            for(int q=0;q+1<side;q++)for(int p=0;p+1<side;p++)
            {
                int n=q*side+p;
                if(id[n]<0 || id[n+1]<0 || id[n+side]<0 || id[n+side+1]<0)continue;
                ring[0]=edge[2*n];ring[1]=edge[2*(n+1)+1];ring[2]=edge[2*(n+side)];ring[3]=edge[2*n+1];
                Cell(ci-half+p,cj-half+q,id[n],id[n+1],id[n+side],id[n+side+1],ring);
            }
            _size=new float[_at.Count];
            foreach(var (place,share) in _shares)_size[Area(place)]+=share;
            if(OS.GetEnvironment("PEAKS_PROBE")!="")
                for(int n=0;n<_at.Count;n++)foreach(var (to,_,i,_) in _next[n])
                    if(to>n)Stretches.Add((_at[n],_at[to],$"join {_level[n]} "+(i==int.MaxValue?"open":i==int.MinValue?"edge":"cell")));
            // Lay them, walk each one, and look again for a better place for those that
            // turn out too narrow or too steep.
            var at=_at.ToArray();var lattice=_lattice.ToArray();
            for(int turn=0;;turn++)
            {
                Choose();if(AlongCliff && Sparse)Shelve();Lay();
                if(OS.GetEnvironment("PEAKS_RAMPS")!="")GD.Print($"RAMPS turn {turn}: {clock.Elapsed.TotalMilliseconds:0} ms, cliffs {Traced:0} ms, {_ramps.Count} ramps, {_shelves.Count} along, refused {_refused.Count}");
                if(!Sparse || turn==Tries || !Reject())break;
                Again++;
                for(int n=0;n<at.Length;n++){_at[n]=at[n];_lattice[n]=lattice[n];}
                _ramps.Clear();Unshelve();_cells.Clear();_flat.Clear();_hollows.Clear();_left_out.Clear();After.Clear();Stretches.Clear();
                Thirds=Unreached=0;
            }
            _choices.Clear();
            Milliseconds=clock.Elapsed.TotalMilliseconds;
        }
        int[] _id;float[] _height;int _side,_left,_top;
        public bool Knows(int i,int j,out float height)
        {
            i-=_left;j-=_top;height=0;
            if(i<0 || j<0 || i>=_side || j>=_side || _id[j*_side+i]<0)return false;
            height=_height[j*_side+i];return true;
        }
        List<(int Place,float Share)> _shares;

        void Cell(int i,int j,int A,int B,int C,int D,Span<int> ring)
        {
            var levels=_land._levels;
            float a=levels.Tread(_level[A]),b=levels.Tread(_level[B]),e=levels.Tread(_level[C]),d=levels.Tread(_level[D]);
            float twist=a+d-b-e,u=0,v=0;
            bool saddle=Abs(twist)>=.5f && (u=(a-e)/twist)>0 && u<1 && (v=(a-b)/twist)>0 && v<1;
            int meet=saddle?levels.Band(a+(b-a)*u):0;
            var here=new List<int>();
            for(int n=0;n<4;n++)
            {
                var g=_edges[ring[n]];
                if(!here.Contains(g.A))here.Add(g.A);
                if(!here.Contains(g.B))here.Add(g.B);
                for(int m=0;m<Math.Abs(_level[g.A]-_level[g.B])-1;m++)here.Add(g.Mid+m);
            }
            if(saddle && Abs(a+(b-a)*u-levels.Break(levels.Face(a+(b-a)*u)))<=.42f*(levels.Tread(levels.Face(a+(b-a)*u))-levels.Tread(levels.Face(a+(b-a)*u)-1)))_oldPasses.Add((i,j));
            void Together(List<int> group)
            {
                for(int x=0;x<group.Count;x++)for(int y=x+1;y<group.Count;y++)
                    if(_level[group[x]]==_level[group[y]] && Along(a,b,e,d,i,j,group[x],group[y],null)>NarrowLedge)Join(group[x],group[y],i,j);
            }
            if(!saddle)Together(here);
            else
            {
                Together(here.Where(n=>_level[n]==meet).ToList());
                // Above the saddle each high corner keeps its ledges to itself, below it each low one.
                bool diagonal=a>b;
                foreach(int corner in new[]{A,B,C,D})
                {
                    bool high=(corner==A || corner==D)==diagonal;
                    var own=new List<int>{corner};
                    foreach(int r in ring)
                    {
                        var g=_edges[r];if(g.A!=corner && g.B!=corner)continue;
                        for(int m=0;m<Math.Abs(_level[g.A]-_level[g.B])-1;m++)own.Add(g.Mid+m);
                    }
                    Together(own.Where(n=>high?_level[n]>meet:_level[n]<meet).ToList());
                }
            }
            // How much of the cell each ledge has.
            const int fine=6;const float share=Pace*Pace/(fine*fine);
            for(int z=0;z<fine;z++)for(int x=0;x<fine;x++)
            {
                float fx=(x+.5f)/fine,fz=(z+.5f)/fine,U=fx*fx*(3-2*fx),V=fz*fz*(3-2*fz);
                int band=levels.Band(Mix(Mix(a,b,U),Mix(e,d,U),V)),best=-1;float near=1e9f;
                foreach(int n in here)
                {
                    if(_level[n]!=band)continue;
                    float dx=_lattice[n].X-i-fx,dz=_lattice[n].Y-j-fz,far=dx*dx+dz*dz;
                    if(far<near){near=far;best=n;}
                }
                if(best>=0)_shares.Add((best,share*SkewSin));
            }
        }

        // The narrowest spot of a ledge between two places in one cell, following it round.
        float Along(float a,float b,float e,float d,int i,int j,int from,int to,List<Vector2> way)
        {
            var levels=_land._levels;int k=_level[from];
            float under=levels.Break(k),over=levels.Break(k+1),aim=levels.Tread(k),rise=.5f*(levels.Tread(k+1)-levels.Tread(k-1)),least=1e9f;
            var cell=new Vector2(i,j);
            const int steps=6;
            for(int n=0;n<=steps;n++)
            {
                var p=_lattice[from].Lerp(_lattice[to],n/(float)steps)-cell;
                float grade=0;
                for(int turn=0;;turn++)
                {
                    float u=p.X*p.X*(3-2*p.X),v=p.Y*p.Y*(3-2*p.Y),level=Mix(Mix(a,b,u),Mix(e,d,u),v);
                    float dx=Mix(b-a,d-e,v)*6*p.X*(1-p.X),dz=Mix(e-a,d-b,u)*6*p.Y*(1-p.Y),steep=dx*dx+dz*dz;
                    grade=Sqrt(Max(0,steep-2*SkewCos*dx*dz))/(Pace*SkewSin);
                    if(turn==5 || n==0 || n==steps)
                    {
                        if(level<under-.1f || level>over+.1f)return 0;
                        break;
                    }
                    if(steep<4 || (level>under+.4f*(over-under) && level<over-.4f*(over-under)))continue;
                    float pull=Math.Clamp((aim-level)/steep,-.02f,.02f);
                    p=new(Math.Clamp(p.X+dx*pull,0,1),Math.Clamp(p.Y+dz*pull,0,1));
                }
                way?.Add(p+cell);
                if(grade>.05f)least=Min(least,(over-under)/grade-rise/(3+2.5f*Ease(.35f,.8f,grade)));
            }
            return least;
        }

        // Walks from some places over one area, or over everything if it is negative.
        float[] Walk(IEnumerable<int> from,int[] back=null)
        {
            var far=new float[_at.Count];Array.Fill(far,1e9f);
            var line=new PriorityQueue<int,(float,int)>();
            foreach(int n in from){far[n]=0;if(back!=null)back[n]=-1;line.Enqueue(n,(0,n));}
            while(line.TryDequeue(out int n,out var at))
            {
                if(at.Item1>far[n])continue;
                foreach(var (to,step,_,_) in _next[n])
                {
                    float next=far[n]+step;if(next>=far[to])continue;
                    far[to]=next;if(back!=null)back[to]=n;line.Enqueue(to,(next,to));
                }
            }
            return far;
        }

        readonly HashSet<int> _refused=new();
        readonly HashSet<(int,int,int,int)> _sound=new();
        bool Reject()
        {
            var bad=new bool[_ramps.Count];
            // A shelf that was fine before still is. Others keep their distance from it.
            (int,int,int,int) Key(Ramp r)=>_shelves.TryGetValue((r.Edge,r.Face),out var s)?(r.Edge,r.Face,s.First,s.Last):(r.Edge,r.Face,-1,-1);
            var keys=_ramps.Select(Key).ToArray();
            Parallel.For(0,bad.Length,n=>{
                if(_sound.Contains(keys[n]))return;
                var memo=_climbMemo;bool surveying=_surveying;
                _climbMemo=null;_surveying=!AlongCliff;_trying=this;
                try{bad[n]=AlongCliff && !_shelves.ContainsKey((_ramps[n].Edge,_ramps[n].Face)) || !Walkable(_ramps[n]);}
                finally{_climbMemo=memo;_surveying=surveying;_trying=null;}
            });
            bool any=false;
            for(int n=0;n<bad.Length;n++)
            {
                if(!bad[n]){_sound.Add(keys[n]);continue;}
                int r=_possible.FindIndex(p=>p.Edge==_ramps[n].Edge && p.Face==_ramps[n].Face);
                if(_shelves.TryGetValue((_ramps[n].Edge,_ramps[n].Face),out var shelf))
                {
                    // Another stretch of the same cliff first.
                    var key=(_ramps[n].Edge,_ramps[n].Face);
                    if(!_unfit.TryGetValue(key,out var unfit))_unfit[key]=unfit=new();
                    for(int d=-1;d<=1;d++)unfit.Add((shelf.First+d,Math.Sign(shelf.Last-shelf.First),shelf.Grade,shelf.Cut));
                    any=true;
                    if(unfit.Count<18)continue;
                }
                if(!_refused.Add(r))continue; // Nothing better was to be had.
                _possible[r]=_possible[r] with {Cost=_possible[r].Cost+1500};any=true;
            }
            return any;
        }
        // Whether a wide body gets along it in one of five lanes.
        bool Walkable(Ramp r)
        {
            var known=new Dictionary<(int,int),float>();
            float Y(int x,int z)=>known.TryGetValue((x,z),out float y)?y:known[(x,z)]=_land.NaturalVertex(x,z,out _);
            bool Room(Vector2 p)
            {
                // A shelf has a drop on one side, so a little more than a wide body needs.
                float body=_shelves.ContainsKey((r.Edge,r.Face))?1.6f:1.16f;
                for(int z=(int)Floor(p.Y-body);z<=p.Y+body;z++)for(int x=(int)Floor(p.X-body);x<=p.X+body;x++)
                {
                    float dx=Math.Clamp(p.X,x,x+1)-p.X,dz=Math.Clamp(p.Y,z,z+1)-p.Y;
                    if(dx*dx+dz*dz<body*body && Grade(Y(x,z),Y(x+1,z),Y(x,z+1),Y(x+1,z+1))>Climbable)return false;
                }
                return true;
            }
            var from=_lattice[r.Low];var to=_lattice[r.High];
            int steps=(int)(_at[r.Low].DistanceTo(_at[r.High])/1.2f);
            var line=new Vector2[steps+1];
            for(int n=0;n<=steps;n++)line[n]=_land.OnGround(from.Lerp(to,n/(float)steps));
            if(_shelves.TryGetValue((r.Edge,r.Face),out var shelf))
            {
                var fine=new List<Vector2>();
                for(int n=1;n<shelf.Line.Length;n++)for(int q=0;q<6;q++)fine.Add(shelf.Line[n-1].Lerp(shelf.Line[n],q/6f));
                line=fine.ToArray();
                steps=line.Length-1;
            }
            foreach(int lane in new[]{0,1,-1,2,-2})
            {
                bool clear=true;
                for(int n=1;n<=steps && clear;n++)clear=Room(line[n]+(line[n]-line[n-1]).Orthogonal().Normalized()*lane);
                if(clear)return true;
            }
            return false;
        }

        void Choose()
        {
            if(_at.Count==0)return;
            _root=0;
            for(int n=0;n<_at.Count;n++)if(Area(n)==n && _size[n]>_size[_root])_root=n;
            _root=Area(_root);
            // Outward from the lowland by the length of the walk. The first ramp to reach
            // an area is the only one it gets.
            var touching=new Dictionary<int,List<int>>();
            for(int r=0;r<_possible.Count;r++)
                foreach(int end in new[]{_possible[r].Low,_possible[r].High})
                {if(!touching.TryGetValue(end,out var list))touching[end]=list=new();list.Add(r);}
            var far=new float[_at.Count];Array.Fill(far,1e9f);
            var entry=new Dictionary<int,int>{[_root]=-1};
            var line=new PriorityQueue<(int Place,int Ramp),(float,int,int)>();
            for(int n=0;n<_at.Count;n++)if(Area(n)==_root){far[n]=0;line.Enqueue((n,-1),(0,n,-1));}
            while(line.TryDequeue(out var step,out var at))
            {
                var (n,by)=step;int area=Area(n);
                if(by>=0)
                {
                    if(entry.ContainsKey(area))continue;
                    entry[area]=by;far[n]=at.Item1;
                }
                else if(at.Item1>far[n])continue;
                foreach(var (to,length,_,_) in _next[n])
                    if(far[n]+length<far[to]){far[to]=far[n]+length;line.Enqueue((to,-1),(far[to],to,-1));}
                if(!touching.TryGetValue(n,out var ramps))continue;
                foreach(int r in ramps)
                {
                    var ramp=_possible[r];bool down=ramp.High==n;int to=down?ramp.Low:ramp.High;
                    if(entry.ContainsKey(Area(to)))continue;
                    line.Enqueue((to,r),(far[n]+_at[ramp.Low].DistanceTo(_at[ramp.High])+ramp.Cost+(down?500:0),to,r));
                }
            }
            // Shelves too small to stand on for any reason, unless something hangs on them.
            var count=new Dictionary<int,int>();
            void Count(int r,int by){foreach(int end in new[]{Area(_possible[r].Low),Area(_possible[r].High)})count[end]=count.GetValueOrDefault(end)+by;}
            foreach(int r in entry.Values)if(r>=0)Count(r,1);
            for(bool again=true;again;)
            {
                again=false;
                foreach(var (area,r) in entry.ToArray())
                    if(r>=0 && _size[area]<SmallestArea && count[area]==1){entry.Remove(area);Count(r,-1);again=true;}
            }
            foreach(int r in entry.Values.Where(r=>r>=0).Order())_ramps.Add(_possible[r]);
            for(int n=0;n<_at.Count;n++)if(Area(n)==n && _size[n]>=SmallestArea && !entry.ContainsKey(n)){Unreached++;_left_out.Add(n);}
            // A second for the large ones, judged only by the ramps so far.
            var into=_possible.Where(r=>r.Cost<800 && entry.ContainsKey(Area(r.Low)) && Area(r.Low)!=Area(r.High)).ToLookup(r=>Area(r.High));
            var more=new List<Ramp>();
            foreach(int area in entry.Keys.OrderBy(a=>_level[a]).ThenBy(a=>a))
            {
                if(area==_root || _size[area]<LargeArea)continue;
                // Not those that only lead up out of some hollow.
                var first=_possible[entry[area]];var ends=new List<int>{Area(first.High)==area?first.High:first.Low};
                for(int turn=ends.Count;turn<3;turn++)
                {
                    var walk=Walk(ends);
                    if(turn==2){After.Add(Farthest(area,walk));if(After[^1]<=LongestWalk)break;}
                    // The one that leaves the shortest walk from anywhere on the area.
                    float least=1e9f;Ramp? best=null;
                    var places=Enumerable.Range(0,_at.Count).Where(n=>Area(n)==area).ToArray();
                    // Lower ramps nearby make one climb of it.
                    var below=Walk(_ramps.Concat(more).Select(r=>r.High));
                    foreach(var r in into[area])
                    {
                        if(walk[r.High]<RampSpacing || walk[r.High]>1e8f)continue;
                        var from=Walk(new[]{r.High});float worst=0;
                        foreach(int n in places)worst=Max(worst,Min(walk[n],from[n]));
                        worst+=.5f*r.Cost+.5f*(Area(r.Low)==_root?0:Min(below[r.Low],2000));
                        if(worst<least){least=worst;best=r;}
                    }
                    if(best is not {} chosen)break;
                    if(turn==2)Thirds++;
                    more.Add(chosen with {Second=true});ends.Add(chosen.High);
                }
            }
            _ramps.AddRange(more);
            foreach(var (area,r) in entry)if(r>=0 && Area(_possible[r].Low)==area)_hollows.Add(area);
        }
        float Farthest(int area,float[] walk)
        {
            float most=0;for(int n=0;n<_at.Count;n++)if(Area(n)==area && walk[n]<1e8f)most=Max(most,walk[n]);
            return most;
        }

        // The ground follows these.
        void Lay()
        {
            var levels=_land._levels;
            void Put(int i,int j,in Track t){if(!_cells.TryGetValue((i,j),out var list))_cells[(i,j)]=list=new();if(!list.Contains(t))list.Add(t);}
            foreach(var r in _ramps)
            {
                var e=_edges[r.Edge];float a=levels.Tread(_level[e.A]),b=levels.Tread(_level[e.B]);
                if(_shelves.TryGetValue((r.Edge,r.Face),out var shelf))
                {
                    for(int n=1;n<shelf.Line.Length;n++)Stretches.Add((shelf.Line[n-1],shelf.Line[n],$"ramp face {r.Face} along the cliff"));
                    foreach(var (line,_) in Leads(r))for(int n=1;n<line.Length;n++)Strip(_land.InLattice(line[n-1]),_land.InLattice(line[n]),0,OpenTrack);
                    continue;
                }
                // Each face by itself, so that a ledge half way along is a landing one can step off.
                float under=levels.Tread(r.Face-1),over=levels.Tread(r.Face),s=(under-a)/(b-a),t=(over-a)/(b-a);
                // The ledges meet it where it is level.
                foreach(var (place,share) in new[]{(r.Low,s),(r.High,t)})
                    if(place>=Corners){_at[place]=_at[e.A].Lerp(_at[e.B],share);_lattice[place]=_lattice[e.A].Lerp(_lattice[e.B],share);}
                Stretches.Add((_at[r.Low],_at[r.High],$"ramp face {r.Face} of {_level[e.A]}-{_level[e.B]} over {e.Length:0} m, {Abs(a-b)/e.Length:0.00}"));
                var track=new Track(e.I,e.J,e.Down?0:1,e.Down?1:0,s<t?under:over,s<t?over:under,Min(s,t),Max(s,t),r.Face);
                foreach(var (x,z,down) in Around)if(down==e.Down)Put(e.I-x,e.J-z,track);
            }
            // Keep the ledges open from ramp to ramp.
            foreach(var ends in _ramps.SelectMany(r=>new[]{(Area(r.Low),r.Low),(Area(r.High),r.High)}).Where(e=>e.Item1!=_root).GroupBy(e=>e.Item1).OrderBy(g=>g.Key))
            {
                var stops=ends.Select(e=>e.Item2).Distinct().Order().ToArray();
                if(stops.Length<2)continue;
                var back=new int[_at.Count];Walk(new[]{stops[0]},back);
                var done=new HashSet<int>{stops[0]};
                foreach(int stop in stops)
                    for(int n=stop;n>=0 && done.Add(n);n=back[n])
                    {
                        int to=back[n];if(to<0)break;
                        Follow(n,to,LevelTrack);
                    }
            }
            var roots=new Dictionary<int,int>();
            foreach(var r in _ramps){roots.TryAdd(Area(r.High),r.High);roots.TryAdd(Area(r.Low),r.Low);}
            var toward=new int[_at.Count];var far=Walk(roots.OrderBy(r=>r.Key).Select(r=>r.Value),toward);
            if(AlongCliff)Foresee(toward,far);
            for(int n=0;n<_at.Count;n++)
                for(int at=n;far[at]<1e8f && toward[at]>=0 && _followed.Add(at);at=toward[at])Follow(at,toward[at],n<Corners?ClearTrack:OpenTrack);
            _followed.Clear();
            _flat.Clear(); // Asked for on the way, before all of it was there.

            void Follow(int n,int to,int kind)
            {
                float y=levels.Tread(_level[n]);
                var link=_next[n].First(l=>l.To==to);
                Stretches.Add((_at[n],_at[to],$"ledge {_level[n]} "+(link.I==int.MaxValue?"open":link.I==int.MinValue?"edge":"cell")+(kind==ClearTrack?" clear":kind==OpenTrack?" open":"")));
                if(link.I==int.MaxValue)return;
                var line=Course(n,to,link.I,link.J);
                if(kind!=LevelTrack && AlongCliff)
                {
                    foreach(var (u,v) in Pairs(_middles.GetOrAdd((n,to),_=>Middle(line))))Strip(u,v,y,OpenTrack);
                    if(kind==OpenTrack)return;
                }
                for(int s=1;s<line.Count;s++)Strip(line[s-1],line[s],y,kind);
            }
            void Strip(Vector2 a,Vector2 b,float y,int kind)
            {
                var track=new Track(a.X,a.Y,b.X-a.X,b.Y-a.Y,y,y,0,1,kind);
                // It matters no farther than this from it.
                const float reach=.22f;
                for(int z=(int)Floor(Min(a.Y,b.Y)-reach);z<=(int)Floor(Max(a.Y,b.Y)+reach);z++)
                for(int x=(int)Floor(Min(a.X,b.X)-reach);x<=(int)Floor(Max(a.X,b.X)+reach);x++)Put(x,z,track);
            }
        }
        readonly HashSet<int> _followed=new();
        static IEnumerable<(Vector2,Vector2)> Pairs(Vector2[] line){for(int n=1;n<line.Length;n++)yield return (line[n-1],line[n]);}

        // ---- What to tell about it. ----
        static string Spread(IEnumerable<float> all)
        {
            var v=all.Order().ToArray();if(v.Length==0)return "none";
            return $"n {v.Length}, least {v[0]:0}, median {v[v.Length/2]:0}, 90% {v[(int)(.9f*(v.Length-1))]:0}, most {v[^1]:0}";
        }
        // Areas that hang together without the ramps, given which patch of open ground a spot is in.
        public string Leaks(Func<Vector2,int> patch)
        {
            var text=new StringBuilder();int count=0;
            foreach(var g in Enumerable.Range(0,Corners).Select(n=>(n,Patch:patch(_at[n]))).Where(c=>c.Patch>0).GroupBy(c=>c.Patch))
            {
                var areas=g.GroupBy(c=>Area(c.n)).ToArray();if(areas.Length<2)continue;
                count++;text.AppendLine(string.Join("; ",areas.OrderBy(a=>_level[a.Key]).Select(a=>$"level {_level[a.Key]} at ({_at[a.First().n].X:0},{_at[a.First().n].Y:0}), {_size[a.Key]:0} m2")));
            }
            return $"{count} places where areas join without a ramp\n"+text.ToString().TrimEnd();
        }
        // Areas that ought to be reached and are not.
        public string Missed(Func<Vector2,bool> reached)
        {
            var text=new StringBuilder();
            foreach(var g in Enumerable.Range(0,_at.Count).Where(n=>!_left_out.Contains(Area(n)) && _size[Area(n)]>=SmallestArea).GroupBy(Area).OrderByDescending(g=>_size[g.Key]))
            {
                var missed=g.Where(n=>!reached(_at[n])).ToArray();
                if(missed.Length==0)continue;
                text.AppendLine($"area {g.Key} level {_level[g.Key]}, {_size[g.Key]:0} m2: {missed.Length} of {g.Count()} places missed, such as ({_at[missed[0]].X:0},{_at[missed[0]].Y:0}), ramps "+
                    string.Join(" ",_ramps.Where(r=>Area(r.Low)==g.Key || Area(r.High)==g.Key).Select(r=>$"({_at[r.Low].X:0},{_at[r.Low].Y:0})-({_at[r.High].X:0},{_at[r.High].Y:0}):{r.Face}")));
            }
            return text.ToString().TrimEnd();
        }
        // What the plan knows of a spot.
        public string About(Vector2 at)
        {
            float here=_land.GroundAndWay((int)at.X,(int)at.Y,out _)-_land.Swelling(at);
            return $"({at.X:0},{at.Y:0}) {here:0} m: "+string.Join(" | ",Enumerable.Range(0,_at.Count).Where(n=>_at[n].DistanceTo(at)<75).OrderBy(n=>_at[n].DistanceTo(at)).Take(5).Select(n=>
                $"{(n<Corners?"corner":"ledge")} {n} level {_level[n]} ({_land._levels.Tread(_level[n]):0} m) {_at[n].DistanceTo(at):0} m off, area {Area(n)} of {_size[Area(n)]:0} m2 in {Enumerable.Range(0,_at.Count).Count(m=>Area(m)==Area(n))}{(_left_out.Contains(Area(n))?" LEFT OUT":"")}, possible {_possible.Count(r=>Area(r.Low)==Area(n) || Area(r.High)==Area(n))}, old {_old.Count(r=>Area(r.Low)==Area(n) || Area(r.High)==Area(n))}, laid {_ramps.Count(r=>Area(r.Low)==Area(n) || Area(r.High)==Area(n))}"))+"\n"+
                string.Join("\n",_possible.Select((r,n)=>(r,n)).Where(q=>_at[q.r.Low].DistanceTo(at)<130 || _at[q.r.High].DistanceTo(at)<130).Select(q=>
                $"  {(_ramps.Any(r=>r.Edge==q.r.Edge && r.Face==q.r.Face)?"LAID":"")} face {q.r.Face} area {Area(q.r.Low)}-{Area(q.r.High)} ({_at[q.r.Low].X:0},{_at[q.r.Low].Y:0})-({_at[q.r.High].X:0},{_at[q.r.High].Y:0}) cost {q.r.Cost:0}{(_refused.Contains(q.n)?" refused":"")}"))+"\n"+
                string.Join("\n",_shelves.Where(s=>s.Value.Line.Any(p=>p.DistanceTo(at)<130)).Select(s=>$"  SHELF face {s.Key.Face} grade {s.Value.Grade:0.00} score {s.Value.Score:0.0} lift {s.Value.Lift[0]:0}-{s.Value.Lift[^1]:0}: {string.Join(" ",s.Value.Line.Where((_,n)=>n%4==0).Append(s.Value.Line[^1]).Select(p=>$"{p.X:0},{p.Y:0}"))}"));
        }
        public string Report()
        {
            var text=new StringBuilder();
            text.AppendLine($"{Corners} corners, {_edges.Count} edges, {_possible.Count} possible ramps, worked out in {Milliseconds:0} ms with {Again} more tries, of which wishes {Wishes:0}, with heights {Heights:0}");
            var areas=Enumerable.Range(0,_at.Count).Where(n=>Area(n)==n && _size[n]>=SmallestArea).ToArray();
            text.AppendLine($"{areas.Length} areas of {SmallestArea} m2 or more, {Unreached} without a ramp, lowland {_size[_root]:0} m2, third ramps {Thirds}");
            foreach(int a in _left_out.OrderByDescending(a=>_size[a]).Take(12))
            {
                var some=Enumerable.Range(0,_at.Count).Where(n=>Area(n)==a).ToArray();
                text.AppendLine($"left out: {_size[a]:0} m2, level {_level[a]}, {some.Length} places from ({_at[a].X:0},{_at[a].Y:0}), possible ramps {_possible.Count(r=>Area(r.Low)==a || Area(r.High)==a)}");
            }
            text.AppendLine("sizes: "+Spread(areas.Where(a=>a!=_root).Select(a=>_size[a])));
            text.AppendLine("farthest from the first two ramps: "+string.Join(" ",After.Order().Select(a=>$"{a:0}")));
            text.AppendLine("areas over 3000 m2: "+string.Join(" ",areas.Where(a=>_size[a]>3000).Select(a=>_size[a]).Order().Select(a=>$"{a/1000:0.0}k")));
            var levels=_land._levels;
            foreach(var (name,ramps) in new[]{("before",_old),("after",_ramps)})
            {
                var cliff=ramps.Where(r=>Area(r.Low)!=Area(r.High)).ToList();
                bool Upper(Ramp r)=>levels.Tread(_level[r.Low])>=14;
                text.AppendLine($"{name}: {ramps.Count} ramps, {ramps.Count(Upper)} on the mountain and {ramps.Count(r=>!Upper(r))} in the lowland"+(name=="before"?$", and {_oldPasses.Count} passes over saddles":"")+$", {ramps.Count-cliff.Count} between parts of one area");
                var pairs=cliff.GroupBy(r=>(Area(r.Low),Area(r.High))).Select(g=>g.Count()).ToArray();
                text.AppendLine($"{name}: {pairs.Length} joined pairs, ramps a pair: {pairs.DefaultIfEmpty(0).Average():0.00} on average, {pairs.DefaultIfEmpty(0).Max()} at most");
                text.AppendLine($"{name}: {cliff.Count(r=>_hollows.Contains(Area(r.Low)))} of them only lead out of one of {_hollows.Count} hollows and are left out below");
                var up=cliff.Where(r=>!_hollows.Contains(Area(r.Low))).ToLookup(r=>Area(r.High));
                foreach(var (lo,hi) in new[]{(SmallestArea,3000f),(3000f,10000f),(10000f,LargeArea),(LargeArea,200000f),(200000f,1e9f)})
                {
                    var some=areas.Where(a=>a!=_root && !_hollows.Contains(a) && _size[a]>=lo && _size[a]<hi).Select(a=>up[a].Count()).ToArray();
                    if(some.Length==0)continue;
                    text.AppendLine($"{name}: areas of {lo:0} to {hi:0} m2: {some.Length}, ramps up {some.Average():0.00} on average, most {some.Max()}; none {some.Count(n=>n==0)}, one {some.Count(n=>n==1)}, two {some.Count(n=>n==2)}, three {some.Count(n=>n==3)}, more {some.Count(n=>n>3)}");
                }
                // From each ramp to the next one up to the same area, along the ledge.
                var apart=new List<float>();var reach=new List<float>();
                foreach(var g in up)
                {
                    var ends=g.Select(r=>r.High).ToArray();
                    if(_size[g.Key]>=LargeArea)reach.Add(Farthest(g.Key,Walk(ends)));
                    if(ends.Length<2)continue;
                    for(int n=0;n<ends.Length;n++){var walk=Walk(new[]{ends[n]});apart.Add(ends.Where((_,m)=>m!=n).Min(e=>walk[e]));}
                }
                text.AppendLine($"{name}: walk from a ramp to the next one up to the same area, m: {Spread(apart)}");
                text.AppendLine($"{name}: farthest place on a large area from a ramp up to it, m: {Spread(reach)}");
            }
            return text.ToString().TrimEnd();
        }
        // Every stretch that ought to be walkable: ramps, and the ledges between them.
        public List<(Vector2 From,Vector2 To,string Name)> Stretches=new();
        public IEnumerable<(Vector2 Low,Vector2 High,int Face,bool Second,float Size)> Ramps(bool old)=>
            (old?_old:_ramps).Select(r=>_shelves.TryGetValue((r.Edge,r.Face),out var s) && !old?(s.Line[0],s.Line[^1],r.Face,r.Second,_size[Area(r.High)]):(_at[r.Low],_at[r.High],r.Face,r.Second,_size[Area(r.High)]));
        public string Print()=>string.Join(";",_ramps.Select(r=>$"{_edges[r.Edge].I},{_edges[r.Edge].J},{_edges[r.Edge].Down},{r.Face}"+(_shelves.TryGetValue((r.Edge,r.Face),out var s)?$",{s.First},{s.Last},{s.Line[0].X:0.00}":"")));
    }

    internal string RampReport()
    {
        var text=NetworkOf(default).Report()+"\n"+NetworkOf(default).ShelfReport();
        for(int n=0;n<3;n++){_climbMemo=null;var again=new Network(this,default);text+=$"\nagain {again.Milliseconds:0} ms, wishes {again.Wishes:0}, heights {again.Heights:0}, same {again.Print()==RampPrint()}";}
        return text;
    }
    internal List<(Vector2 From,Vector2 To,string Name)> Stretches=>NetworkOf(default).Stretches;
    internal string Leaks(Func<Vector2,int> patch)=>NetworkOf(default).Leaks(patch);
    internal string Missed(Func<Vector2,bool> reached)=>NetworkOf(default).Missed(reached);
    internal string About(Vector2 at)=>NetworkOf(default).About(at);
    internal string RampPrint()=>NetworkOf(default).Print();
    internal IEnumerable<(Vector2 Low,Vector2 High,int Face,bool Second,float Size)> Ramps(bool old)=>NetworkOf(default).Ramps(old);

    // Where a point of the lattice lies, as ClimbRelief draws the ways.
    private Vector2 OnGround(Vector2 at)
    {
        const float wider=Pace/Spacing;
        float x=0,z=0;
        for(int n=0;n<6;n++)
        {
            float i=at.X-(n==0?0:Wander*Noise(x/33+71,z/33)),j=at.Y-(n==0?0:Wander*Noise(x/33,z/33-37));
            float px=(i*_ax+j*_bx)*wider,pz=(i*_az+j*_bz)*wider;
            if(n==0){x=px;z=pz;}
            Bend(x,z,out var wx,out var wz);x+=px-wx;z+=pz-wz;
        }
        return new(x,z);
    }

    // The same as in ClimbLand.
    private float Swelling(Vector2 at)=>15*Swell(at.X/540+11,at.Y/540)+5*Swell(at.X/190-3,at.Y/190);
    // How deep faces are cut at a spot on an edge of the lattice, as ClimbLand has it.
    private float GateAt(ClimbMemo memo,Vector2 at,float mean,int i,int j,bool down,float s)
    {
        int x=(int)at.X,z=(int)at.Y,p=down?i:i+1,q=down?j+1:j;
        float inland=CoastalField(x,z),distance=Landing.DistanceTo(at);
        float gate=Ease(48,66,inland)*Ease(28,40,distance);
        if(gate<=0)return 0;
        gate*=Max(Broken(x,z),Ease(12,34,mean));
        float stretch=Mix(ClimbStretch(memo,i,j),ClimbStretch(memo,p,q),s*s*(3-2*s)),climb=Mix(ClimbCoast(memo,i,j).Climb,ClimbCoast(memo,p,q).Climb,s);
        float rise=Math.Clamp((inland-12)/(218*stretch),0,1),upland=rise*rise*(3-2*rise);
        float slope=.105f*(1-upland)+(Upland-inland*.105f)*6*rise*(1-rise)/(218*stretch);
        return gate*(1-Ease(.22f,.38f,slope*climb));
    }
}
