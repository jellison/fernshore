using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static System.MathF;

public partial class Coast
{
    /// <summary>How high every corner of the lattice stands on one land.</summary>
    internal sealed class Heights
    {
        // The most that neighboring corners may differ. Low ground may have gaps between
        // its faces, and with this even those stay below a slope of .4. High ground has
        // none, so there it only has to leave room for a ledge between two faces. The foot
        // of a small mountain rises faster than low ground does elsewhere. Much more than
        // this would leave ledges on it that are too narrow for a ramp.
        const float MostRise=22,FootRise=33,SteepRise=66,Highland=30;
        // Corners this far beyond the land still shape it.
        const int Beyond=3;

        // Only while this is made. The heights outlive their world, see _recentLands.
        Coast _coast;
        readonly int _left,_top,_side;
        readonly Coastal[] _coasts;
        readonly float[] _stretch,_height,_sheer;
        readonly bool[] _hard; // corners of a mountain that has to try harder
        readonly Cell[] _cells;
        /// <summary>The mountains of this land, each with its top.</summary>
        internal readonly Mountain[] Mountains=Array.Empty<Mountain>();
        /// <summary>Where the mountains are, or null in a world without any.</summary>
        internal readonly Extent Extent;

        public Heights(Coast coast,Vector2I land)
        {
            _coast=coast;
            var middle=coast.Middle(land.X,land.Y);
            int half=(int)(Farthest/(Spacing*SkewSin))+Beyond,full=2*(half+2)+1;
            _side=2*half;
            _left=(int)Round((middle.X*coast._bz-middle.Y*coast._bx)*coast._inverse)-half;
            _top=(int)Round((middle.Y*coast._ax-middle.X*coast._az)*coast._inverse)-half;

            // Two more corners all round, because the stretch looks that far.
            var coasts=new Coastal[full*full];
            for(int n=0;n<coasts.Length;n++)coasts[n]=coast.CoastBeside(_left-2+n%full,_top-2+n/full);
            int side=Row;
            _coasts=new Coastal[side*side];_stretch=new float[side*side];_height=new float[side*side];
            _sheer=new float[side*side];_hard=new bool[side*side];
            for(int n=0;n<_height.Length;n++)
            {
                int i=n%side,j=n/side;
                _coasts[n]=coasts[(j+2)*full+i+2];
                _stretch[n]=Stretch(coasts,full,i+2,j+2);
            }
            _cells=new Cell[_side*_side];
            if(!coast.HasMountains){Raise();_coast=null;return;}
            Extent=new(coast,land);
            // A mountain without a top worth the name tries harder. If no mountain of a land
            // has one, some of the woodland beside it joins in. What still has none turns back
            // into woodland, unless this world has no woodland. That can only shrink the
            // others, so it ends.
            bool Low(int area)=>Mountains[area-1].Height<LowestTop;
            do
            {
                do{Raise();Mountains=Array.Empty<Mountain>();Mountains=Tops();}while(Extent.Push(Low));
            }
            while(coast.Weights.GetValueOrDefault(Biome.Woodland)>0 &&
                (Mountains.All(m=>m.Height<LowestTop) && Extent.Extend() || Extent.Lower(Low)));
            Mountains=Mountains.Where(m=>m.Height>0).ToArray();
            Extent.Settle();
            _coast=null;
        }
        int Row=>_side+1;
        internal Cell CellAt(int i,int j)=>_cells[(j-_top)*_side+i-_left];

        void Raise()
        {
            for(int n=0;n<_height.Length;n++)
            {
                var at=_coasts[n];
                float effort=Extent?.EffortAt(at.X,at.Z)??1;
                float mass=Extent==null?0:_coast.Mass(at.X,at.Z,Extent.Inside(at.X,at.Z),effort)*Ease(.7f,1,(at.Inland-Shore)/(218*_stretch[n]));
                _hard[n]=effort>1 && mass>0;
                _height[n]=_coast.Tread(_coast.Wish(_left+n%Row,_top+n/Row,at,_stretch[n],mass));
            }
            if(Extent!=null)Blunt(true);
            Limit();
            if(Extent!=null){Blunt(false);Sheer();}
            for(int n=0;n<_cells.Length;n++)_cells[n]=CellFrom(n%_side,n/_side);
        }
        Cell CellFrom(int i,int j)
        {
            Corner At(int i,int j){int n=j*Row+i;return new(_height[n],_coasts[n].Climb,_stretch[n],_sheer[n]);}
            return new(At(i,j),At(i+1,j),At(i,j+1),At(i+1,j+1),_coast.Saddles(_height,Row,i,j));
        }

