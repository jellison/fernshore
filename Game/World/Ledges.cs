using Godot;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using static System.MathF;

public partial class Coast
{
    /// <summary>
    /// The ground of one land, metre by metre, and the areas it falls into. An area
    /// is whatever a loaded animal can reach from one spot without climbing a face.
    /// Only the planner needs this, and only until the plan is made.
    /// </summary>
    private sealed class Ledges
    {
        // A square of three metres holds an animal 2.32 m wide however it turns.
        const int Block=4;
        // One can wade this deep.
        const float Wade=-.45f;

        internal readonly int Left,Top,Wide,Deep;
        internal readonly float[] Height;   // of the low corner of each square metre
        readonly byte[] _shut;              // squares too steep or too deep to stand on
        internal int[] Area;                // of an animal in the middle of a square, or zero
        internal float[] Size=Array.Empty<float>(); // of each area in square metres
        internal int[] Piece=Array.Empty<int>();    // the dry piece of land each area is on
        internal readonly Mountain[] Mountains;
        readonly Bare[] _spots;             // the ground before any face is cut, at every block
        readonly Coast _coast;
        readonly ParallelOptions _workers;

        // What is needed of a Spot, without its cell. There are a million of these. Inland is
        // false where the ground is only shore.
        readonly record struct Bare(float Rest,float Share,float Level,float Gate,float Away,bool Inland);

        public Ledges(Coast coast,Vector2I land,Heights heights,ParallelOptions workers,Maps maps)
        {
            _coast=coast;
            _workers=workers;
            Mountains=heights.Mountains;
            var all=coast.Bounds(land);
            int across=all.Size.X/Block+1;
            // Where there is any land at all, looking every few metres.
            var inland=maps.Take<float>(across*across);
            Each(across,j=>{
                for(int i=0;i<across;i++)
                {
                    float field=coast.CoastalField(all.Position.X+i*Block,all.Position.Y+j*Block,out var at);
                    inland[j*across+i]=at==land?field:-100;
                }
            });
            int west=across,north=across,east=0,south=0;
            // The field climbs by four per metre at most.
            const float near=-5*Block;
            for(int n=0;n<across*across;n++)
            {
                if(inland[n]<=near)continue;
                west=Math.Min(west,n%across-1);east=Math.Max(east,n%across+1);
                north=Math.Min(north,n/across-1);south=Math.Max(south,n/across+1);
            }
            west=Math.Max(0,west);north=Math.Max(0,north);
            int wide=Math.Min(east,across-1)-west,deep=Math.Min(south,across-1)-north;
            Left=all.Position.X+west*Block;Top=all.Position.Y+north*Block;Wide=wide*Block;Deep=deep*Block;
            Height=maps.Take<float>(Wide*Deep);_shut=maps.Take<byte>(Wide*Deep);Area=maps.Take<int>(Wide*Deep);

            _spots=maps.Take<Bare>((wide+1)*(deep+1));
            var corners=maps.Take<float>((wide+1)*(deep+1));
            float Field(int i,int j)=>inland[(north+j)*across+west+i];
            Each(deep+1,j=>{
                for(int i=0;i<=wide;i++)
                {
                    float field=Field(i,j);
                    if(field<=near)continue;
                    corners[j*(wide+1)+i]=coast.BareLand(Left+i*Block,Top+j*Block,field,heights,out var at);
                    _spots[j*(wide+1)+i]=new(at.Rest,at.Share,at.Level,at.Gate,at.Away,at.Cell!=null);
                }
            });
            Each(deep,j=>{
                for(int i=0;i<wide;i++)
                {
                    if(Max(Max(Field(i,j),Field(i+1,j)),Max(Field(i,j+1),Field(i+1,j+1)))<=near)
                    {
                        Fill(i,j,-9,-9,-9,-9);
                        continue;
                    }
                    int n=j*(wide+1)+i;
                    int m=n+wide+1;
                    if(Calm(_spots[n],_spots[n+1],_spots[m],_spots[m+1])){Fill(i,j,corners[n],corners[n+1],corners[m],corners[m+1]);continue;}
                    for(int z=0;z<Block;z++)for(int x=0;x<Block;x++)
                        Height[(j*Block+z)*Wide+i*Block+x]=coast.BareLand(Left+i*Block+x,Top+j*Block+z,heights);
                }
            });
            Shut();
            maps.Give(inland);maps.Give(corners);
            Measure(maps);
        }

        // Rows are independent of each other, so the threads cannot change the result.
        void Each(int rows,Action<int> work)=>Parallel.For(0,rows,_workers,work);

        void Fill(int i,int j,float a,float b,float c,float d)
        {
            for(int z=0;z<Block;z++)for(int x=0;x<Block;x++)
                Height[(j*Block+z)*Wide+i*Block+x]=Mix(Mix(a,b,x/(float)Block),Mix(c,d,x/(float)Block),z/(float)Block);
        }
        // Whether no face comes near these four metres. They all lie on one ledge, well
        // away from the faces above and below it, or where nothing is cut.
        bool Calm(in Bare a,in Bare b,in Bare c,in Bare d)
        {
            if(!a.Inland || !b.Inland || !c.Inland || !d.Inland)return false;
            if(a.Gate+b.Gate+c.Gate+d.Gate==0)return true;
            const float clear=2.5f;
            int k=LedgeOf(a);
            return Min(Min(Abs(a.Away),Abs(b.Away)),Min(Abs(c.Away),Abs(d.Away)))>=clear
                && LedgeOf(b)==k && LedgeOf(c)==k && LedgeOf(d)==k;
        }
        int LedgeOf(in Bare at)=>_coast.FaceAt(at.Level)-(at.Away<0?1:0);

