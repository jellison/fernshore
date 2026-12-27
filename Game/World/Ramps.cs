using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using static System.MathF;

public partial class Coast
{
    // Every area this large, in square metres, can be reached. Smaller shelves are part
    // of the cliff.
    internal const float SmallestArea=400;
    // An area this large gets a second ramp, at least this walk along the ledge from the first.
    internal const float LargeArea=50000,RampSpacing=300;
    // How steep ramps are on average. The first at which one fits is taken.
    // The gentle one is only for a ledge that would be out of reach without it. Round a
    // small knob the inner side of a ramp is much shorter than its middle, and steeper.
    private static readonly float[] Slopes={.36f,.42f},Gentle={.28f};

    /// <summary>A way up from one area to a higher one.</summary>
    internal sealed record Ramp(Vector2[] Line,int Low,int High,bool Second);
    /// <summary>A part of the land that hangs together without any ramp. Root is one on each dry piece.</summary>
    internal sealed record Area(int Id,float Size,bool Root,bool Reached);

    /// <summary>
    /// Chooses the ramps of a whole land at once. The first to reach an area is the only
    /// one it gets, unless it is large. Then a second goes as far round it as there is
    /// room. Every ramp is walked before it counts.
    /// </summary>
    private sealed class Plan
    {
        // A shelf that could join two areas. A land has tens of thousands, and as objects
        // they would stop the game whenever the garbage collector went through them. So
        // they go by their number and hold no references. Low and High are areas, and the
        // rungs lie on one of the benches.
        struct Option
        {
            public Shelf Shelf;public int Low,High,Bench,From;public bool Unfit;
            public readonly int Other(int area)=>area==Low?High:Low;
        }
        // What one thread has cut so far.
        sealed record Bench(int Number,Pile<Rung> Rungs);
        // How an area was reached, and from where. No way leads to a root.
        readonly record struct Entry(int Way,int From);
        const int NoWay=-1;

        readonly Coast _coast;
        readonly Ledges _ground;
        readonly Maps _maps;
        readonly Option[] _options;
        readonly List<Bench> _benches=new();
        // The options that touch an area, one area after the other, and where each begins.
        readonly int[] _first;
        int[] _touching;
        readonly Dictionary<int,Entry> _entries=new();
        readonly List<int> _chosen=new();
        readonly HashSet<int> _second=new();
        readonly int[] _far; // walk from where an area was entered, in fifths of a metre
        readonly HashSet<int> _roots=new();
        int _offered;

        internal List<ShelfPiece> Pieces
        {
            get
            {
                var found=new List<ShelfPiece>();
                for(int n=0;n<_chosen.Count;n++)_options[_chosen[n]].Shelf.Pieces(Line(_chosen[n]),n,found);
                return found;
            }
        }
        internal Ramp[] Ramps=>_chosen.Select(o=>new Ramp(PointsOf(o),_options[o].Low,_options[o].High,_second.Contains(o))).ToArray();
        Vector2[] PointsOf(int option)
        {
            var line=Line(option);
            var points=new Vector2[line.Length];
            for(int n=0;n<points.Length;n++)points[n]=line[n].At;
            return points;
        }
        ReadOnlySpan<Rung> Line(int option)
        {
            ref readonly var o=ref _options[option];
            return _benches[o.Bench].Rungs[o.From,o.Shelf.Rungs];
        }
        internal Area[] Areas=>Enumerable.Range(1,_ground.Size.Length-1).Where(a=>_ground.Size[a]>=SmallestArea || _entries.ContainsKey(a))
            .Select(a=>new Area(a,_ground.Size[a],_roots.Contains(a),_entries.ContainsKey(a))).ToArray();

