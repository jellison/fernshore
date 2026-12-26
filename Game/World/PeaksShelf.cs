using Godot;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static System.MathF;

// PROTOTYPE, look E2. Ramps that climb along a cliff.
//
// A shelf follows the face it climbs: rock rises on its inner side, the drop is on the
// outer one, and it comes out on the ledge above through a notch in the lip. PeaksRamps.cs
// says which areas are joined and about where. Here the bare cliff is followed both ways
// from there, and the best stretch of it is cut.
public partial class Coast
{
    // Half the level width of a shelf, and the soft shoulder on either side of it, in metres.
    const float ShelfHalf=2.9f,ShelfShoulder=1.2f;
    // How steep a shelf is on average, and how far it is cut into the rock: all of it, or
    // half of it with a bank below the rest. The first that finds room is taken.
    private static readonly (float Grade,float Cut)[] ShelfKinds={(.36f,1),(.42f,1),(.36f,0),(.42f,0),(.48f,1),(.48f,0)};
    // How steep the rock beside it is.
    const float ShelfWall=3.1f;
    // How far it matters: up the wall of the tallest face.
    const float ShelfReach=17;

    // One straight piece of a shelf, with the lift at either end and which side the rock is on.
    private readonly record struct ShelfPiece(Vector2 A,Vector2 B,float HA,float HB,int Shelf,float Rock);
    private static readonly ShelfPiece[] NoPieces=Array.Empty<ShelfPiece>();
    [ThreadStatic] private static float _smooth;

    private ShelfPiece[] PiecesAt(int x,int z)
    {
        var memo=Climbing();var key=new Vector2I(x>>5,z>>5);
        if(memo.Pieces!=null && memo.PieceKey==key)return memo.Pieces;
        memo.PieceKey=key;
        return memo.Pieces=NetworkOf(LandOf(key.X*32+16,key.Y*32+16)).PiecesIn(key);
    }

    // Cuts the shelves here into the ground, or fills it up to them. Returns the distance
    // to the middle of the nearest.
    private float Shelve(int x,int z,ref float lift)
    {
        var pieces=PiecesAt(x,z);
        if(pieces.Length==0)return 1000;
        var p=new Vector2(x,z);float all=1000;
        for(int n=0;n<pieces.Length;)
        {
            int shelf=pieces[n].Shelf;float near=1e9f,bed=0,past=0;bool outer=false;
            for(;n<pieces.Length && pieces[n].Shelf==shelf;n++)
            {
                ref readonly var c=ref pieces[n];var d=c.B-c.A;
                float along=(p-c.A).Dot(d)/Max(d.LengthSquared(),1e-4f),s=Math.Clamp(along,0,1),far=p.DistanceSquaredTo(c.A+d*s);
                if(far<near){near=far;bed=Mix(c.HA,c.HB,s);outer=d.Cross(p-c.A)*c.Rock<0;past=Abs(along-s)*d.Length();}
            }
            near=Sqrt(near);all=Min(all,near);
            // The edge wanders like the face does.
            float over=near-ShelfHalf-.45f*Noise(x/6.3f+17,z/6.3f)-.2f*Noise(x/2.9f,z/2.9f-8);
            float give=over<=0?0:.45f*Min(over,ShelfShoulder)+ShelfWall*(1+.3f*Noise(x/9f-5,z/9f))*Max(0,over-ShelfShoulder);
            // On the outer side no rim of the old cliff is left standing. Past the ends the two
            // sides become the same again.
            float rim=Mix(9,ShelfShoulder,Min(1,past/4));
            float spare=outer && over>0?Mix(.2f,.45f,Min(1,past/4))*Min(over,ShelfShoulder)+ShelfWall*Max(0,over-rim):give;
            lift=Math.Clamp(lift,bed-give,bed+spare);
        }
        return all;
    }