        // Marks what nobody can stand on.
        void Shut()=>Each(Deep,j=>{
            for(int i=0,n=j*Wide;i<Wide;i++,n++)
            {
                if(i+1==Wide || j+1==Deep){_shut[n]=1;continue;}
                float a=Height[n],b=Height[n+1],c=Height[n+Wide],d=Height[n+Wide+1];
                _shut[n]=Min(Min(a,b),Min(c,d))<Wade?(byte)2:Grade(a,b,c,d)>Climbable?(byte)1:(byte)0;
            }
        });

        // Areas are numbered by where they begin, from the north-west.
        void Measure(Maps maps)
        {
            var room=maps.Take<byte>(Wide*Deep);
            Each(Deep,j=>{
                if(j==0 || j==Deep-1)return;
                for(int i=1,n=j*Wide+1;i<Wide-1;i++,n++)
                {
                    int all=_shut[n-Wide-1]|_shut[n-Wide]|_shut[n-Wide+1]|_shut[n-1]|_shut[n]|_shut[n+1]
                        |_shut[n+Wide-1]|_shut[n+Wide]|_shut[n+Wide+1];
                    // Room to stand, and room between the waters whatever the slope.
                    room[n]=(byte)((all==0?1:0)|((all&2)==0?2:0));
                }
            });
            int areas=Join(Area,n=>(room[n]&1)!=0);
            var dry=maps.Take<int>(Wide*Deep);
            Join(dry,n=>(room[n]&2)!=0);
            Size=new float[areas+1];Piece=new int[areas+1];
            for(int j=1;j<Deep-1;j++)for(int i=1,n=j*Wide+1;i<Wide-1;i++,n++)
            {
                int at=Area[n];
                if(at!=0)Piece[at]=dry[n];
                // An animal in the middle of one square also covers those around it.
                else if(_shut[n]==0)at=Beside(n);
                Size[at]++;
            }
            Size[0]=0;
            maps.Give(dry);maps.Give(room);
        }
        int Beside(int n)
        {
            for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++)
                if(Area[n+j*Wide+i] is >0 and int at)return at;
            return 0;
        }
        // Numbers the parts of a map that hang together, side by side and not corner to corner.
        int Join(int[] map,Func<int,bool> open)
        {
            var parent=new List<int>{0};
            int Root(int n){while(parent[n]!=n)n=parent[n]=parent[parent[n]];return n;}
            for(int j=0;j<Deep;j++)for(int i=0,n=j*Wide;i<Wide;i++,n++)
            {
                if(!open(n)){map[n]=0;continue;}
                int left=i>0?map[n-1]:0,up=j>0?map[n-Wide]:0;
                if(left==0 && up==0){map[n]=parent.Count;parent.Add(parent.Count);continue;}
                map[n]=left!=0?left:up;
                if(left==0 || up==0 || left==up)continue;
                int a=Root(left),b=Root(up);
                if(a!=b)parent[Math.Max(a,b)]=Math.Min(a,b);
            }
            var number=new int[parent.Count];
            int count=0;
            for(int n=1;n<number.Length;n++)number[n]=Root(n)==n?++count:number[Root(n)];
            Each(Deep,j=>{for(int n=j*Wide,end=n+Wide;n<end;n++)map[n]=number[map[n]];});
            return count;
        }

        internal bool Holds(int x,int z)=>x>=Left+1 && z>=Top+1 && x<Left+Wide-2 && z<Top+Deep-2;
        internal int At(int x,int z)=>(z-Top)*Wide+x-Left;
        internal float HeightAt(Vector2 p)
        {
            int x=(int)Floor(p.X),z=(int)Floor(p.Y);
            if(!Holds(x,z))return -9;
            float u=p.X-x,v=p.Y-z;int n=At(x,z);
            return Mix(Mix(Height[n],Height[n+1],u),Mix(Height[n+Wide],Height[n+Wide+1],u),v);
        }
        // How high the ground wants to be at a point, and what turns that into its height.
        internal (float Level,float Base,float Share)? SpotNear(Vector2 p)
        {
            float x=(p.X-Left)/Block,z=(p.Y-Top)/Block;
            int i=(int)Floor(x),j=(int)Floor(z),row=Wide/Block+1;
            if(i<0 || j<0 || i+1>=row || j+1>=Deep/Block+1)return null;
            float u=x-i,v=z-j;
            var (a,b,c,d)=(_spots[j*row+i],_spots[j*row+i+1],_spots[(j+1)*row+i],_spots[(j+1)*row+i+1]);
            if(!a.Inland || !b.Inland || !c.Inland || !d.Inland)return null;
            float At(float p,float q,float r,float s)=>Mix(Mix(p,q,u),Mix(r,s,u),v);
            return (At(a.Level,b.Level,c.Level,d.Level),At(a.Rest,b.Rest,c.Rest,d.Rest),At(a.Share,b.Share,c.Share,d.Share));
        }
        internal int AreaAt(Vector2 p)
        {
            int x=(int)Floor(p.X),z=(int)Floor(p.Y);
            return Holds(x,z)?Area[At(x,z)]:0;
        }
        internal bool Steep(int x,int z)=>_shut[At(x,z)]==1;
    }
}