        // Each corner stands as high as it would like, but no higher than the slopes
        // around it can take it there. Works upward from the lowest.
        void Limit()
        {
            int side=Row;
            var open=new PriorityQueue<int,(float,int)>();
            for(int n=0;n<_height.Length;n++)open.Enqueue(n,(_height[n],n));
            while(open.TryDequeue(out int n,out var at))
            {
                if(at.Item1>_height[n])continue;
                for(int d=0;d<4;d++)
                {
                    int i=n%side+(d==0?1:d==1?-1:0),j=n/side+(d==2?1:d==3?-1:0),to=j*side+i;
                    if(i<0 || j<0 || i>=side || j>=side)continue;
                    float most=_coast.LedgeBelow(_height[n]+(_height[n]>=Highland?SteepRise:_hard[to]?FootRise:MostRise));
                    if(_height[to]<=most)continue;
                    _height[to]=most;open.Enqueue(to,(most,to));
                }
            }
        }

        // Marks the corners round every rise that low ground could not have elsewhere.
        void Sheer()
        {
            Array.Clear(_sheer);
            for(int n=0;n<_height.Length;n++)foreach(int by in new[]{1,Row})
            {
                int to=n+by;
                if(to>=_height.Length || by==1 && to%Row==0 || Min(_height[n],_height[to])>=Highland || Abs(_height[n]-_height[to])<=MostRise+.1f)continue;
                foreach(int m in new[]{n,to})for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++)
                    if(m+j*Row+i is >=0 and int q && q<_sheer.Length)_sheer[q]=1;
            }
        }

        // No needles and no pits. A corner of high ground lies one level at most above the
        // third highest of those around it, and one below the third lowest. The ledges round
        // it are then wide enough for a ramp. A small mountain needs that down to its foot,
        // where low ground elsewhere has gaps between its faces.
        void Blunt(bool pits)
        {
            Span<float> around=stackalloc float[8];
            for(bool again=true;again;)
            {
                again=false;
                for(int j=1;j+1<Row;j++)for(int i=1;i+1<Row;i++)
                {
                    int n=j*Row+i,m=0;
                    for(int b=-1;b<=1;b++)for(int a=-1;a<=1;a++)if(a!=0 || b!=0)around[m++]=_height[n+b*Row+a];
                    around.Sort();
                    float third=around[pits?2:5];
                    if((pits?third:_height[n])<=(_hard[n]?0:Highland))continue;
                    float most=pits?_coast.Tread(_coast.FaceAt(third-.02f)-1):_coast.Tread(_coast.FaceAt(third));
                    if(pits?_height[n]>=most:_height[n]<=most)continue;
                    _height[n]=most;again=true;
                }
            }
        }

        // One top for every mountain. Its highest corner is brought down level by level
        // until there is a green on it.
        Mountain[] Tops()
        {
            // One that no corner stands on is as low as can be.
            var made=new Mountain[Extent.Count];
            var all=Enumerable.Range(0,_height.Length).ToLookup(n=>Extent.AreaAt(_coasts[n].X,_coasts[n].Z));
            for(int area=1;area<=made.Length;area++)
            {
                var corners=all[area].ToArray();
                var ground=corners.ToDictionary(n=>n,Ground);
                while(corners.Length>0)
                {
                    int top=ground.MaxBy(p=>(p.Value,p.Key)).Key;
                    if(_height[top]<=_coast.Tread(HighestLow))break;
                    if(GreenBy(new(_coasts[top].X,_coasts[top].Z),ground[top]) is {} green)
                    {
                        made[area-1]=new(new(green.X,green.Z),green.Y);
                        break;
                    }
                    _height[top]=_coast.Tread(_coast.FaceAt(_height[top]-.02f)-1);
                    ground[top]=Ground(top);
                    // Its neighbors are no higher than it was, so they can stay as they are.
                    int i=top%Row,j=top/Row;
                    for(int b=Math.Max(0,j-2);b<=Math.Min(_side-1,j+1);b++)for(int a=Math.Max(0,i-2);a<=Math.Min(_side-1,i+1);a++)
                        _cells[b*_side+a]=CellFrom(a,b);
                }
            }
            return made;
        }
        // How high the ledge of a corner lies. The corner itself may be in the face below.
        float Ground(int n)
        {
            var (x,z,inland,_)=_coasts[n];
            var spot=_coast.SpotAt((int)x,(int)z,inland,_coast.Landing.DistanceTo(new(x,z)),this);
            return spot.Rest+spot.Share*_height[n];
        }