    // What changes slowly, for eight metres of ground: how far the sea and the camp are,
    // how broken the land is, and how the lattice bends.
    private sealed class Around8
    {
        public readonly float Inland,Distance,Broken;readonly Vector2 _a,_b,_c,_d;readonly int _x,_z;
        public Around8(Coast land,int x,int z)
        {
            (_x,_z)=(x,z);
            Inland=land.CoastalField(x+4,z+4);Distance=land.Landing.DistanceTo(new(x+4,z+4));Broken=land.Broken(x+4,z+4);
            Vector2 At(int i,int j){land.Bend(i,j,out var wx,out var wz);return new(wx-i,wz-j);}
            (_a,_b,_c,_d)=(At(x,z),At(x+8,z),At(x,z+8),At(x+8,z+8));
        }
        public Vector2 Bend(int x,int z)
        {
            float u=(x-_x)/8f,v=(z-_z)/8f;
            return new Vector2(x,z)+_a.Lerp(_b,u).Lerp(_c.Lerp(_d,u),v);
        }
    }
    // The lift of the ground without any ramp. The rest of it does not matter to a cliff.
    private float BareLift(int x,int z,Around8 near)
    {
        var (wx,wz)=near.Bend(x,z);float inland=near.Inland,distance=near.Distance;
        const float wider=Spacing/Pace;
        float gx=(wx*_bz-wz*_bx)*_inverse*wider,gz=(wz*_ax-wx*_az)*_inverse*wider;
        int i=(int)Floor(gx),j=(int)Floor(gz);
        float fx=gx-i,fz=gz-j,u=fx*fx*(3-2*fx),v=fz*fz*(3-2*fz);
        var c=ClimbPatch(i,j);
        float stretch=Mix(Mix(c.StretchA,c.StretchB,u),Mix(c.StretchC,c.StretchD,u),v);
        float rise=Math.Clamp((inland-12)/(218*stretch),0,1),upland=rise*rise*(3-2*rise);
        float mean=Mix(Mix(c.A,c.B,u),Mix(c.C,c.D,u),v),mw=Ease(12,34,mean),gate=Ease(48,66,inland)*Ease(28,40,distance);
        if(gate>0)gate*=Max(near.Broken,mw);
        float slope=.105f*(1-upland)+(Upland-inland*.105f)*6*rise*(1-rise)/(218*stretch);
        float lift=ClimbRelief(x,z,c,fx,fz,gate,slope,mw,out _,out _,out _);
        // With the level top of a summit, as in ClimbLand.
        // Asking for the green may work it out first, and that asks for more ground.
        float smooth=_smooth,top=0,share=0;bool trim=false;
        if(mean>150)share=Green(x,z,out top,out trim);
        _smooth=smooth;
        if(share<=0 && !trim)return lift;
        float swell=4.5f*Noise(x/270f-9,z/270f+21)+1.3f*Noise(x/46f+5,z/46f)+.38f*Noise(x/17f+31,z/17f)+.17f*Noise(x/7.5f,z/7.5f);
        float rest=Mix(inland*.105f,Upland+swell,upland)+mw*Swelling(new(x,z));
        int crown=_levels.Band(top-rest);
        if(trim){float ledge=_levels.Tread(crown-1)+.5f;lift=Min(lift,ledge);_smooth=Min(_smooth,ledge);}
        _smooth=Mix(_smooth,_levels.Tread(crown)+2,share);
        return Mix(lift,top-rest,share);
    }

    private sealed partial class Network
    {
        // One spot on a face half way up: which way is up, where along that the face ends
        // below and above, how much level ground follows, and the lift of the two ledges.
        readonly record struct Station(Vector2 P,Vector2 N,float Foot,float Lip,float Below,float Above,float Low,float High);
        // Shelf runs from station First to station Last of its face, up in that order.
        sealed record Shelf(Vector2[] Line,float[] Lift,int First,int Last,float Grade,float Cut,float Score,Vector2[] Under,Vector2[] Over,float Rock,int On=-1);
        const float Stride=3;const int Far=44;

