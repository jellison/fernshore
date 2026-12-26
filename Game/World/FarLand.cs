using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static System.MathF;

// PROTOTYPE, only with --peaks. Land beyond the detailed tiles, in squares that
// double in size and spacing with distance. A finer square bends into the shape
// of the coarser one before they swap, so no edge opens and nothing jumps.
public partial class Coast
{
    // Small enough that a coarser neighbour has not begun to bend where they meet.
    const int FarCells=32,FarRow=FarCells+1,FarTop=4,FarFinest=4;
    // How far each spacing is used. The last one is the reach.
    static readonly float[] FarRange={420,1000,2100,3900,6200};
    const float FarSlack=64,FarAhead=160;
    readonly record struct FarKey(int Level,int X,int Z)
    {
        public int Step=>FarFinest<<Level;
        public int Size=>FarCells*Step;
        public FarKey Parent=>new(Level+1,X>>1,Z>>1);
        public float Away(Vector2 p)
        {
            var corner=new Vector2(X,Z)*Size;
            return p.DistanceTo(p.Clamp(corner,corner+Vector2.One*Size));
        }
    }
    sealed class FarSketch
    {
        public float[] Heights;
        public Vector2[] Slopes;
        public Vector3[] Points,Normals;
        public Vector2[] Bend,BendSlope;
        public Color[] Tones;
        public Flora.FarWood Wood;
        public float High=-1e9f;
    }
    sealed class FarNode { public Task<FarSketch> Work; public MeshInstance3D Draw; public int Wood; }
    readonly Dictionary<FarKey,FarNode> _far=new();
    int[] _farFaces;
    ShaderMaterial _farTrees;
    readonly ShaderMaterial[] _farByLevel=new ShaderMaterial[FarTop+1];
    internal Flora FarFlora;
    internal int FarWoods=>_far.Values.Where(n=>n.Draw is {Visible:true}).Sum(n=>n.Wood);
    internal int FarCount=>_far.Values.Count(n=>n.Draw is {Visible:true});

    static ShaderMaterial Dye(ShaderMaterial m)
    {
        m.SetShaderParameter("tree_line",TreeLine);m.SetShaderParameter("snow_line",SnowLine);m.SetShaderParameter("grassy",Grassy);m.SetShaderParameter("woody",Flora.Woody);if(Peaks is 'A' or 'D')m.SetShaderParameter("ledges",1f);
        m.SetShaderParameter("ranges",FarRange);
        return m;
    }
    void PrepareFar()
    {
        _farTrees=Dye(Woodland.Material("FarTrees"));
        for(int i=0;i<=FarTop;i++)
        {
            _farByLevel[i]=Dye(Woodland.Material("FarLand"));
            _farByLevel[i].SetShaderParameter("level",i);
        }
        var faces=new List<int>();
        for(int z=0;z<FarCells;z++)
        for(int x=0;x<FarCells;x++)
        {
            int a=z*FarRow+x,b=a+1,c=a+FarRow,d=c+1;
            faces.AddRange(new[]{a,b,d,a,d,c});
        }
        _farFaces=faces.ToArray();
    }

