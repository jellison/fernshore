using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using static System.MathF;

// How mountains rise. They are the same lattice, faces and ramps as everywhere else.
// Only the height that a corner would like to have differs, and it grows with the
// distance from the shore and from the border of the mountains. At the border it is
// zero, so there the ground is woodland ground.
public partial class Coast
{
    /// <summary>One mountain of a land, with the middle and height of the green on its top.</summary>
    internal readonly record struct Mountain(Vector2 Green,float Height);
    // Every top has a level square this wide, and a green that it fits on.
    internal const float GreenSide=30;
    private const float GreenHalf=22;
    // How far the edge of a green blends into the ledge, and the most that the ground moves.
    private const float GreenRim=12,GreenShift=3;
    // How much harder a mountain tries that would come out too low, and where it then
    // grows broad.
    private static readonly float[] Efforts={1,1.4f,1.9f};
    private const float Modest=150;
    // A mountain with a lower top than this turns back into woodland.
    internal const float LowestTop=100;

    private float Swell(float x,float z)=>.62f*Noise(x,z)+.38f*Noise(.8f*x-.6f*z+17.3f,.6f*x+.8f*z-9.1f);

    // How much higher than woodland a corner would like to stand, given its distance to
    // the foot of the mountain. What it gets is limited by its neighbors. An effort above
    // one makes the most of a small mountain. It rises faster, to a broad top that has room
    // for a green.
    private float Mass(float x,float z,float inside,float effort)
    {
        if(inside<=0)return 0;
        // Spurs reach out from the mountain and broad valleys run into it.
        float reach=Ease(0,160,inside);
        float at=inside+reach*(110*Swell(x/430+2,z/430)+42*Swell(x/180,z/180+5));
        if(at<=0)return 0;
        float wx=x+70*Swell(x/420+4,z/420-9),wz=z+70*Swell(x/420-31,z/420+6);
        float valley=1-Ease(.05f,.42f,Abs(Swell(wx/560+3,wz/560-5)));
        float rise=.62f*at*(1-.42f*valley*Ease(120,380,inside));
        rise*=effort;
        // Very large ones grow broad rather than ever higher.
        float broad=effort>1?Modest:360;
        if(rise>broad)rise=broad+.3f*(rise-broad);
        // Slopes ease off into broad benches and steepen between them. The benches lie at
        // other heights on every side, or the faces would run round the mountain like steps.
        float bench=34*(1+.4f*Swell(x/700-6,z/700+3));
        return Max(0,rise+bench*Steady.Sin(rise/220*Tau+9*Swell(x/600,z/600+8))*Ease(20,70,rise));
    }

    // Smooths the ground where a camp fits. All of it lies on one ledge and hardly moves.
    private static float Level(in Mountain top,int x,int z,float height)
    {
        float dx=x-top.Green.X,dz=z-top.Green.Y,far=dx*dx+dz*dz;
        if(far>=(GreenHalf+GreenRim)*(GreenHalf+GreenRim))return height;
        float off=Math.Clamp(height-top.Height,-GreenShift,GreenShift);
        return height-.85f*off*(1-Ease(GreenHalf,GreenHalf+GreenRim,Sqrt(far)));
    }

    /// <summary>
    /// The mountains of one land on a coarse grid: which hang together, how far every
    /// place is from the shore and from other biomes, and which are none after all.
    /// </summary>
    internal sealed class Extent
    {
        const int Step=24,Side=2*Farthest/Step+2;
        // The land rises by itself this far from the shore, and leaves no room for more.
        const float Beach=160,Foot=30;
        readonly int _left,_top;
        readonly Vector2 _start;
        readonly ushort[] _piece=new ushort[Side*Side]; // which dry piece of the land, or zero
        // Biome cells that hold no mountain on one of the pieces.
        readonly HashSet<(int Piece,Vector2I Cell)> _lowered=new();
        // A biome cell that became mountain on one of the pieces, because the mountain beside
        // it was too small, and those that could.
        (int Piece,Vector2I Cell)? _joined;
        Queue<(int,Vector2I)> _offers;
        // How often the cells of a mountain had to try again.
        readonly Dictionary<(int,Vector2I),int> _tries=new();
        // Only needed until the heights are settled.
        byte[] _kind=new byte[Side*Side]; // sea, other land, mountain
        Vector2I[] _cell=new Vector2I[Side*Side];
        int[] _area=new int[Side*Side];
        float[] _inside=new float[Side*Side];
        List<HashSet<(int,Vector2I)>> _parts=new();