        readonly ConcurrentDictionary<(int Edge,int Face),(Station?[] All,int Zero)> _faces=new();
        readonly Dictionary<(int Edge,int Face),HashSet<(int,int,float,float)>> _unfit=new();
        readonly Dictionary<(int Edge,int Face),Shelf> _shelves=new();
        readonly Dictionary<Vector2I,List<ShelfPiece>> _pieces=new();
        readonly ConcurrentDictionary<Vector2I,ShelfPiece[]> _flatPieces=new();
        public double Traced;

        public ShelfPiece[] PiecesIn(Vector2I tile)=>_pieces.TryGetValue(tile,out var list)?_flatPieces.GetOrAdd(tile,_=>list.ToArray()):NoPieces;

        // Runs something on this thread that asks for ground while the plan is being made.
        void Asking(Action what)
        {
            var memo=_climbMemo;bool surveying=_surveying;var trying=_trying;
            _climbMemo=null;_surveying=false;_trying=this;
            try{what();}finally{_climbMemo=memo;_surveying=surveying;_trying=trying;}
        }

        // Follows a face both ways from where an edge of the lattice crosses it.
        (Station?[],int) Trace(Ramp r)
        {
            var e=_edges[r.Edge];var levels=_land._levels;
            float a=levels.Tread(_level[e.A]),b=levels.Tread(_level[e.B]),low=levels.Tread(r.Face-1),high=levels.Tread(r.Face),middle=.5f*(low+high);
            var all=new Station?[2*Far+1];
            // Followed no farther than a shelf would need, with room to choose.
            int far=Math.Min(Far,(int)((high-low)/ShelfKinds[0].Grade/Stride)+13);
            var known=new Dictionary<(int,int),(float Lift,float Level)>();var around=new Dictionary<(int,int),Around8>();
            (float Lift,float Level) At(int x,int z)
            {
                if(known.TryGetValue((x,z),out var v))return v;
                if(!around.TryGetValue((x>>3,z>>3),out var near))around[(x>>3,z>>3)]=near=new(_land,x&~7,z&~7);
                float lift=_land.BareLift(x,z,near);
                return known[(x,z)]=(lift,_smooth);
            }
            float Lift(Vector2 p)
            {
                int x=(int)Floor(p.X),z=(int)Floor(p.Y);float u=p.X-x,v=p.Y-z;
                return Mix(Mix(At(x,z).Lift,At(x+1,z).Lift,u),Mix(At(x,z+1).Lift,At(x+1,z+1).Lift,u),v);
            }
            float Near(Vector2 p)=>At((int)Round(p.X),(int)Round(p.Y)).Lift;
            Station? Look(Vector2 p)
            {
                int x=(int)Round(p.X),z=(int)Round(p.Y);
                var up=new Vector2(At(x+3,z).Level-At(x-3,z).Level,At(x,z+3).Level-At(x,z-3).Level);
                if(up.Length()<.05f)return null;
                up=up.Normalized();
                // The middle of the face, near where it was a moment ago.
                float at=1e9f,before=Lift(p-up*8.5f);
                for(float t=-7;t<=8;t+=1.5f)
                {
                    float now=Lift(p+up*t);
                    if(before<middle && now>=middle){float s=t-1.5f*(now-middle)/Max(now-before,.01f);if(Abs(s)<Abs(at))at=s;}
                    before=now;
                }
                if(at>1e8f)return null;
                p+=up*at;
                float Edge(int way,out float room,out float lift)
                {
                    float t=0,last=Lift(p);
                    for(;t<18;t++){float now=Lift(p+up*way*(t+1));if(Abs(now-last)<.42f)break;last=now;}
                    lift=last;float end=t;
                    // Two steps at a time from here on, and to the nearest metre.
                    last=Near(p+up*way*end);
                    for(room=0;room<16;room+=2){float now=Near(p+up*way*(end+room+2));if(Abs(now-last)>1.2f)break;last=now;}
                    return way*end;
                }
                float foot=Edge(-1,out float below,out float under),lip=Edge(1,out float above,out float over);
                if(over-under<.55f*(high-low) || under<low-.4f*(high-low))return null;
                return new Station(p,up,foot,lip,below,above,under,over);
            }
            float share=Unsmooth(Math.Clamp((levels.Break(r.Face)-a)/(b-a),0,1));
            var from=_land.OnGround(_lattice[e.A].Lerp(_lattice[e.B],share));
            all[Far]=Look(from);
            var beside=(_at[r.High]-_at[r.Low]).Normalized();
            // The cliff may have moved, as round the level top of a summit.
            for(float t=-60,was=Near(from-beside*62);all[Far]==null && t<=36;t+=2)
            {
                float now=Near(from+beside*t);
                if(was<middle && now>=middle)all[Far]=Look(from+beside*(t-1));
                was=now;
            }
            // Or a spur or a rounded corner right there hides it.
            for(int n=0;all[Far]==null && n<8;n++)
                all[Far]=Look(from+(n<4?beside:beside.Orthogonal())*((n&1)==0?1:-1)*((n&2)==0?7:14));
            if(all[Far] is {} zero)
                foreach(int way in new[]{1,-1})
                {
                    var last=zero;
                    for(int n=1;n<=far;n++)
                    {
                        if(Look(last.P+last.N.Orthogonal()*way*Stride) is not {} next || next.P.DistanceTo(last.P)>2.6f*Stride || next.N.Dot(last.N)<.3f)break;
                        all[Far+way*n]=next;last=next;
                    }
                }
            return (all,Far);
        }