        public Plan(Coast coast,Ledges ground,Cliffs cliffs,ParallelOptions workers,Maps maps)
        {
            _coast=coast;_ground=ground;_maps=maps;
            _far=maps.Take<int>(ground.Wide*ground.Deep);
            _first=new int[ground.Size.Length+1];
            // Every station can begin one shelf each way, and gets a second chance at most.
            _options=maps.Take<Option>(4*cliffs.Stations);
            Offer(cliffs,Slopes,workers);
            // The largest area of every dry piece. Everything else is reached from there.
            var largest=new Dictionary<int,int>();
            for(int a=1;a<ground.Size.Length;a++)
                if(!largest.TryGetValue(ground.Piece[a],out int best) || ground.Size[a]>ground.Size[best])largest[ground.Piece[a]]=a;
            foreach(int root in largest.Values)if(ground.Size[root]>=SmallestArea)_roots.Add(root);
            foreach(int root in _roots.Order())_entries[root]=new(NoWay,0);
            // Most ramps keep well apart. An area that finds no room that way may have one
            // closer to its neighbour.
            foreach(float gap in new[]{24f,14f})First(gap);
            if(Enumerable.Range(1,ground.Size.Length-1).Any(a=>ground.Size[a]>=SmallestArea && !_entries.ContainsKey(a)))
            {
                Offer(cliffs,Gentle,workers);
                First(14);
            }
            Prune();
            Second();
        }

        // Adds everything that could be cut into the cliffs, always in the same order. Each
        // station has a place of its own for either way, so it never matters which thread
        // comes first.
        void Offer(Cliffs cliffs,float[] slopes,ParallelOptions workers)
        {
            Func<Vector2,float> height=_ground.HeightAt;
            var idle=new Stack<Bench>(_benches);
            Bench Sit()
            {
                lock(idle)
                {
                    if(idle.TryPop(out var bench))return bench;
                    bench=new(_benches.Count,new(_maps,1<<18));
                    _benches.Add(bench);
                    return bench;
                }
            }
            int start=_offered;
            Parallel.For(0,cliffs.All.Count,workers,Sit,(c,_,bench)=>{
                var all=cliffs.Along(c);
                int place=start+2*cliffs.All[c].From;
                for(int first=0;first<all.Length;first++)for(int way=1;way>=-1;way-=2,place++)foreach(float slope in slopes)
                {
                    if(Shelf.Fit(all,first,way,slope,height,bench.Rungs) is not {} shelf)continue;
                    var line=bench.Rungs.Next(shelf.Rungs);
                    int low=_ground.AreaAt(line[0].At),high=_ground.AreaAt(line[^1].At);
                    if(low!=0 && high!=0 && low!=high && !Spoils(line))
                    {
                        _options[place]=new(){Shelf=slope==Slopes[0]?shelf:shelf with {Score=shelf.Score+40},Low=low,High=high,Bench=bench.Number,From=bench.Rungs.Count};
                        bench.Rungs.Keep(shelf.Rungs);
                    }
                    break;
                }
                return bench;
            },bench=>{lock(idle)idle.Push(bench);});
            // Close the gaps.
            int end=start+2*cliffs.Stations;
            for(int n=start;n<end;n++)if(_options[n].Low!=0)_options[_offered++]=_options[n];
            Array.Clear(_options,_offered,end-_offered);
            Sort();
        }
        // Lists the options by the areas they touch.
        void Sort()
        {
            Array.Clear(_first);
            for(int n=0;n<_offered;n++){_first[_options[n].Low]++;_first[_options[n].High]++;}
            for(int a=1;a<_first.Length;a++)_first[a]+=_first[a-1];
            _touching=new int[2*_offered];
            for(int n=_offered-1;n>=0;n--){_touching[--_first[_options[n].High]]=n;_touching[--_first[_options[n].Low]]=n;}
        }
        ArraySegment<int> Touching(int area)=>new(_touching,_first[area],_first[area+1]-_first[area]);