    /// <summary>Bring the distant land in line with the eye. Returns whether everything wanted is in place.</summary>
    internal bool UpdateFar(Vector2 eye,bool wait)
    {
        if(_farTrees==null)PrepareFar();
        foreach(var m in _farByLevel.Append(_farTrees))
        {
            m?.SetShaderParameter("detailed",_detailed);m?.SetShaderParameter("eye_at",eye);
        }
        var wanted=new HashSet<FarKey>();
        var shown=new HashSet<FarKey>();
        bool ready=true;
        int made=0,size=new FarKey(FarTop,0,0).Size;
        FarKey[] Four(FarKey k)=>new FarKey[]{new(k.Level-1,k.X*2,k.Z*2),new(k.Level-1,k.X*2+1,k.Z*2),new(k.Level-1,k.X*2,k.Z*2+1),new(k.Level-1,k.X*2+1,k.Z*2+1)};
        void Want(FarKey key)
        {
            wanted.Add(key);
            if(!_far.TryGetValue(key,out var node))
            {
                var above=key.Level<FarTop?_far[key.Parent].Work:null;
                _far[key]=node=new(){Work=above==null?Task.Run(()=>SketchFar(key,null)):
                    above.ContinueWith(t=>SketchFar(key,t.GetAwaiter().GetResult()),TaskScheduler.Default)};
            }
            if(key.Level>0 && key.Away(eye)<FarRange[key.Level-1]+FarAhead)foreach(var k in Four(key))Want(k);
        }
        void Show(FarKey key)
        {
            if(key.Level>0 && key.Away(eye)<FarRange[key.Level-1]+FarSlack)
            {
                var four=Four(key);
                if(four.All(k=>_far.TryGetValue(k,out var n) && n.Draw!=null)){foreach(var k in four)Show(k);return;}
            }
            shown.Add(key);
        }
        var roots=new List<FarKey>();
        var low=((eye-Vector2.One*FarRange[FarTop])/size).Floor();
        var high=((eye+Vector2.One*FarRange[FarTop])/size).Floor();
        for(int z=(int)low.Y;z<=(int)high.Y;z++)
        for(int x=(int)low.X;x<=(int)high.X;x++)
            if(new FarKey(FarTop,x,z) is var key && key.Away(eye)<FarRange[FarTop])roots.Add(key);
        foreach(var root in roots)Want(root);
        foreach(var key in wanted)
        {
            var node=_far[key];
            if(node.Draw!=null)continue;
            if(wait || node.Work.IsCompleted && made<2){made++;DrawFar(key,node);}
            else ready=false;
        }
        foreach(var root in roots)Show(root);
        foreach(var (key,node) in _far)
        {
            if(node.Draw!=null)node.Draw.Visible=shown.Contains(key);
            if(wanted.Contains(key) || !node.Work.IsCompleted)continue;
            node.Draw?.QueueFree();_far.Remove(key);
        }
        return ready;
    }

    // Every other sample inside a square is a vertex. The ones between find crests.
    FarSketch SketchFar(FarKey key,FarSketch above)
    {
        int s=key.Step,half=s/2,left=key.X*key.Size,top=key.Z*key.Size;
        const int apron=4,total=FarRow*FarRow;
        int side=FarCells*2+2*apron+1;
        var fine=new float[side*side];
        for(int j=0,n=0;j<side;j++)
        for(int i=0;i<side;i++,n++)
            fine[n]=NaturalVertex(left+(i-apron)*half,top+(j-apron)*half,out _,half);
        var made=new FarSketch{Heights=new float[total],Slopes=new Vector2[total],Points=new Vector3[total],
            Normals=new Vector3[total],Bend=new Vector2[total],BendSlope=new Vector2[total],Tones=new Color[total]};
        for(int j=0,n=0;j<=FarCells;j++)
        for(int i=0;i<=FarCells;i++,n++)
        {
            int m=(j*2+apron)*side+i*2+apron;
            float here=fine[m],h=here;
            // A crest between two vertices would vanish. Lift the nearest vertex to it.
            for(int b=-1;b<=1;b++)
            for(int a=-1;a<=1;a++)
            {
                int q=m+b*side+a;
                float f=fine[q];
                if(f<=h)continue;
                for(int d=0;d<4;d++)
                {
                    int way=d switch{0=>2,1=>2*side,2=>2*side+2,_=>2*side-2};
                    float drop=f-Math.Max(fine[q-way],fine[q+way]);
                    h=Math.Max(h,here+(f-here)*Ease(.05f*s,.22f*s,drop));
                }
            }
            float mean=(fine[m-3]+fine[m+3]+fine[m-3*side]+fine[m+3*side])*.25f;
            var slope=new Vector2(fine[m+1]-fine[m-1],fine[m+side]-fine[m-side])/(2*half);
            if(slope.LengthSquared()>.3f)
            {
                // A wall that runs across the lattice comes out as a staircase. Shade
                // it by the wall and not by its steps.
                Vector2 wide=default;
                for(int t=-2;t<=2;t++)wide+=new Vector2(fine[m+2+t*side]-fine[m-2+t*side],fine[m+2*side+t]-fine[m-2*side+t])/(20*half);
                slope=slope.Lerp(wide,Ease(.55f,1.1f,wide.Length()));
            }
            int px=left+i*s,pz=top+j*s;
            made.Heights[n]=h;made.Slopes[n]=slope;
            made.Points[n]=new(px,h,pz);
            made.Normals[n]=new Vector3(-slope.X,1,-slope.Y).Normalized();
            // Hollow or crest, and how thick the wood stands here.
            float even=1-Ease(.6f,1.2f,slope.Length());
            made.Tones[n]=new(Math.Clamp(.5f+even*(here-mean)/(s*1.6f),0,1),Math.Clamp(Flora.Woody?FarFlora.Stand(px,pz,here):.5f+.5f*FarFlora.Cover(px,pz),0,1),0,1);
            made.Bend[n]=new(h,0);
            made.BendSlope[n]=slope;
            made.High=Math.Max(made.High,h);
        }
        if(above!=null)
        {
            // The same ground as the coarser square draws it.
            int ox=(key.X&1)*FarCells,oz=(key.Z&1)*FarCells;
            for(int j=0,n=0;j<=FarCells;j++)
            for(int i=0;i<=FarCells;i++,n++)
            {
                int X=ox+i,Z=oz+j,a=(Z>>1)*FarRow+(X>>1),b=((Z+1)>>1)*FarRow+((X+1)>>1);
                made.Bend[n].X=.5f*(above.Heights[a]+above.Heights[b]);
                made.BendSlope[n]=.5f*(above.Slopes[a]+above.Slopes[b]);
            }
        }
        if(key.Level<=2 && made.High>1.8f)made.Wood=FarFlora.FarTrees(left,top,key.Size,key.Level,(x,z)=>NaturalVertex(x,z,out _,2),Clear,FootingAt,NearGreen,key.Level==0?new Survey(this):null);
        return made;
    }