        readonly ConcurrentDictionary<(int Edge,int Face,int Tier),Shelf[]> _choices=new();
        // Everything that could be cut into one face at one steepness, the best first.
        Shelf[] Choices(Ramp r,int tier)=>_choices.GetOrAdd((r.Edge,r.Face,tier),_=>{
            var (all,zero)=_faces[(r.Edge,r.Face)];
            var found=new List<Shelf>();
            if(all[zero]!=null)
                for(int first=0;first<all.Length;first++)foreach(int way in new[]{1,-1})
                    if(Shape(all,zero,first,way,ShelfKinds[tier].Grade,ShelfKinds[tier].Cut) is {} made)found.Add(made);
            return found.OrderBy(s=>s.Score).ToArray();
        });
        // The plan puts a ledge where the lattice has it. The cliffs beside it wander, so where
        // it is narrow the line that is kept open is moved to the middle between them.
        readonly ConcurrentDictionary<(int,int),Vector2[]> _middles=new();
        Vector2[] Middle(IReadOnlyList<Vector2> line)
        {
            var moved=new Vector2[line.Count];
            Asking(()=>{
                var around=new Dictionary<(int,int),Around8>();
                float Lift(Vector2 p)
                {
                    int x=(int)Round(p.X),z=(int)Round(p.Y);
                    if(!around.TryGetValue((x>>3,z>>3),out var near))around[(x>>3,z>>3)]=near=new(_land,x&~7,z&~7);
                    return _land.BareLift(x,z,near);
                }
                float Smooth(Vector2 p){Lift(p);return _smooth;}
                for(int n=0;n<moved.Length;n++)
                {
                    moved[n]=line[n];
                    var p=_land.OnGround(line[n]);
                    var up=new Vector2(Smooth(p+new Vector2(4,0))-Smooth(p-new Vector2(4,0)),Smooth(p+new Vector2(0,4))-Smooth(p-new Vector2(0,4)));
                    if(up.Length()<.4f)continue; // Broad and level.
                    up=up.Normalized();
                    // Heights across it. The level stretch nearest to the line is the ledge.
                    const int reach=7;Span<bool> level=stackalloc bool[2*reach];
                    float before=Lift(p-up*2*reach);
                    for(int t=0;t<2*reach;t++){float now=Lift(p+up*2*(t+1-reach));level[t]=Abs(now-before)<1.2f;before=now;}
                    int best=-1;for(int t=0;t<2*reach;t++)if(level[t] && (best<0 || Abs(t+.5f-reach)<Abs(best+.5f-reach)))best=t;
                    if(best<0)continue;
                    int lo=best,hi=best;while(lo>0 && level[lo-1])lo--;while(hi+1<2*reach && level[hi+1])hi++;
                    if(lo==0 || hi==2*reach-1)
                    {
                        // Only one side is near. Keep off it.
                        float off=lo>0?Max(0,(2*lo-2*reach)+4.5f):hi<2*reach-1?Min(0,(2*(hi+1)-2*reach)-4.5f):0;
                        if(off!=0)moved[n]=_land.InLattice(p+up*off);
                        continue;
                    }
                    moved[n]=_land.InLattice(p+up*(lo+hi+1-2*reach));
                }
            });
            return moved;
        }
        // All of them at once, on every thread.
        void Foresee(int[] toward,float[] far)
        {
            var some=Enumerable.Range(0,_at.Count).Where(n=>far[n]<1e8f && toward[n]>=0 && !_middles.ContainsKey((n,toward[n]))).ToArray();
            Parallel.For(0,some.Length,q=>{
                int n=some[q],to=toward[n];var link=_next[n].First(l=>l.To==to);
                if(link.I!=int.MaxValue)_middles[(n,to)]=Middle(Course(n,to,link.I,link.J));
            });
        }
        // From one place on a ledge to the next, in lattice units.
        List<Vector2> Course(int n,int to,int i,int j)
        {
            var line=new List<Vector2>{_lattice[n],_lattice[to]};
            if(i==int.MinValue)return line;
            float Tread(int x,int z){Knows(x,z,out float h);return h;}
            line.Clear();Along(Tread(i,j),Tread(i+1,j),Tread(i,j+1),Tread(i+1,j+1),i,j,n,to,line);
            return line;
        }
        readonly Dictionary<int,List<Vector2>> _greens=new();
        // The best stretch of the face for one ramp, given those laid so far.
        Shelf Best(Ramp r)
        {
            _unfit.TryGetValue((r.Edge,r.Face),out var unfit);
            // The green on a summit is worth more than the shortest way up to it.
            if(!_greens.TryGetValue(r.High,out var greens))
            {
                Asking(()=>greens=_land.LikelyGreens(_at[r.High]));
                _greens[r.High]=greens;
            }
            for(int tier=0;tier<ShelfKinds.Length;tier++)
            {
                Shelf best=null;float least=1e9f;
                foreach(var made in Choices(r,tier))
                {
                    if(made.Score>=least)break;
                    if(unfit!=null && unfit.Contains((made.First,Math.Sign(made.Last-made.First),made.Grade,made.Cut)))continue;
                    float score=made.Score+Crowding(r,made.Line);
                    foreach(var g in greens)score+=2*Max(0,GreenHalf+4-made.Line.Min(p=>p.DistanceTo(g)));
                    if(score<least){least=score;best=made;}
                }
                if(best!=null)return best;
            }
            return null;
        }
        // Ways up one after the other are not to make one long stair, nor cut into each other.
        float Crowding(Ramp r,Vector2[] p)
        {
            float cost=0,from=1e9f;int ledge=Area(r.Low);
            foreach(var ((_,other),shelf) in _shelves)
            {
                // Start on the side the last ramp comes from, but not right at it.
                if(shelf.On==ledge)from=Min(from,shelf.Line[^1].DistanceTo(p[0]));
                if(shelf.Line[0].DistanceTo(p[0])>250)continue;
                float gap=1e9f;
                for(int n=0;n<p.Length;n+=2)for(int m=0;m<shelf.Line.Length;m+=2)gap=Min(gap,p[n].DistanceSquaredTo(shelf.Line[m]));
                gap=Sqrt(gap);
                if(gap<(other==r.Face?24:15))return 1e9f;
                if(other==r.Face)continue;
                var (upper,lower)=other<r.Face?(p,shelf.Line):(shelf.Line,p);
                float between=upper[0].DistanceTo(lower[^1]);
                bool on=(lower[^1]-lower[^4]).Normalized().Dot((upper[3]-upper[0]).Normalized())>.5f;
                cost+=Max(0,45-between)*(on?1.6f:.5f);
            }
            return cost+(from<1e8f?.12f*Max(0,from-45):0);
        }
        Shelf Shape(Station?[] all,int zero,int first,int way,float grade,float cut)
        {
            const int lead=2;
            if(first-lead*way<0 || first-lead*way>=all.Length || all[first] is not {} start)return null;
            int last=first;float length=0;
            for(;;)
            {
                int next=last+way;
                if(next<0 || next>=all.Length || all[next] is not {} to)return null;
                length+=all[last].Value.P.DistanceTo(to.P);last=next;
                if(length>=(to.High-start.Low)/grade && length>12)break;
            }
            if(last+lead*way<0 || last+lead*way>=all.Length)return null;
            var end=all[last].Value;
            // One has to get from the ends to where the plan expects the ramp.
            for(int n=Math.Min(first,zero);n<=Math.Max(first,zero);n++)if(all[n] is not {Below:>=5})return null;
            for(int n=Math.Min(last,zero);n<=Math.Max(last,zero);n++)if(all[n] is not {Above:>=5})return null;
            var line=new List<Vector2>();var lift=new List<float>();
            // Where one gets past it on the two ledges.
            var under=new List<Vector2>();var over=new List<Vector2>();
            float gone=0,cost=0;
            for(int n=first-lead*way;n!=last+(lead+1)*way;n+=way)
            {
                if(all[n] is not {} s)return null;
                float bed,off,inner=s.Lip;int step=(n-first)*way,left=(last-n)*way;
                if(step<0)
                {
                    if(s.Below<6)return null;
                    bed=start.Low;off=s.Foot-(-step-1)*4;
                }
                else if(left<0)
                {
                    if(s.Above<2*ShelfHalf+2.5f)return null;
                    bed=end.High;off=s.Lip+ShelfHalf+1+(-left)*1.2f;
                }
                else
                {
                    if(step>0)gone+=s.P.DistanceTo(all[n-way].Value.P);
                    bed=Mix(start.Low,end.High,Even(gone/length));
                    // The outer edge lies where the face is this high anyway, so that it is all cut.
                    float share=Math.Clamp((bed-s.Low)/(s.High-s.Low),0,1);
                    off=Mix(s.Foot,s.Lip,share)+cut*(ShelfHalf+.4f);
                    float top=off+ShelfHalf+ShelfShoulder+Max(0,s.High-bed)/ShelfWall;
                    // Whoever walks the ledge above still gets past.
                    inner=Max(inner,top);
                }
                float above=s.Lip+s.Above-inner;
                if(left>=0)
                {
                    if(above<4 || s.Below<4)return null;
                    cost+=4*Max(0,8-above)+4*Max(0,8-s.Below);
                }
                under.Add(s.P+s.N*(s.Foot-Min(3.4f,.5f*s.Below)));over.Add(s.P+s.N*(inner+Min(left<0?5:3.4f,.5f*above)));
                line.Add(s.P+s.N*off);lift.Add(bed);
            }
            var p=line.ToArray();
            // Round a sharp corner it takes more, and cuts deeper into the rock.
            bool Sharp()
            {
                for(int n=2;n<p.Length;n++)if(Abs((p[n]-p[n-1]).AngleTo(p[n-1]-p[n-2]))>.42f)return true;
                return false;
            }
            for(int turn=0;turn<3 || turn<10 && Sharp();turn++)
            {
                var was=(Vector2[])p.Clone();
                for(int n=1;n+1<p.Length;n++)p[n]=.25f*was[n-1]+.5f*was[n]+.25f*was[n+1];
            }
            // Its length after all that, and how much it winds.
            float whole=0;var far=new float[p.Length];
            for(int n=1;n<p.Length;n++)
            {
                float step=p[n].DistanceTo(p[n-1]);if(step<.7f)return null;
                if(n>lead && n<p.Length-lead)whole+=step;
                far[n]=whole;
                if(n<2)continue;
                float turn=Abs((p[n]-p[n-1]).AngleTo(p[n-1]-p[n-2]));
                if(turn>.55f)return null;
                cost+=9*Max(0,turn-.12f);
            }
            if((end.High-start.Low)/whole>grade+.07f)return null;
            for(int n=0;n<p.Length;n++)lift[n]=Mix(start.Low,end.High,Even(far[n]/whole));
            cost+=.16f*Stride*Math.Abs((first+last)/2-zero);
            return new Shelf(p,lift.ToArray(),first,last,grade,cut,cost,under.ToArray(),over.ToArray(),Math.Sign((all[first+way].Value.P-start.P).Cross(start.N)));
        }