        public Extent(Coast coast,Vector2I land)
        {
            var low=coast.Bounds(land).Position;
            _left=low.X;_top=low.Y;_start=coast.Landing;
            for(int n=0;n<_kind.Length;n++)
            {
                int x=_left+n%Side*Step,z=_top+n/Side*Step;
                if(coast.CoastalField(x,z,out var at)<=0 || at!=land)continue;
                _kind[n]=(byte)(coast.LandBiome(x+coast._origin.X,z+coast._origin.Y,null,0,out _,out _cell[n])==Biome.Mountains?2:1);
            }
            Join(1,(n,piece)=>_piece[n]=(ushort)piece);
            Measure();
        }

        // Has small mountains rise faster. False if none of them can.
        internal bool Push(Func<int,bool> small)
        {
            bool any=false;
            for(int a=1;a<_parts.Count;a++)
            {
                if(!small(a) || Tries(a)+1>=Efforts.Length)continue;
                int next=Tries(a)+1;
                foreach(var part in _parts[a])_tries[part]=next;
                any=true;
            }
            return any;
        }
        int Tries(int area)
        {
            int most=0;
            foreach(var part in _parts[area])most=Math.Max(most,_tries.GetValueOrDefault(part));
            return most;
        }
        internal float EffortAt(float x,float z)=>AreaAt(x,z) is >0 and int area?Efforts[Tries(area)]:1;

        // Has one more cell of woodland join the mountains, in place of the last one tried.
        // False if none is left to try. Only a land that was given some mountain gets more,
        // or the shares would no longer follow the weights, and it keeps enough woodland.
        internal bool Extend()
        {
            _offers??=Offers();
            if(_joined is {} last)
            {
                for(int n=0;n<_kind.Length;n++)if(_kind[n]==2 && (_piece[n],_cell[n])==last)_kind[n]=1;
                _joined=null;
            }
            else if(_offers.Count==0)return false;
            if(_offers.TryDequeue(out var next))
            {
                _joined=next;
                for(int n=0;n<_kind.Length;n++)if(_kind[n]==1 && (_piece[n],_cell[n])==next)_kind[n]=2;
            }
            _tries.Clear();
            Measure();
            return true;
        }
        Queue<(int,Vector2I)> Offers()
        {
            const float given=.05f,kept=.25f;
            const int around=WoodsAroundStart+2*Step;
            int land=0,high=0;
            var size=new Dictionary<(int,Vector2I),int>();
            var beside=new HashSet<(int,Vector2I)>();
            for(int n=0;n<_kind.Length;n++)
            {
                if(_kind[n]==0)continue;
                land++;
                if(_kind[n]==2){high++;continue;}
                var part=((int)_piece[n],_cell[n]);
                size[part]=size.GetValueOrDefault(part)+1;
                if(_lowered.Contains(part))continue;
                if(_kind[n-1]==2 || _kind[n+1]==2 || _kind[n-Side]==2 || _kind[n+Side]==2)beside.Add(part);
            }
            if(high<given*land)return new();
            for(int n=0;n<_kind.Length;n++)
                if(_start.DistanceSquaredTo(new(_left+n%Side*Step,_top+n/Side*Step))<around*around)beside.Remove((_piece[n],_cell[n]));
            return new(beside.Where(p=>land-high-size[p]>=kept*land).OrderBy(p=>size[p]).ThenBy(p=>(p.Item1,p.Item2.X,p.Item2.Y)));
        }

        // Turns small mountains back into woodland. True if there were any left to turn.
        internal bool Lower(Func<int,bool> small)
        {
            int before=_lowered.Count;
            for(int a=1;a<_parts.Count;a++)if(small(a))_lowered.UnionWith(_parts[a]);
            if(_lowered.Count==before)return false;
            for(int n=0;n<_kind.Length;n++)if(_kind[n]==2 && _lowered.Contains((_piece[n],_cell[n])))_kind[n]=1;
            Measure();
            return true;
        }
        internal void Settle(){_offers=null;_kind=null;_cell=null;_area=null;_inside=null;_parts=null;}
        // What a biome cell is on one piece of this land after all.
        internal Biome Final(int piece,Vector2I cell,Biome drawn)
        {
            if(_joined is {} joined && joined.Cell==cell && joined.Piece==piece)drawn=Biome.Mountains;
            return drawn==Biome.Mountains && _lowered.Count>0 && _lowered.Contains((piece,cell))?Biome.Woodland:drawn;
        }
        internal int Turned=>_lowered.Count;

        /// <summary>How many mountains there are, numbered from one.</summary>
        internal int Count=>_parts.Count-1;