        // The spot near a corner with the most level ground around it, or null if a camp
        // would not fit on any.
        Vector3? GreenBy(Vector2 corner,float top)
        {
            const int step=3,half=25,side=2*half+1,near=14;
            const float need=GreenHalf+6,enough=36;
            var h=new float[side*side];
            for(int n=0;n<h.Length;n++)h[n]=_coast.BareLand((int)corner.X+(n%side-half)*step,(int)corner.Y+(n/side-half)*step,this);
            var off=new List<(int X,int Z)>();
            for(int j=0;j<side;j++)for(int i=0;i<side;i++)
            {
                int n=j*side+i;
                // Where it falls away, or stands on another level.
                if(Abs(h[n]-top)>GreenShift || i+1<side && Abs(h[n+1]-h[n])>.4f*step || j+1<side && Abs(h[n+side]-h[n])>.4f*step)off.Add((i,j));
            }
            float best=0;
            Vector3? found=null;
            for(int j=half-near;j<=half+near;j++)for(int i=half-near;i<=half+near;i++)
            {
                int room=int.MaxValue;
                foreach(var (x,z) in off)room=Math.Min(room,(x-i)*(x-i)+(z-j)*(z-j));
                float clear=Min(enough,Sqrt(room)*step);
                float score=clear-.1f*step*Sqrt((i-half)*(i-half)+(j-half)*(j-half));
                if(clear<need || score<=best)continue;
                best=score;
                found=new((int)corner.X+(i-half)*step,h[j*side+i],(int)corner.Y+(j-half)*step);
            }
            return found;
        }

        // The coastal field is no distance in metres and climbs up to four times as
        // fast in places. Stretch whatever follows it by about this much there, so
        // that the ground needs the same room to rise as on any other coast. It
        // follows the fastest climb nearby, but changes slowly, or it would tilt the
        // ground by itself.
        static float Stretch(Coastal[] coasts,int full,int i,int j)
        {
            Span<float> peak=stackalloc float[9];
            for(int q=-2;q<=2;q++)for(int p=-2;p<=2;p++)
            {
                float climb=coasts[(j+q)*full+i+p].Climb;
                for(int n=0;n<9;n++)
                    if(Math.Abs(n%3-1-p)<=1 && Math.Abs(n/3-1-q)<=1)peak[n]=Max(peak[n],climb);
            }
            float sum=0;
            foreach(float climb in peak)sum+=climb;
            return Max(1,sum/(9*Usual));
        }
    }

    private Coastal CoastBeside(int i,int j)
    {
        float px=i*_ax+j*_bx,pz=i*_az+j*_bz,x=px,z=pz;
        for(int n=0;n<4;n++){Warp(x,z,out var wx,out var wz);x+=px-wx;z+=pz-wz;}
        int X=(int)x,Z=(int)z;
        float sx=CoastalField(X+24,Z)-CoastalField(X-24,Z),sz=CoastalField(X,Z+24)-CoastalField(X,Z-24);
        return new(x,z,CoastalField(X,Z),Sqrt(sx*sx+sz*sz)/48);
    }

    // The level a corner would stand on by itself. Mass is how much higher a mountain
    // would like it to be, and zero elsewhere.
    private int Wish(int i,int j,Coastal at,float stretch,float mass)
    {
        var (x,z,inland,climb)=at;
        float h=Hash(i+4177,j-2953);
        h*=1.5f-.5f*h*h;
        float v=h*Amplitude*Mix(.35f,1,Broken(x,z));
        float dx=x-Landing.X,dz=z-Landing.Y;
        v*=Ease(30,130,inland/Max(1,climb))*Ease(20,70,Sqrt(dx*dx+dz*dz));
        float low=Min(0,4.5f-Upland*Ease(Shore,Shore+218*stretch,inland))-.45f*Step;
        v=Max(v*(1-.3f*Ease(0,120,mass))+mass,low);
        float best=1e9f;
        int k=FaceAt(v),level=k;
        for(int q=k-2;q<=k+2;q++)
        {
            float y=Tread(q);
            if((Abs(y)<=Amplitude || v>Amplitude) && y>=low && Abs(y-v)<Abs(best-v)){best=y;level=q;}
        }
        return level;
    }
    // The highest ledge no higher than this. Rounding must not cost a level.
    private float LedgeBelow(float y)
    {
        int k=FaceAt(y+.02f);
        while(Tread(k)>y+.02f)k--;
        return Tread(k);
    }

    // The saddles in and around a cell that lie half way up a face.
    private Saddle[] Saddles(float[] height,int side,int i,int j)
    {
        List<Saddle> found=null;
        for(int q=-1;q<=1;q++)for(int p=-1;p<=1;p++)
        {
            int n=(j+q)*side+i+p;
            if(i+p<0 || j+q<0 || i+p+1>=side || j+q+1>=side)continue;
            float a=height[n],b=height[n+1],c=height[n+side],d=height[n+side+1],twist=a+d-b-c;
            if(Abs(twist)<.5f)continue;
            float u=(a-c)/twist,v=(a-b)/twist;
            if(u<=0 || u>=1 || v<=0 || v>=1)continue;
            float level=a+(b-a)*u;
            int k=FaceAt(level);
            if(Abs(level-Break(k))>.42f*(Tread(k)-Tread(k-1)))continue;
            (found??=new()).Add(new(k,level,p+Unsmooth(u),q+Unsmooth(v)));
        }
        return found?.ToArray() ?? Array.Empty<Saddle>();
    }
    // The other way round from t*t*(3-2*t).
    private static float Unsmooth(float t)=>.5f-Steady.Sin(Steady.Asin(1-2*t)/3);
}
