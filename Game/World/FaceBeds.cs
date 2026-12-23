using Godot;
using System;
using System.Collections.Generic;
using static System.MathF;

// The drawn side of a face. Physics keeps the plain metre grid, so what can be
// climbed never depends on this. The mesh shows the same slope as split stone:
// each steep triangle is cut along the bedding, the ground of every bed is
// levelled, and the front of the bed stands upright. Nothing
// is added on top of the ground, so there is no underside to see and no seam.
public partial class Coast
{
    private const float BedPitch=1.3f,BedJitter=.41f,
        // A player can still stand on a slope of .82 radians. Raised beds there would
        // bury their feet, so that ground stays as it is.
        Standing=1.07f;
    // Whether this cell is drawn as split stone. Every other cell is drawn exactly as it collides.
    internal bool IsSplit(float x,float z)
    {
        int i=Mathf.FloorToInt(x),j=Mathf.FloorToInt(z);
        return Continental && Grade(Vertex(i,j),Vertex(i+1,j),Vertex(i,j+1),Vertex(i+1,j+1))>Standing;
    }

    /// <summary>A level spot on a ledge where something could take root.</summary>
    internal readonly record struct Perch(Vector3 At,float Chance);

    private sealed class Beds
    {
        // A point on the untouched ground, with what its surroundings allow.
        struct Node
        {
            public Vector3 P;
            public float Bed,Low,High,Firm; // place in the bedding, foot and rim close by, share of full relief
            public Vector2 Out;             // downhill
        }

        Coast _land;
        int _left,_top;
        const int Row=Tile+3;               // one cell of margin on each side
        readonly bool[] _steep=new bool[Row*Row];
        readonly float[] _heights=new float[Row*Row];
        // Shared by up to four cells.
        readonly Node[] _nodes=new Node[(Tile+1)*(Tile+1)];
        readonly bool[] _known=new bool[(Tile+1)*(Tile+1)];
        Color _pigment;
        public readonly List<Vector3> Points=new(),Normals=new();
        public readonly List<Color> Colors=new();
        public readonly List<Vector2> Marks=new();
        public readonly List<int> Corners=new();
        public readonly List<Perch> Perches=new();
        // Where the facets of each cell start, in the list of corners.
        public readonly int[] Cells=new int[Tile*Tile+1];
        public bool Any {get;private set;}

        // Heights and cells are addressed from the corner of the tile.
        float H(int i,int j)=>_heights[(j+1)*Row+i+1];
        bool Steep(int i,int j)=>_steep[(j+1)*Row+i+1];

        // Tiles are cut on several threads. Each keeps one set of lists.
        [ThreadStatic] static Beds _mine;
        public static Beds On(Coast land,int left,int top,Func<int,int,float> at)
        {
            var beds=_mine??=new Beds();
            beds.Lay(land,left,top,at);
            return beds;
        }
        void Lay(Coast land,int left,int top,Func<int,int,float> at)
        {
            _land=land;_left=left;_top=top;Any=false;
            Array.Clear(_known);
            Points.Clear();Normals.Clear();Colors.Clear();Marks.Clear();Corners.Clear();Perches.Clear();
            for(int j=-1;j<Row-1;j++)
            for(int i=-1;i<Row-1;i++)_heights[(j+1)*Row+i+1]=at(left+i,top+j);
            for(int j=-1;j<=Tile;j++)
            for(int i=-1;i<=Tile;i++)
            {
                bool steep=Grade(H(i,j),H(i+1,j),H(i,j+1),H(i+1,j+1))>Standing;
                _steep[(j+1)*Row+i+1]=steep;
                Any|=steep && i>=0 && j>=0 && i<Tile && j<Tile;
            }
        }
        public bool Covers(int i,int j)=>Steep(i,j);

