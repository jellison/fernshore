using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static System.MathF;

public partial class Expedition
{
    // A whole land from beach to beach, one square per metre. It asks for the ground as
    // the game does and knows nothing about the plan of the ramps.
    sealed class LandMap
    {
        // Somebody can wade in up to here, and does not swim.
        const float Wade=-.45f;
        public readonly int Left,Top,Side;
        public readonly float[] Real,Bare;
        public Vector2 At(int n)=>new(Left+n%Side,Top+n/Side);
        public int Near(Vector2 p)=>((int)Floor(p.Y)-Top)*Side+(int)Floor(p.X)-Left;
        float Grade(float[] h,int n)=>_land.CellGrade(h[n],h[n+1],h[n+Side],h[n+Side+1]);
        public float Grade(int n)=>Grade(Real,n);
        readonly Coast _land;

        public LandMap(Coast land,Vector2I which)
        {
            _land=land;
            var all=land.Bounds(which);
            Left=all.Position.X;Top=all.Position.Y;Side=all.Size.X;
            Real=new float[Side*Side];Bare=new float[Side*Side];
            Parallel.For(0,Side,z=>{
                var ground=new Coast.Survey(land);
                for(int x=0;x<Side;x++)
                {
                    int n=z*Side+x;
                    // Another land may reach into a corner.
                    if(land.LandAt(Left+x,Top+z) is {} here && here!=which){Real[n]=Bare[n]=-9;continue;}
                    Real[n]=ground[Left+x,Top+z];
                    Bare[n]=land.DistantHeight(Left+x,Top+z);
                }
            });
        }
        // Where a body 2.32 m wide fits: the square itself and the eight around it.
        bool[] Room(Func<int,bool> shut)
        {
            var closed=new bool[Side*Side];
            Parallel.For(0,Side-1,z=>{for(int x=0;x<Side-1;x++)closed[z*Side+x]=shut(z*Side+x);});
            var free=new bool[Side*Side];
            Parallel.For(1,Side-2,z=>{
                for(int x=1;x<Side-2;x++)
                {
                    int n=z*Side+x;
                    free[n]=!(closed[n-Side-1]||closed[n-Side]||closed[n-Side+1]||closed[n-1]||closed[n]||closed[n+1]||closed[n+Side-1]||closed[n+Side]||closed[n+Side+1]);
                }
            });
            return free;
        }
        bool Deep(float[] h,int n)=>Min(Min(h[n],h[n+1]),Min(h[n+Side],h[n+Side+1]))<Wade;
        // Ground that hangs together, numbered from one, and how large each piece is.
        public (int[] Piece,List<int> Size) Pieces(float[] h,bool faces,bool[] also=null)
        {
            var free=Room(n=>Deep(h,n) || faces && Grade(h,n)>Coast.Climbable || also!=null && also[n]);
            var piece=new int[free.Length];
            var size=new List<int>{0};
            var open=new Stack<int>();
            for(int n=0;n<free.Length;n++)
            {
                if(!free[n] || piece[n]!=0)continue;
                int count=0,mark=size.Count;
                piece[n]=mark;open.Push(n);
                while(open.TryPop(out int m))
                {
                    count++;
                    foreach(int to in new[]{m-1,m+1,m-Side,m+Side})
                        if(free[to] && piece[to]==0){piece[to]=mark;open.Push(to);}
                }
                size.Add(count);
            }
            return (piece,size);
        }
        // How far it is to walk inside one piece, or infinity.
        public float Walk(int[] piece,int from,int to)
        {
            var far=new Dictionary<int,float>{[from]=0};
            var open=new PriorityQueue<int,float>();
            open.Enqueue(from,0);
            var goal=At(to);
            while(open.TryDequeue(out int n,out _))
            {
                if(n==to)return far[n];
                for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++)
                {
                    int m=n+j*Side+i;
                    if(m==n || piece[m]!=piece[from])continue;
                    float cost=far[n]+(i!=0 && j!=0?1.41421356f:1);
                    if(far.TryGetValue(m,out float known) && known<=cost+1e-3f)continue;
                    far[m]=cost;open.Enqueue(m,cost+At(m).DistanceTo(goal));
                }
            }
            return float.PositiveInfinity;
        }
    }

    // Players never get anywhere this suddenly, so a check that moves one waits first,
    // with room for the wildlife around.
    Vector3 Arriving(Vector2 p){Land.Await(new[]{p},DiscoverRange+1.5f*Wildlife.Region);return Surface(p,.04f);}

    // Every step along a ramp, without the ledges at its ends: where, and which way.
    static IEnumerable<(Vector2 At,Vector2 Way)> Along(Vector2[] line,int skip)
    {
        for(int n=1+skip;n<line.Length-skip;n++)
        {
            var way=line[n]-line[n-1];
            int steps=Mathf.CeilToInt(way.Length()/.5f);
            for(int i=0;i<steps;i++)yield return (line[n-1]+way*(i/(float)steps),way.Normalized());
        }
    }

    // The rules for the ways up, on whole lands. Everything is measured on the ground
    // that players get, with the plan only saying where the ramps should be.
    public int CheckRamps(bool sample=false)
    {
        int checks=0;
        void Check(bool ok,string message){Expect(ok,message);checks++;}
        // The land of 16 has a mountain and an islet of 24 hectares, and 417 has two small
        // ones. 388044 has a small round knob, the hardest place for a ramp. Most lands have
        // both biomes, and 31337 is woodland from shore to shore.
        var seeds=sample?new[]{16}:new[]{16,417,-72977,11209,3246630,1047321,31337,33142550,388044,-1703996611};
        int islets=0,pairs=0,large=0,tops=0;
        foreach(var (seed,weights) in seeds.Select(s=>(s,Mix(50,50))).Concat(sample?Array.Empty<(int,Dictionary<Coast.Biome,int>)>():new[]{(417,Mix(1,0)),(3246630,Mix(1,0))}))
        {
            Rebuild(seed,true,"Ledger",weights:weights);
            var form=Land.LandformOf(Land.Home);
            var map=new LandMap(Land,Land.Home);
            var (dry,_)=map.Pieces(map.Real,false);
            var (real,reals)=map.Pieces(map.Real,true);
            var (bare,bares)=map.Pieces(map.Bare,true);

            // The largest ledge of every dry piece is where one starts. Everything of
            // 400 m² or more must hang together with it.
            var root=new Dictionary<int,int>();
            var home=new int[reals.Count];
            for(int n=0;n<real.Length;n++)if(real[n]!=0)home[real[n]]=dry[n];
            for(int a=1;a<reals.Count;a++)if(!root.TryGetValue(home[a],out int best) || reals[a]>reals[best])root[home[a]]=a;
            var cut=Enumerable.Range(1,reals.Count-1).Where(a=>root[home[a]]!=a).OrderByDescending(a=>reals[a]).ToArray();
            int most=cut.Length==0?0:reals[cut[0]],dryLand=root.Values.Count(a=>reals[a]>=Coast.SmallestArea);
            string where=most==0?"":$" at {map.At(Array.IndexOf(real,cut[0]))}";
            Check(most<Coast.SmallestArea,
                $"Every ledge of 400 m² or more on the whole land can be reached, {root.Values.Sum(a=>reals[a])/10000f:0} hectares on {dryLand} dry pieces. The largest that cannot has {most} m²{where}   ·   {seed}");
            islets+=dryLand-1;
            tops+=CheckTops(map,real,Check);

            // Without the ramps the same ledges must fall apart, each with one way in.
            var closed=new bool[real.Length];
            foreach(var ramp in form.Ramps)foreach(var (at,_) in Along(ramp.Line,1))
                for(int j=-3;j<=3;j++)for(int i=-3;i<=3;i++)if(i*i+j*j<=9)closed[map.Near(at+new Vector2(i,j))]=true;
            var (apart,aparts)=map.Pieces(map.Real,true,closed);
            var holds=new Dictionary<(int Now,int Before),int>();
            for(int n=0;n<apart.Length;n++)if(apart[n]!=0 && bare[n]!=0)
                holds[(apart[n],bare[n])]=holds.GetValueOrDefault((apart[n],bare[n]))+1;
            var joined=holds.Where(p=>p.Value>=100).GroupBy(p=>p.Key.Now,p=>p.Key.Before).Where(g=>g.Count()>1).ToArray();
            Check(joined.Length==0,$"No two of the {bares.Count(s=>s>=Coast.SmallestArea)} ledges join anywhere but over a ramp"+
                (joined.Length>0?$". {string.Join(", ",joined.Take(5).Select(g=>$"{string.Join("+",g.Select(a=>bares[a]))} m² near {map.At(Array.IndexOf(apart,g.Key))}"))}":"")+$"   ·   {seed}");

            // From the starts outward over the first ramps. A ledge that is reached twice
            // that way has one too many.
            (int Low,int High) Ends(Coast.Ramp r)=>(bare[map.Near(r.Line[0])],bare[map.Near(r.Line[^1])]);
            var touching=form.Ramps.SelectMany(r=>new[]{(Area:Ends(r).Low,Ramp:r),(Area:Ends(r).High,Ramp:r)}).ToLookup(p=>p.Area,p=>p.Ramp);
            var entry=new Dictionary<int,Coast.Ramp>();
            var starts=new Dictionary<int,int>();
            for(int a=1;a<bares.Count;a++){int d=dry[Array.IndexOf(bare,a)];if(!starts.TryGetValue(d,out int best) || bares[a]>bares[best])starts[d]=a;}
            var open=new Queue<int>(starts.Values);
            foreach(int a in starts.Values)entry[a]=null;
            int twice=0;
            var used=new HashSet<Coast.Ramp>();
            while(open.TryDequeue(out int a))foreach(var r in touching[a].Where(r=>!r.Second && used.Add(r)))
            {
                var (low,high)=Ends(r);
                int to=low==a?high:low;
                if(!entry.TryAdd(to,r))twice++;else open.Enqueue(to);
            }
            int first=form.Ramps.Count(r=>!r.Second),reached=Enumerable.Range(1,bares.Count-1).Count(a=>bares[a]>=Coast.SmallestArea && entry.ContainsKey(a));
            Check(twice==0 && used.Count==first && !entry.ContainsKey(0) && reached==bares.Count(s=>s>=Coast.SmallestArea),
                $"{first} ramps lead to {entry.Count-starts.Count} ledges, one to each   ·   {seed}");

            // On a mountain most ledges are large, and a second ramp then joins two of them.
            // Still each has to be the only one of a ledge that is large enough for it, far
            // enough round from the first.
            // An animal in the middle of a square also covers those around it.
            var room=bares.ToArray();
            for(int n=map.Side+1;n<bare.Length-map.Side-1;n++)
            {
                if(bare[n]!=0 || map.Bare[n]<0 || Land.CellGrade(map.Bare[n],map.Bare[n+1],map.Bare[n+map.Side],map.Bare[n+map.Side+1])>Coast.Climbable)continue;
                for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++)if(bare[n+j*map.Side+i] is >0 and int beside){room[beside]++;i=j=2;}
            }
            var goals=new Dictionary<Coast.Ramp,List<(int Area,float Far)>>();
            foreach(var (a,r) in entry.Where(e=>e.Value!=null && room[e.Key]>=Coast.LargeArea))
            {
                large++;
                Vector2 End(Coast.Ramp ramp)=>Ends(ramp).Low==a?ramp.Line[0]:ramp.Line[^1];
                foreach(var q in touching[a].Where(q=>q.Second))
                {
                    float far=map.Walk(bare,map.Near(End(r)),map.Near(End(q)));
                    if(!goals.TryGetValue(q,out var fit))goals[q]=fit=new();
                    if(far>=Coast.RampSpacing-2)fit.Add((a,far));
                }
            }
            var given=new Dictionary<int,(Coast.Ramp Ramp,float Far)>();
            bool Give(Coast.Ramp ramp,HashSet<int> tried)
            {
                foreach(var (a,far) in goals.GetValueOrDefault(ramp)??new())
                    if(tried.Add(a) && (!given.TryGetValue(a,out var other) || Give(other.Ramp,tried))){given[a]=(ramp,far);return true;}
                return false;
            }
            int extra=form.Ramps.Count(r=>r.Second),fair=form.Ramps.Count(r=>r.Second && Give(r,new()));
            pairs+=fair;
            Check(fair==extra,$"{fair} of {extra} second ramps are each the only one to a large ledge"+(fair>0?$", {given.Values.Min(g=>g.Far):0} m of walking from its first or more":"")+$"   ·   {seed}");

            // Whether one can stand on them, and whether they lie in the rock.
            float steepest=0,longest=0,filled=0;
            int steep=0,jut=0,cells=0;
            string bad="",sheer="";
            foreach(var ramp in form.Ramps)
            {
                float length=0;
                var last=ramp.Line[0];
                foreach(var (at,way) in Along(ramp.Line,1))
                {
                    length+=at.DistanceTo(last);last=at;
                    int here=map.Near(at);
                    for(int j=-2;j<=2;j++)for(int i=-2;i<=2;i++)
                    {
                        int n=here+j*map.Side+i;
                        if((map.At(n)+Vector2.One*.5f).DistanceTo(at)>2)continue;
                        cells++;
                        float grade=map.Grade(n);
                        steepest=Max(steepest,grade);
                        if(grade>Coast.Climbable){steep++;sheer=$" at {at}";}
                    }
                    filled=Max(filled,map.Real[here]-map.Bare[here]);
                    // Ground added with a drop on both sides would be a dam or a tongue and
                    // not a shelf.
                    var side=way.Orthogonal()*7;
                    float Down(Vector2 p)=>map.Real[here]-map.Real[map.Near(p)];
                    if(map.Real[here]>map.Bare[here]+.3f && Min(Down(at+side),Down(at-side))>1.6f){jut++;bad=$" at {at}";}
                }
                longest=Max(longest,length);
            }
            Check(steep==0 && steepest<Coast.Climbable,$"Ramps are 4 m wide or more. The steepest spot on one rises {steepest:0.00} m per metre{sheer}, and the longest is {longest:0} m   ·   {seed}");
            Check(jut==0 && filled<1.5f,$"No ramp sticks out of its cliff in {jut} places{bad}. At most {filled:0.0} m of ground is added under one   ·   {seed}");

            var tiles=form.Ramps.SelectMany(r=>r.Line.Select(Coast.TileAt)).Distinct().ToArray();
            int standing=0,hanging=0,solids=0;
            Parallel.ForEach(tiles,key=>{
                var ground=new Coast.Survey(Land,key);
                var here=new Rect2((Vector2)key*Coast.Tile,Vector2.One*Coast.Tile).Grow(8);
                var lines=form.Ramps.Select(r=>r.Line).Where(l=>l.Any(here.HasPoint)).ToArray();
                foreach(var o in Trees.SolidsIn(key,seed,ground))
                {
                    System.Threading.Interlocked.Increment(ref solids);
                    // Measured on the ramps themselves. The rule that keeps rocks off them
                    // may not be its own judge.
                    var at=new Vector2(o.X,o.Y);
                    if(lines.Any(l=>Enumerable.Range(1,l.Length-1).Any(n=>Geometry2D.GetClosestPointToSegment(at,l[n-1],l[n]).DistanceTo(at)<2.3f+o.Z)))
                        System.Threading.Interlocked.Increment(ref standing);
                    // The wall above a ramp, and the drop below it.
                    if(ground.OnFace(o.X,o.Y) && ground.NearPath(o.X,o.Y,3))System.Threading.Interlocked.Increment(ref hanging);
                }
            });
            Check(standing==0 && hanging==0 && solids>tiles.Length,
                $"None of {solids} trunks and rocks around the {form.Ramps.Length} ramps stands on one ({standing}) or hangs in the rock beside it ({hanging})   ·   {seed}");
        }
        Check(islets>0,$"{islets} islets off these shores were looked at too");
        Check(tops>=(sample?1:9),$"{tops} of these lands' mountains were climbed on the map");
        if(!sample)Check(large>5 && pairs>0,$"{pairs} of {large} large ledges have room for a second ramp and have one");

        // Nothing about a land may depend on what else was planned, or by how many threads.
        {
            var one=new Coast();var two=new Coast();
            foreach(var land in new[]{one,two})land.Generate(seeds[^1],Coast.Layout.Continent,Mix(50,50),true);
            var away=one.Home+new Vector2I(1,0);
            Coast.Landform Fresh(Coast land,Vector2I which,bool quiet)=>new(land,which,new(land,which),quiet,default);
            var a=Fresh(one,one.Home,false);
            Fresh(two,away,true);
            var b=Fresh(two,two.Home,true);
            bool same=a.Ramps.Length==b.Ramps.Length && a.Ramps.Zip(b.Ramps).All(p=>p.First.Second==p.Second.Second && p.First.Line.SequenceEqual(p.Second.Line));
            Check(same && a.Areas.SequenceEqual(b.Areas),$"All {a.Ramps.Length} ramps lie in the same places after another land and on fewer threads");
            one.Free();two.Free();
        }
        return checks;
    }
}