        // Whether it would cut into the level square on the top of a mountain.
        bool Spoils(ReadOnlySpan<Rung> line)
        {
            foreach(var top in _ground.Mountains)
                foreach(var (at,bed) in line)
                {
                    var off=(at-top.Green).Abs()-Vector2.One*GreenSide*.5f;
                    if(off.Max(Vector2.Zero).Length()<ShelfHalf+ShelfShoulder+Max(0,top.Height-bed)/(.7f*ShelfWall))return true;
                }
            return false;
        }

        // Outward from the lowland by the length of the walk.
        void First(float gap)
        {
            var open=new PriorityQueue<(int Way,int From,float Crowd),(float,int)>();
            void Leave(int area)
            {
                foreach(int way in Touching(area))
                {
                    ref readonly var option=ref _options[way];
                    int to=option.Other(area);
                    if(_entries.ContainsKey(to))continue;
                    float cost=Walked(way,area)*.2f+8*option.Shelf.Score+(to==option.Low?500:0)+(_ground.Size[to]<SmallestArea?2000:0);
                    open.Enqueue((way,area,0),(cost,way));
                }
            }
            foreach(int area in _entries.Keys.Order())Leave(area);
            while(open.TryDequeue(out var step,out var at))
            {
                var (way,from,crowd)=step;
                int to=_options[way].Other(from);
                if(_options[way].Unfit || _entries.ContainsKey(to))continue;
                // Those laid since may stand in its way.
                float now=Crowding(way,gap);
                if(now>1e8f)continue;
                if(now>crowd+1){open.Enqueue((way,from,now),(at.Item1+8*(now-crowd),way));continue;}
                if(!Fits(way))continue;
                _chosen.Add(way);
                _entries[to]=new(way,from);
                Measure(to,Square(End(way,to)),_far,Walked(way,from));
                Leave(to);
            }
        }
        // The end of a ramp on one of the two areas it joins.
        Vector2 End(int way,int area)=>area==_options[way].Low?Line(way)[0].At:Line(way)[^1].At;
        int Square(Vector2 p)=>_ground.At((int)Floor(p.X),(int)Floor(p.Y));
        int Walked(int way,int area)=>_far[Square(End(way,area))]+(int)(5*_options[way].Shelf.Length);

        // Small shelves stay part of the cliff unless something larger hangs on them.
        void Prune()
        {
            for(bool again=true;again;)
            {
                again=false;
                foreach(var (area,entry) in _entries.OrderBy(e=>e.Key).ToArray())
                {
                    if(entry.Way==NoWay || _ground.Size[area]>=SmallestArea || _entries.Values.Any(e=>e.From==area))continue;
                    _entries.Remove(area);_chosen.Remove(entry.Way);again=true;
                }
            }
        }

        // One on the far side of every large area, if it lies far enough from the first.
        void Second()
        {
            var far=_maps.Take<int>(_ground.Wide*_ground.Deep);
            foreach(int area in _entries.Keys.Order())
            {
                var entry=_entries[area];
                if(entry.Way==NoWay || _ground.Size[area]<LargeArea)continue;
                Measure(area,Square(End(entry.Way,area)),far,0);
                float Apart(int way)=>.2f*far[Square(End(way,area))];
                bool Useful(int way)=>!_options[way].Unfit && _options[way].Other(area) is int other && _entries.ContainsKey(other) && !Behind(other,area) && Apart(way)>=RampSpacing;
                foreach(int way in Touching(area).Where(Useful).OrderByDescending(w=>Apart(w)-4*_options[w].Shelf.Score).ThenBy(w=>w))
                {
                    if(Crowding(way,24)>1e8f || !Fits(way))continue;
                    _chosen.Add(way);_second.Add(way);
                    break;
                }
            }
        }
        // Whether the only way to an area leads over another one.
        bool Behind(int area,int other)
        {
            for(;area!=other;area=_entries[area].From)if(_entries[area].Way==NoWay)return false;
            return true;
        }