        ref readonly Node Corner(int i,int j)
        {
            int n=j*(Tile+1)+i;
            if(!_known[n]){_known[n]=true;_nodes[n]=Measure(i,j);}
            return ref _nodes[n];
        }
        Node Measure(int i,int j)
        {
            int x=_left+i,z=_top+j;
            float h=H(i,j),low=h,high=h,grade=0;
            for(int dj=-1;dj<=0;dj++)
            for(int di=-1;di<=0;di++)
            {
                int u=i+di,v=j+dj;
                if(!Steep(u,v))continue;
                float a=H(u,v),b=H(u+1,v),c=H(u,v+1),d=H(u+1,v+1);
                low=Min(low,Min(Min(a,b),Min(c,d)));
                high=Max(high,Max(Max(a,b),Max(c,d)));
                grade=Max(grade,Grade(a,b,c,d));
            }
            var fall=new Vector2(H(i-1,j)-H(i+1,j),H(i,j-1)-H(i,j+1));
            return new Node{
                P=new(x,h,z),Low=low,High=high,
                Bed=h+Dip(x,z),
                // Low banks and the ends of a face keep their natural slope.
                Firm=Ease(1.05f,1.6f,grade)*Ease(.9f,2f,high-low),
                Out=fall.LengthSquared()>1e-6f?fall.Normalized():Vector2.Zero};
        }
        // The beds dip and wander. Every few metres a fault drops them by up to
        // half a bed, so no ledge runs level along a whole face like a stair.
        float Dip(int x,int z)
        {
            float wander=_land.Noise(x*.19f+31,z*.19f-7),
                along=x*.21f+z*.13f+.8f*wander,across=x*.13f-z*.21f;
            return .17f*x-.12f*z+1.5f*wander+
                .75f*_land.Hash(Mathf.FloorToInt(along),Mathf.FloorToInt(across)+60013)+.16f*_land.Hash(x+40009,z);
        }
        static Node Between(in Node a,in Node b,float t)=>new(){
            P=a.P.Lerp(b.P,t),Bed=a.Bed+(b.Bed-a.Bed)*t,Low=a.Low+(b.Low-a.Low)*t,High=a.High+(b.High-a.High)*t,
            Firm=a.Firm+(b.Firm-a.Firm)*t,Out=a.Out.Lerp(b.Out,t)};

        // Where bed k starts. Thin and thick beds lie together.
        float Start(int k)=>BedPitch*(k+BedJitter*_land.Hash(k,7919));
        int BedOf(float level)
        {
            int k=Mathf.FloorToInt(level/BedPitch);
            if(level<Start(k))k--;else if(level>=Start(k+1))k++;
            return k;
        }

        // How far the front of a bed stands out here. Large masses bulge
        // together, and each bed breaks into blocks along its own joints.
        float Reach(in Node n,int k,bool foot,float height)
        {
            float x=n.P.X,z=n.P.Z;
            float mass=1.15f*_land.Noise(x*.21f+5,z*.21f+11);
            // Joints cut the bed square across, so a block has flat sides.
            // Some blocks have gone and some stand proud by the depth of a ledge.
            float along=x*.62f+z*.47f,across=x*.47f-z*.62f;
            int column=Mathf.FloorToInt(along*.62f+.31f*_land.Hash(k,5)),row=Mathf.FloorToInt(across*.62f);
            float block=.40f*_land.Hash(column,row+977*k)+.09f*_land.Hash(Mathf.FloorToInt(along*1.7f),row+1319*k);
            float chip=.03f*_land.Hash(Mathf.FloorToInt(x*8),Mathf.FloorToInt(z*8)+31*k);
            float reach=mass+block+chip;
            // Fronts lean. Most overhang a little, some fall back.
            if(foot)reach-=.06f+.28f*_land.Hash(column,row+4513*k);
            // At body height it stays close to the collider, so that nobody is
            // stopped short of the stone or walks into it.
            float above=Ease(.2f,1.9f,height-n.Low);
            return n.Firm*Math.Clamp(reach,-.15f-.27f*above,.05f+.60f*above);
        }
        // Each step lies across the true slope, with a little more cut away than
        // added. Whoever rests against the face then never sinks far into it.
        float Tread(int k)=>Start(k)+.42f*(Start(k+1)-Start(k));
        Vector3 At(in Node n,int k,int step,bool foot)
        {
            // Never above the rim or below the foot of the face right here. The top
            // of a very thick bed slopes instead of straying far from the collider.
            float y=n.P.Y+n.Firm*Math.Clamp(Tread(step)-n.Bed,Max(-.85f,n.Low-n.P.Y),Min(.75f,n.High-n.P.Y));
            float reach=Reach(n,k,foot,y);
            return new(n.P.X+n.Out.X*reach,y,n.P.Z+n.Out.Y*reach);
        }
        // The front of bed k, where it stands on the one below and at its top.
        Vector3 Foot(in Node n,int k)=>At(n,k,k-1,true);
        Vector3 Top(in Node n,int k)=>At(n,k,k,false);