        // Finds a stretch of cliff for every ramp in the plan. Those without one are walked
        // up straight, as before.
        void Shelve()
        {
            var clock=System.Diagnostics.Stopwatch.StartNew();
            var missing=_ramps.Where(r=>!_faces.ContainsKey((r.Edge,r.Face))).ToArray();
            Parallel.For(0,missing.Length,n=>Asking(()=>_faces[(missing[n].Edge,missing[n].Face)]=Trace(missing[n])));
            // Most find room at the gentlest slope.
            Parallel.For(0,missing.Length,n=>{for(int tier=0;tier<ShelfKinds.Length && Choices(missing[n],tier).Length==0;tier++);});
            foreach(var r in _ramps.OrderBy(r=>r.Face).ThenBy(r=>r.Edge))
                if(Best(r) is {} shelf)_shelves[(r.Edge,r.Face)]=shelf with {On=Area(r.High)};
            int id=0;
            foreach(var shelf in _shelves.OrderBy(s=>s.Key).Select(s=>s.Value))
            {
                id++;
                for(int n=1;n<shelf.Line.Length;n++)
                {
                    var (a,b)=(shelf.Line[n-1],shelf.Line[n]);
                    var piece=new ShelfPiece(a,b,shelf.Lift[n-1],shelf.Lift[n],id,shelf.Rock);
                    for(int z=(int)Floor((Min(a.Y,b.Y)-ShelfReach)/32);z<=(int)Floor((Max(a.Y,b.Y)+ShelfReach)/32);z++)
                    for(int x=(int)Floor((Min(a.X,b.X)-ShelfReach)/32);x<=(int)Floor((Max(a.X,b.X)+ShelfReach)/32);x++)
                    {
                        if(!_pieces.TryGetValue(new(x,z),out var list))_pieces[new(x,z)]=list=new();
                        list.Add(piece);
                    }
                }
            }
            Traced+=clock.Elapsed.TotalMilliseconds;
        }
        void Unshelve(){_shelves.Clear();_pieces.Clear();_flatPieces.Clear();}