        // Ramps one after the other are not to make one long stair, nor cut into each other.
        float Crowding(int way,float room)
        {
            float cost=0;
            var p=Line(way);
            var (low,high)=(_options[way].Low,_options[way].High);
            foreach(int other in _chosen)
            {
                var q=Line(other);
                if(q[0].At.DistanceTo(p[0].At)>250)continue;
                float gap=1e9f;
                for(int n=0;n<p.Length;n+=2)for(int m=0;m<q.Length;m+=2)gap=Min(gap,p[n].At.DistanceSquaredTo(q[m].At));
                if(gap<room*room)return 1e9f;
                bool above=_options[other].High==low;
                if(!above && _options[other].Low!=high)continue;
                var upper=above?p:q;var lower=above?q:p;
                bool on=(lower[^1].At-lower[^4].At).Normalized().Dot((upper[3].At-upper[0].At).Normalized())>.5f;
                cost+=Max(0,45-upper[0].At.DistanceTo(lower[^1].At))*(on?1.6f:.5f);
            }
            return cost;
        }

        // The walk over one area from one spot, straight or diagonally from square to square.
        Stack<int>[] _rings; // all empty again once a walk is over
        void Measure(int area,int from,int[] far,int start)
        {
            const int side=5,corner=7;
            int wide=_ground.Wide;
            var map=_ground.Area;
            var rings=_rings??=Enumerable.Range(0,corner+1).Select(_=>new Stack<int>()).ToArray();
            Span<(int By,int Cost)> steps=stackalloc (int,int)[]{(1,side),(-1,side),(wide,side),(-wide,side),
                (wide+1,corner),(wide-1,corner),(-wide+1,corner),(-wide-1,corner)};
            // Zero means not yet, so everything counts from one.
            far[from]=start+1;
            rings[(start+1)%rings.Length].Push(from);
            for(int at=start+1,idle=0;idle<rings.Length;at++,idle++)
            {
                var ring=rings[at%rings.Length];
                while(ring.TryPop(out int n))
                {
                    if(far[n]!=at)continue;
                    idle=0;
                    foreach(var (by,cost) in steps)
                    {
                        int to=n+by;
                        if(map[to]!=area || far[to]!=0 && far[to]<=at+cost)continue;
                        far[to]=at+cost;
                        rings[(at+cost)%rings.Length].Push(to);
                    }
                }
            }
        }

        // Whether it can be walked, and those beside it still can.
        bool Fits(int way)
        {
            if(!Walkable(way,way)){_options[way].Unfit=true;return false;}
            foreach(int other in _chosen)if(Near(other,way) && !Walkable(other,way))return false;
            return true;
        }
        bool Near(int a,int b)
        {
            foreach(ref readonly var p in Line(a))foreach(ref readonly var q in Line(b))
                if(p.At.DistanceSquaredTo(q.At)<4*ShelfReach*ShelfReach)return true;
            return false;
        }