    void DrawFar(FarKey key,FarNode node)
    {
        var s=node.Work.GetAwaiter().GetResult();
        using var arrays=new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex]=s.Points;
        arrays[(int)Mesh.ArrayType.Normal]=s.Normals;
        arrays[(int)Mesh.ArrayType.Color]=s.Tones;
        arrays[(int)Mesh.ArrayType.TexUV]=s.Bend;
        arrays[(int)Mesh.ArrayType.TexUV2]=s.BendSlope;
        arrays[(int)Mesh.ArrayType.Index]=_farFaces;
        var mesh=new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
        node.Draw=new MeshInstance3D{Mesh=mesh,MaterialOverride=_farByLevel[key.Level],ExtraCullMargin=key.Step,Visible=false,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
        AddChild(node.Draw);
        if(s.Wood is not {Base.Length:>0} w)return;
        node.Wood=w.Count;
        using var trees=new Godot.Collections.Array();
        trees.Resize((int)Mesh.ArrayType.Max);
        trees[(int)Mesh.ArrayType.Vertex]=w.Base;
        trees[(int)Mesh.ArrayType.TexUV]=w.Offset;
        trees[(int)Mesh.ArrayType.TexUV2]=w.Extra;
        trees[(int)Mesh.ArrayType.Color]=w.Tone;
        var leaves=new ArrayMesh();
        leaves.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,trees);
        node.Draw.AddChild(new MeshInstance3D{Mesh=leaves,MaterialOverride=_farTrees,ExtraCullMargin=16,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off});
    }
}

public partial class Flora
{
    internal sealed class FarWood { public int Count; public Vector3[] Base; public Vector2[] Offset,Extra; public Color[] Tone; }

    // How thickly plants grow at a height. One in the lowlands.
    internal static float Growth(float y)=>!Coast.Mountainous?1:1-Math.Clamp((y-Coast.TreeLine*.45f)/(Coast.TreeLine*.55f),0,1);

    static readonly (Color Low,Color High,float Tall,float Wide)[] FarForms={
        (new("163c38"),new("477448"),10.2f,2.35f),(new("143338"),new("396449"),12.3f,2.2f),(new("213d37"),new("657940"),8.4f,2.1f),
        (new("15332d"),new("4c6d36"),8.2f,3.5f),(new("1f3429"),new("77773c"),8.4f,2.9f)};