        // From the ends of a shelf along the ledges to where the plan has the ramp.
        IEnumerable<(Vector2[] Line,bool Upper)> Leads(Ramp r)
        {
            if(!_shelves.TryGetValue((r.Edge,r.Face),out var shelf))yield break;
            var (all,zero)=_faces[(r.Edge,r.Face)];
            foreach(bool upper in new[]{false,true})
            {
                int from=upper?shelf.Last:shelf.First,other=upper?shelf.First:shelf.Last,step=Math.Sign(zero-from);
                // All along it, to the end nearer the plan's place, and on from there.
                var pass=upper?shelf.Over:shelf.Under;
                yield return (pass,upper);
                var line=new List<Vector2>{upper?shelf.Line[^1]:shelf.Line[0],upper?pass[^2]:pass[1]};
                bool inside=(zero-shelf.First)*(zero-shelf.Last)<=0,far=!inside && Math.Abs(zero-other)<Math.Abs(zero-from);
                if(inside){yield return (line.ToArray(),upper);line.Clear();line.Add(pass[Math.Abs(zero-shelf.First)+2]);}
                else
                {
                    if(far){yield return (line.ToArray(),upper);line.Clear();from=other;}
                    for(int n=from;n!=zero;n+=step)if(all[n] is {} s)line.Add(s.P+s.N*(upper?s.Lip+Min(5,.5f*s.Above):s.Foot-Min(5,.5f*s.Below)));
                    if(all[zero] is {} z)line.Add(z.P+z.N*(upper?z.Lip+Min(5,.5f*z.Above):z.Foot-Min(5,.5f*z.Below)));
                }
                line.Add(_land.OnGround(_lattice[upper?r.High:r.Low]));
                yield return (line.ToArray(),upper);
            }
        }
    }