        void Facet(Span<Vector3> p,Span<float> shade,in Node about,bool tread)
        {
            var normal=Vector3.Zero;
            for(int i=1;i+1<p.Length;i++)normal+=(p[i+1]-p[0]).Cross(p[i]-p[0]);
            if(normal.LengthSquared()<1e-7f)return;
            float area=.5f*normal.Length();
            normal=normal.Normalized();
            int first=Points.Count;
            var color=_pigment;
            // 1 at the rim, 0 at the foot, for growth and damp.
            float rise=Math.Clamp((p[0].Y-about.Low)/Max(.5f,about.High-about.Low),0,1);
            color.A=.42f+.2f*rise;
            for(int i=0;i<p.Length;i++)
            {
                Points.Add(p[i]);Normals.Add(normal);Colors.Add(color);Marks.Add(new(1,shade[i]));
                if(i>1){Corners.Add(first);Corners.Add(first+i-1);Corners.Add(first+i);}
            }
            if(!tread || normal.Y<.8f || area<.07f || about.Firm<.7f)return;
            var middle=Vector3.Zero;
            foreach(var q in p)middle+=q/p.Length;
            Perches.Add(new(middle,Min(1,area*2.4f)));
        }

        public void Build()
        {
            for(int j=0;j<Tile;j++)
            for(int i=0;i<Tile;i++)
            {
                Cells[j*Tile+i]=Corners.Count;
                if(!Steep(i,j))continue;
                ref readonly var a=ref Corner(i,j);
                ref readonly var b=ref Corner(i+1,j);
                ref readonly var c=ref Corner(i,j+1);
                ref readonly var d=ref Corner(i+1,j+1);
                // Only soil on the ledges shows it, so one shade per cell is enough.
                _pigment=_land.Pigment(_left+i,_top+j,a.P.Y,Vector3.Up);
                // Which sides of the cell border on open ground.
                bool n=!Steep(i,j-1),s=!Steep(i,j+1),w=!Steep(i-1,j),e=!Steep(i+1,j);
                if(Crossed(a.P.Y,b.P.Y,c.P.Y,d.P.Y)){Split(a,b,c,n,false,w);Split(b,d,c,e,s,false);}
                else {Split(a,b,d,n,e,false);Split(a,d,c,false,s,w);}
            }
            Cells[^1]=Corners.Count;
        }