    // The same candidates as Trees(), without the checks that need a survey.
    internal FarWood FarTrees(int left,int top,int size,int level,Func<int,int,float> height,Func<float,float,bool> clear,Footing ground,Func<Vector2,float,bool> green,Coast.Survey exact)
    {
        var bases=new List<Vector3>();var offsets=new List<Vector2>();var extra=new List<Vector2>();var tones=new List<Color>();int count=0;
        const int cells=5;
        const float stride=Cell/cells;
        for(int tz=top>>5;tz<(top+size)>>5;tz++)
        for(int tx=left>>5;tx<(left+size)>>5;tx++)
        {
            if(Woody)
            {
                for(int slot=0;slot<25;slot++)
                    if(Grows(FarSeed,new(tx,tz),slot,ground,clear,green,out var t) && Stands(t,ground,exact))Draw(t);
                continue;
            }
            var rng=new Random(unchecked(FarSeed ^ (tx*73856093) ^ (tz*19349663)));
            float Pick(float a,float b)=>a+(b-a)*(float)rng.NextDouble();
            int ox=tx*Coast.Tile,oz=tz*Coast.Tile;
            for(int i=0;i<cells;i++)
            for(int j=0;j<cells;j++)
            {
                float x=ox+(i+.5f)*stride+Pick(-1.1f,1.1f),z=oz+(j+.5f)*stride+Pick(-1.1f,1.1f);
                int px=(int)Floor(x),pz=(int)Floor(z);
                float y=height(px,pz);
                if(y<.6f || clear(x,z))continue;
                float density=_grove.Density(x,z),roll=Pick(0,1);
                if(roll<.07f+.05f*Max(0,-density))continue;
                if(y<1.8f || roll>=.56f+.53f*density)continue;
                bool broad=_grove.Density(z,-x)+Pick(-.62f,.62f)>.30f+.035f*(y-12);
                int kind=broad?rng.Next(3,5):rng.Next(0,3);
                float scale=Pick(.65f,1.35f),turn=Pick(0,Tau),rank=.5f+.5f*Sin(turn*37);
                if(level==2 && rank>.62f || !Survives(x,z,y))continue;
                float dx=height(px+2,pz)-height(px-2,pz),dz=height(px,pz+2)-height(px,pz-2);
                if(dx*dx+dz*dz>TreeSlope*TreeSlope*16)continue;
                Draw(new(x,z,y,kind,scale,turn));
            }
        }
        void Draw(in Sapling t)
        {
            count++;
            var (low,high,tall,wide)=FarForms[t.Kind];
            tall*=t.Size;wide*=t.Size;float turn=t.Turn,rank=.5f+.5f*Sin(turn*37);
            var root=new Vector3(t.X,t.Y-.3f,t.Z);
            void Point((float U,float V,float Shade) p){
                bases.Add(root);offsets.Add(new(p.U*wide,p.V*tall));extra.Add(new(rank,turn));
                var c=low.Lerp(high,p.Shade);c.A=p.V;tones.Add(c);
            }
            if(level==2 && Woody)
            {
                // Two kilometres off only the outline is left.
                if(t.Kind<3){Point((-.86f,.06f,.12f));Point((0,1,.80f));Point((.86f,.06f,.32f));}
                else {Point((-.95f,.40f,.1f));Point((.1f,1,.95f));Point((.95f,.42f,.45f));Point((-.95f,.40f,.1f));Point((.95f,.42f,.45f));Point((0,.12f,0));}
                return;
            }
            if(t.Kind<3)
            {
                for(int n=0;n<3;n++)
                {
                    float bottom=.10f+.27f*n,tip=n==2?1:bottom+.50f,w=1-.27f*n,lean=.06f*Sin(turn*(n+3));
                    Point((-w,bottom-.04f,.05f));Point((lean,tip,.95f));Point((w,bottom,.35f));
                }
                return;
            }
            var rim=new (float,float,float)[]{(-.72f,.26f,.0f),(-1,.52f,.25f),(-.62f,.86f,.75f),(.05f,1,1),(.70f,.84f,.95f),(1,.50f,.5f),(.66f,.25f,.1f)};
            for(int n=1;n+1<rim.Length;n++){Point(rim[0]);Point(rim[n]);Point(rim[n+1]);}
        }
        return new(){Count=count,Base=bases.ToArray(),Offset=offsets.ToArray(),Extra=extra.ToArray(),Tone=tones.ToArray()};
    }
    internal int FarSeed;
    internal const float TreeSlope=.72f;
    // Trees thin out toward the tree line, by a rule both kinds of tree share.
    internal static bool Survives(float x,float z,float y)
    {
        float keep=Growth(y);
        if(keep>=1)return true;
        double luck=Math.Sin(x*12.9898+z*78.233)*43758.547;
        return luck-Math.Floor(luck)<keep;
    }
}