        // Whether an animal gets from one ledge to the other once the ground is cut. This
        // follows the same rule as the areas themselves, and leaves out everything that
        // is more than a few steps to one side. Reaching the end of the ramp is not enough,
        // because the notch may keep it apart from the ledge around it.
        // This runs thousands of times, always on the same thread, and uses these again.
        float[] _cut=Array.Empty<float>();
        bool[] _free=Array.Empty<bool>();
        readonly Stack<int> _open=new();
        readonly List<ShelfPiece> _pieces=new();
        bool Walkable(int way,int added)
        {
            var line=Line(way);
            var (lower,upper)=(_options[way].Low,_options[way].High);
            const int aside=14;
            const float clear=8;
            Vector2 low=line[0].At,high=low;
            foreach(ref readonly var p in line){low=low.Min(p.At);high=high.Max(p.At);}
            int left=(int)Floor(low.X)-aside,top=(int)Floor(low.Y)-aside;
            int wide=(int)Floor(high.X)+1+aside-left,deep=(int)Floor(high.Y)+1+aside-top;
            if(!_ground.Holds(left,top) || !_ground.Holds(left+wide,top+deep))return false;
            _pieces.Clear();
            int beside=0;
            foreach(int o in _chosen)if(o==way || Near(o,way))_options[o].Shelf.Pieces(Line(o),beside++,_pieces);
            if(added==way || Near(added,way))_options[added].Shelf.Pieces(Line(added),beside,_pieces);
            var pieces=CollectionsMarshal.AsSpan(_pieces);
            int size=wide*deep;
            if(_cut.Length<size){_cut=new float[2*size];_free=new bool[2*size];}
            var (height,free)=(_cut,_free);
            for(int n=0;n<size;n++)
                height[n]=_coast.Shelve(left+n%wide,top+n/wide,_ground.Height[_ground.At(left+n%wide,top+n/wide)],pieces,out _);
            for(int n=0;n<size;n++)
            {
                int x=n%wide,z=n/wide;
                free[n]=x>0 && z>0 && x<wide-2 && z<deep-2;
                for(int j=-1;j<=1 && free[n];j++)for(int i=-1;i<=1 && free[n];i++)
                {
                    int m=n+j*wide+i;
                    free[n]=Grade(height[m],height[m+1],height[m+wide],height[m+wide+1])<=Climbable;
                }
            }
            // All of a ramp has to be good, four metres wide, and not just a line up it. The
            // inner side of a sharp bend can rise too fast.
            for(int n=2;n+1<line.Length;n++)
            for(float t=0;t<1;t+=.2f)
            {
                var at=line[n-1].At.Lerp(line[n].At,t);
                int x=(int)Floor(at.X)-left,z=(int)Floor(at.Y)-top;
                for(int j=z-2;j<=z+2;j++)for(int i=x-2;i<=x+2;i++)
                {
                    int m=j*wide+i;
                    if(new Vector2(left+i+.5f,top+j+.5f).DistanceSquaredTo(at)<=4.4f && Grade(height[m],height[m+1],height[m+wide],height[m+wide+1])>Climbable-.02f)return false;
                }
            }
            // Where the ledge above falls away behind its lip, the end of a ramp would stick
            // out as a dam.
            for(int n=1;n<line.Length;n++)
            {
                var side=(line[n].At-line[n-1].At).Normalized().Orthogonal()*7;
                int Spot(Vector2 p)=>((int)Round(p.Y)-top)*wide+(int)Round(p.X)-left;
                for(float t=0;t<=1;t+=.2f)
                {
                    var at=line[n-1].At.Lerp(line[n].At,t);
                    int m=Spot(at);
                    float fill=height[m]-_ground.Height[_ground.At(left+m%wide,top+m/wide)];
                    if(fill>.2f && height[m]-Max(height[Spot(at+side)],height[Spot(at-side)])>1.4f)return false;
                }
            }
            // Out on the ledge, past everything the ramp has changed.
            static bool Beyond(Vector2 p,ReadOnlySpan<Rung> line)
            {
                foreach(ref readonly var q in line)if(p.DistanceSquaredTo(q.At)<clear*clear)return false;
                return true;
            }
            bool up=false,down=false;
            var open=_open;
            open.Clear();
            open.Push(((int)Floor(line[0].At.Y)-top)*wide+(int)Floor(line[0].At.X)-left);
            while(open.TryPop(out int n))
            {
                if(!free[n])continue;
                free[n]=false;
                int area=_ground.Area[_ground.At(left+n%wide,top+n/wide)];
                if((area==upper && !up || area==lower && !down) && Beyond(new(left+n%wide,top+n/wide),line))
                {
                    up|=area==upper;down|=area==lower;
                    if(up && down)return true;
                }
                open.Push(n-1);open.Push(n+1);open.Push(n-wide);open.Push(n+wide);
            }
            return false;
        }
    }
}