        void Measure()
        {
            var sea=Far(1);var border=Far(2);
            for(int n=0;n<_inside.Length;n++)_inside[n]=Min(sea[n]-Beach,border[n]-Foot);
            Array.Clear(_area);
            // Where a bay cuts a cell in two, both sides are one mountain. The biome map
            // could not turn just one of them back.
            var same=new Dictionary<(int,Vector2I),int>();
            var root=new List<int>{0};
            int Root(int a){while(root[a]!=a)a=root[a];return a;}
            Join(2,(n,area)=>{
                if(area==root.Count)root.Add(area);
                _area[n]=area;
                var part=((int)_piece[n],_cell[n]);
                if(!same.TryAdd(part,area) && Root(same[part]) is int other && other!=Root(area))root[Math.Max(other,Root(area))]=Math.Min(other,Root(area));
            });
            var number=new int[root.Count];
            _parts=new(){null};
            for(int a=1;a<root.Count;a++)
            {
                if(Root(a)==a){_parts.Add(new());number[a]=_parts.Count-1;}
                else number[a]=number[Root(a)];
            }
            for(int n=0;n<_area.Length;n++)if(_area[n]!=0)_area[n]=number[_area[n]];
            foreach(var (part,area) in same)_parts[number[area]].Add(part);
        }
        // Numbers what hangs together, from one. The rim of the grid is always sea.
        void Join(int kind,Action<int,int> found)
        {
            var seen=new bool[_kind.Length];
            var open=new Stack<int>();
            int count=0;
            for(int n=0;n<_kind.Length;n++)
            {
                if(_kind[n]<kind || seen[n])continue;
                count++;
                seen[n]=true;open.Push(n);
                while(open.TryPop(out int m))
                {
                    found(m,count);
                    foreach(int to in new[]{m-1,m+1,m-Side,m+Side})
                        if(_kind[to]>=kind && !seen[to]){seen[to]=true;open.Push(to);}
                }
            }
        }
        // How far it is to the nearest place of a lower kind, in metres. Steps along the
        // sides, the diagonals and the knight's moves miss by two percent at most.
        float[] Far(int kind)
        {
            var far=new int[Side*Side];
            for(int n=0;n<far.Length;n++)far[n]=_kind[n]>=kind?1<<20:0;
            Span<(int By,int Cost)> back=stackalloc (int,int)[]{(-1,5),(-Side,5),(-Side-1,7),(-Side+1,7),(-Side-2,11),(-Side+2,11),(-2*Side-1,11),(-2*Side+1,11)};
            for(int way=1;way>=-1;way-=2)
            for(int m=2*Side+2;m<far.Length-2*Side-2;m++)
            {
                int n=way>0?m:far.Length-1-m;
                foreach(var (by,cost) in back)far[n]=Math.Min(far[n],far[n+way*by]+cost);
            }
            var metres=new float[far.Length];
            for(int n=0;n<far.Length;n++)metres[n]=far[n]*(Step/5f);
            return metres;
        }

        int Near(float x,float z)
        {
            int i=(int)Floor((x-_left)/Step+.5f),j=(int)Floor((z-_top)/Step+.5f);
            return i<0 || j<0 || i>=Side || j>=Side?-1:j*Side+i;
        }
        // The mountain that a place belongs to, or zero.
        internal int AreaAt(float x,float z)=>Near(x,z) is >=0 and int n?_area[n]:0;
        // The dry piece a place belongs to. A rock in the sea belongs to the one beside
        // it, or to none.
        internal int PieceAt(float x,float z)
        {
            int n=Near(x,z);
            if(n<0)return 0;
            if(_piece[n]!=0)return _piece[n];
            int i=n%Side,j=n/Side,best=0;
            float least=float.PositiveInfinity;
            for(int b=Math.Max(0,j-2);b<=Math.Min(Side-1,j+2);b++)for(int a=Math.Max(0,i-2);a<=Math.Min(Side-1,i+2);a++)
            {
                if(_piece[b*Side+a]==0)continue;
                float dx=x-_left-a*Step,dz=z-_top-b*Step,d=dx*dx+dz*dz;
                if(d<least){least=d;best=_piece[b*Side+a];}
            }
            return best;
        }
        // How far it is to the foot of the mountain, negative outside.
        internal float Inside(float x,float z)
        {
            float u=(x-_left)/Step,v=(z-_top)/Step;
            int i=(int)Floor(u),j=(int)Floor(v),n=j*Side+i;
            if(i<0 || j<0 || i+1>=Side || j+1>=Side)return -Beach;
            u-=i;v-=j;
            return Mix(Mix(_inside[n],_inside[n+1],u),Mix(_inside[n+Side],_inside[n+Side+1],u),v);
        }
    }
}