    // A point of the ground in lattice units, the other way round from OnGround.
    private Vector2 InLattice(Vector2 at)
    {
        const float wider=Spacing/Pace;
        Bend(at.X,at.Y,out var wx,out var wz);
        return new((wx*_bz-wz*_bx)*_inverse*wider+Wander*Noise(at.X/33+71,at.Y/33),(wz*_ax-wx*_az)*_inverse*wider+Wander*Noise(at.X/33,at.Y/33-37));
    }
    internal IEnumerable<Vector2[]> ShelfLines=>NetworkOf(default).ShelfLines;
    private sealed partial class Network
    {
        public IEnumerable<Vector2[]> ShelfLines=>_shelves.Values.Select(s=>s.Line);
        public string ShelfReport()
        {
            var text=new System.Text.StringBuilder();
            var all=_ramps.Select(r=>(r,s:_shelves.GetValueOrDefault((r.Edge,r.Face)))).ToArray();
            var with=all.Where(a=>a.s!=null).ToArray();
            text.AppendLine($"{with.Length} of {all.Length} ramps run along the cliff, {all.Length-with.Length} stick out; following the cliffs took {Traced:0} ms");
            foreach(var (g,c) in ShelfKinds)text.AppendLine($"  average slope {g:0.00}, {(c>0?"all cut":"half cut, half banked")}: {with.Count(a=>a.s.Grade==g && a.s.Cut==c)}");
            float Length(Vector2[] l)=>Enumerable.Range(1,l.Length-1).Sum(n=>l[n].DistanceTo(l[n-1]));
            text.AppendLine($"  length, m: {Spread(with.Select(a=>Length(a.s.Line)))}");
            // Stairs: the next foot close to a top and going on the same way.
            var near=new List<float>();int stairs=0;
            foreach(var a in with)
            {
                float least=1e9f;bool on=false;
                foreach(var b in with.Where(b=>b.r.Face==a.r.Face+1 && Area(b.r.Low)==Area(a.r.High)))
                {
                    float d=b.s.Line[0].DistanceTo(a.s.Line[^1]);if(d>=least)continue;
                    least=d;on=(a.s.Line[^1]-a.s.Line[^4]).Normalized().Dot((b.s.Line[3]-b.s.Line[0]).Normalized())>.7f;
                }
                if(least<1e8f){near.Add(least);if(least<30 && on)stairs++;}
            }
            text.AppendLine($"  straight line from a top to the next foot on the same ledge, m: {Spread(near)}; {stairs} within 30 m and going on the same way");
            foreach(var a in all.Where(a=>a.s==null))
            {
                var (st,zero)=_faces.GetValueOrDefault((a.r.Edge,a.r.Face));
                int left=0,right=0;if(st!=null){while(zero-left-1>=0 && st[zero-left-1]!=null)left++;while(zero+right+1<st.Length && st[zero+right+1]!=null)right++;}
                text.AppendLine($"  sticks out: {a.r.Low}-{a.r.High} ({_at[a.r.Low].X:0},{_at[a.r.Low].Y:0})-({_at[a.r.High].X:0},{_at[a.r.High].Y:0}) face {a.r.Face} levels {_land._levels.Tread(a.r.Face-1):0}-{_land._levels.Tread(a.r.Face):0} area above {_size[Area(a.r.High)]:0} m2, cliff followed {left*Stride:0}+{right*Stride:0} m{(st==null || st[zero]==null?", no face found":"")}");
            }
            return text.ToString().TrimEnd();
        }
    }
}