        // Cut one triangle into beds. The flags name its open edges, in order.
        void Split(in Node a,in Node b,in Node c,bool ab,bool bc,bool ca)
        {
            Span<Node> corner=stackalloc Node[]{a,b,c};
            Span<bool> open=stackalloc bool[]{ab,bc,ca};
            int low=BedOf(Min(a.Bed,Min(b.Bed,c.Bed))),high=BedOf(Max(a.Bed,Max(b.Bed,c.Bed)));
            Span<Node> ring=stackalloc Node[8];
            Span<int> edges=stackalloc int[8],line=stackalloc int[8];
            Span<Vector3> drawn=stackalloc Vector3[8];
            Span<float> shade=stackalloc float[8];
            for(int k=low;k<=high;k++)
            {
                float from=Start(k),to=Start(k+1);
                int count=0;
                for(int i=0;i<3;i++)
                {
                    ref var p=ref corner[i];
                    ref var q=ref corner[(i+1)%3];
                    if(p.Bed>=from && p.Bed<to)
                    {
                        ring[count]=p;edges[count]=(1<<i)|(1<<(i+2)%3);line[count++]=0;
                    }
                    bool up=q.Bed>p.Bed;
                    for(int side=0;side<2;side++)
                    {
                        bool upper=(side==1)==up;
                        float level=upper?to:from;
                        if(p.Bed>=level==q.Bed>=level)continue;
                        // Neighbours measure from the same end, so they agree to the last bit.
                        bool swap=q.P.X<p.P.X || q.P.X==p.P.X && q.P.Z<p.P.Z;
                        ring[count]=swap?Between(q,p,(level-q.Bed)/(p.Bed-q.Bed)):Between(p,q,(level-p.Bed)/(q.Bed-p.Bed));
                        edges[count]=1<<i;line[count++]=upper?1:-1;
                    }
                }
                if(count<3)continue;
                for(int i=0;i<count;i++)
                {
                    drawn[i]=line[i]>0?Foot(ring[i],k+1):Top(ring[i],k);
                    // Darker in the corner under the next bed.
                    shade[i]=line[i]>0?.74f:line[i]<0?1.06f:.95f;
                }
                Facet(drawn[..count],shade[..count],ring[0],true);
                for(int i=0;i<count;i++)
                {
                    int j=(i+1)%count;
                    if(line[i]<0 && line[j]<0)
                    {
                        // A sliver between two blocks is the shadow in a joint.
                        float gap=new Vector2(ring[i].P.X-ring[j].P.X,ring[i].P.Z-ring[j].P.Z).Length();
                        float lit=.72f+.33f*Ease(.12f,.3f,gap);
                        Facet([Top(ring[j],k),Top(ring[i],k),Foot(ring[i],k),Foot(ring[j],k)],[lit,lit,.63f*lit,.63f*lit],ring[i],false);
                        // The ends of the front, where the face stops.
                        if((edges[i]&Open(open))!=0)Facet([Foot(ring[i],k),Top(ring[i],k),ring[i].P],[.7f,1,.7f],ring[i],false);
                        if((edges[j]&Open(open))!=0)Facet([Top(ring[j],k),Foot(ring[j],k),ring[j].P],[1,.7f,.7f],ring[j],false);
                    }
                    else if((edges[i]&edges[j]&Open(open))!=0)
                        Facet([drawn[j],drawn[i],ring[i].P,ring[j].P],[1,1,.68f,.68f],ring[i],false);
                }
            }
        }
        static int Open(Span<bool> open)=>(open[0]?1:0)|(open[1]?2:0)|(open[2]?4:0);
    }

    /// <summary>
    /// How much of the way between two points is free of drawn stone, 0 to 1.
    /// The beds stand up to a metre proud of the collider, which is too far for a
    /// camera to ignore. Only meant for short distances.
    /// </summary>
    internal float ClearOfFaces(Vector3 from,Vector3 to)
    {
        if(!Continental)return 1;
        const float proud=1.1f;
        var way=to-from;
        float free=1;
        int x0=Mathf.FloorToInt(Min(from.X,to.X)-proud),x1=Mathf.FloorToInt(Max(from.X,to.X)+proud);
        int z0=Mathf.FloorToInt(Min(from.Z,to.Z)-proud),z1=Mathf.FloorToInt(Max(from.Z,to.Z)+proud);
        for(int z=z0;z<=z1;z++)
        for(int x=x0;x<=x1;x++)
        {
            if(!_chunks.TryGetValue(SampleTile(x,z),out var chunk) || chunk.Stone is not {} stone)continue;
            int cell=(z&(Tile-1))*Tile+(x&(Tile-1));
            for(int i=stone.Cells[cell];i<stone.Cells[cell+1];i+=3)
            {
                Vector3 a=stone.Points[stone.Corners[i]],e=stone.Points[stone.Corners[i+1]]-a,f=stone.Points[stone.Corners[i+2]]-a;
                var cross=way.Cross(f);
                float det=e.Dot(cross);
                if(Abs(det)<1e-7f)continue;
                var off=from-a;
                float u=off.Dot(cross)/det;
                if(u<0 || u>1)continue;
                var turn=off.Cross(e);
                float v=way.Dot(turn)/det,t=f.Dot(turn)/det;
                if(v>=0 && u+v<=1 && t>=0 && t<free)free=t;
            }
        }
        return free;
    }
}
