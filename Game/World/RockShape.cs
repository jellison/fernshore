using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using static System.MathF;

/// <summary>
/// One weathered rock, built from bedding layers and cut by a few fracture
/// planes. It is a unit long on local X, with its base just below the origin.
/// The mesh and its collision hull come from the same vertices.
/// </summary>
internal sealed class RockShape
{
    // Neighbouring tiles draw on different sets, so the same shape is at least
    // two tiles away. Only the shapes in a tile's own set cost it a draw call.
    internal const int Sets=9;
    internal static int PerTile(RockKind kind)=>kind switch {
        RockKind.Boulder=>4, RockKind.Slab=>1, _=>2 };

    public Mesh Mesh {get;private set;}
    public Vector3[] Hull {get;private set;}
    public int Triangles=>_vertices.Count/3;
    // Width across local Z and height above the ground, for a unit length.
    public float Width {get;private set;}
    public float Height {get;private set;}

    readonly List<Vector3> _vertices=new();
    readonly List<Vector3> _normals=new();
    readonly List<Color> _colors=new();
    readonly Random _random;
    float Rand(float lo,float hi)=>lo+(hi-lo)*_random.NextSingle();

    internal static RockShape[] Pool(RockKind kind,Material stone)
    {
        var pool=new RockShape[Sets*PerTile(kind)];
        for(int i=0;i<pool.Length;i++)pool[i]=new RockShape(kind,i,stone);
        return pool;
    }

    RockShape(RockKind kind,int index,Material stone)
    {
        // Stable prototype geometry across world seeds.
        _random=new Random(90731+7919*index+104729*(int)kind);
        var (sides,beds)=kind switch {
            RockKind.Stone=>(7,1), RockKind.Cobble=>(9,2),
            RockKind.Boulder=>(14,_random.Next(3,5)), _=>(18,_random.Next(4,7)) };
        bool slab=kind==RockKind.Slab;
        float a=.5f,b=a*(slab?Rand(.52f,.70f):Rand(.66f,.96f));
        float h=kind switch { RockKind.Stone=>Rand(.34f,.6f), RockKind.Cobble=>Rand(.36f,.54f),
            RockKind.Boulder=>Rand(.44f,.66f), _=>Rand(.27f,.42f) };
        float square=slab?Rand(5,9):Rand(2.6f,6);

        // Fractures take flat bites out of a squared-off ellipsoid.
        var cuts=new List<(Vector3 Normal,float Reach)>();
        int fractures=kind==RockKind.Stone?4:slab?7:_random.Next(6,9);
        float turn=Rand(0,Tau);
        for(int i=0;i<fractures;i++)
        {
            float bearing=turn+Tau*i/fractures+Rand(-.35f,.35f);
            float rise=slab?Rand(-.12f,.25f):Rand(-.15f,.85f);
            var n=new Vector3(Cos(bearing)*Cos(rise),Sin(rise),Sin(bearing)*Cos(rise));
            float support=new Vector3(a*n.X,h*n.Y,b*n.Z).Length();
            cuts.Add((n,support*Rand(.62f,.92f)));
        }
        // Lean the upper beds over so no two sides match.
        var lean=new Vector3(Rand(-.22f,.22f),0,Rand(-.16f,.16f));
        float Radius(float angle,float y)
        {
            float c=Cos(angle),s=Sin(angle),t=Math.Clamp(y/h,0,.999f);
            float r=1/Sqrt(c*c/(a*a)+s*s/(b*b));
            r*=t<.22f?.93f+.07f*t/.22f:Sqrt(1-Pow((t-.22f)/.78f,square));
            float full=r;
            foreach(var (n,reach) in cuts)
            {
                float toward=n.X*c+n.Z*s;
                if(toward>.05f)r=Min(r,(reach-n.Y*Max(y,0))/toward);
            }
            // However the cuts fall, the top stays broad enough to be a boulder.
            return Max(r,Max(.07f,.56f*full));
        }

        var angles=new float[sides];
        for(int i=0;i<sides;i++)angles[i]=turn+Tau*(i+Rand(-.27f,.27f))/sides;
        // Beds of uneven thickness. The lowest runs into the ground.
        var seams=new float[beds+1];
        seams[0]=0;
        for(int i=1;i<=beds;i++)seams[i]=seams[i-1]+Rand(.45f,1.5f);
        float crest=h*(slab?.95f:kind==RockKind.Boulder?.88f:.74f)/seams[beds];
        for(int i=0;i<=beds;i++)seams[i]*=crest;
        seams[0]=-.24f*h;

        float bite=kind==RockKind.Boulder?Rand(.035f,.085f):slab?Rand(.05f,.085f):.05f;
        // Beds on a boulder can tilt well away from level. Slabs lie flat.
        float tilt=kind==RockKind.Boulder?.34f:.10f;
        float dipX=Rand(-tilt,tilt),dipZ=Rand(-tilt,tilt),swell=Rand(0,Tau);
        float Dip(float x,float z)=>dipX*x+dipZ*z+.022f*Sin(9*x+swell)*Cos(8*z-swell);
        var rings=new List<(Vector3[] Points,Color[] Tones)>();
        float before=0;
        for(int bed=0;bed<beds;bed++)
        {
            // Hard beds stand proud and soft ones wear back beneath them.
            float ledge=bed==0?0:(bed&1)==(index&1)?Rand(.2f,1)*bite:-Rand(.3f,1.3f)*bite;
            float low=seams[bed],high=seams[bed+1],middle=(Max(low,0)+high)*.5f;
            var stain=Rand(.86f,1.1f);
            var warm=Rand(-.025f,.03f);
            // A bed breaks away on one side and stays flush on the other.
            float face=Rand(0,Tau);
            float Step(float angle)=>ledge*(.5f+.5f*Cos(angle-face))*1.5f;
            var chips=new float[sides];
            for(int i=0;i<sides;i++)chips[i]=Rand(-.035f,.03f)-(_random.Next(8)==0?Rand(.05f,.13f):0);
            for(int edge=0;edge<2;edge++)
            {
                float y=edge==0?low:high;
                var points=new Vector3[sides];
                var tones=new Color[sides];
                for(int i=0;i<sides;i++)
                {
                    float angle=angles[i]+Rand(-.05f,.05f);
                    float r=Radius(angle,Mathf.Lerp(y,middle,.62f))*(1+Step(angles[i])+chips[i]);
                    if(edge==1)r*=Rand(.93f,.985f);
                    float x=r*Cos(angle),z=r*Sin(angle);
                    points[i]=new Vector3(x,y+(bed==0&&edge==0?0:Dip(x,z)+h*Rand(-.02f,.02f)),z)+lean*Max(y,0);
                    // Shade the ground line and every notch below a proud bed.
                    float open=.60f+.40f*Math.Clamp(y/(h*.42f),0,1);
                    if(edge==0 && ledge<before)open*=.74f;
                    if(edge==1)open*=1.07f;
                    if(edge==0 && ledge>before && bed>0)open*=.80f;
                    float dust=stain*Rand(.93f,1.07f);
                    tones[i]=new(.74f*dust+warm,.625f*dust,.475f*dust-warm*.7f,Math.Clamp(open,.3f,1));
                }
                rings.Add((points,tones));
            }
            before=ledge;
        }
        for(int k=0;k+1<rings.Count;k++)
            for(int i=0;i<sides;i++)
            {
                int j=(i+1)%sides;
                var (p,q)=(rings[k],rings[k+1]);
                if(((i+k)&1)==0)
                {
                    Tri(p.Points[i],p.Points[j],q.Points[i],p.Tones[i],p.Tones[j],q.Tones[i]);
                    Tri(p.Points[j],q.Points[j],q.Points[i],p.Tones[j],q.Tones[j],q.Tones[i]);
                }
                else
                {
                    Tri(p.Points[i],p.Points[j],q.Points[j],p.Tones[i],p.Tones[j],q.Tones[j]);
                    Tri(p.Points[i],q.Points[j],q.Points[i],p.Tones[i],q.Tones[j],q.Tones[i]);
                }
            }

        // A broken crown, never a point.
        var (rim,shade)=rings[^1];
        var heart=Vector3.Zero;
        foreach(var p in rim)heart+=p/sides;
        float lift=h-heart.Y;
        var crown=new Vector3[sides];
        for(int i=0;i<sides;i++)
            crown[i]=heart.Lerp(rim[i],Rand(.45f,.62f))+Vector3.Up*lift*Rand(.35f,.95f);
        var peak=heart+new Vector3(Rand(-.05f,.05f),lift*Rand(.5f,1),Rand(-.05f,.05f));
        Color Sun(Color c)=>new(c.R*1.05f,c.G*1.06f,c.B*1.07f,1);
        for(int i=0;i<sides;i++)
        {
            int j=(i+1)%sides;
            Tri(rim[i],rim[j],crown[i],shade[i],shade[j],Sun(shade[i]));
            Tri(rim[j],crown[j],crown[i],shade[j],Sun(shade[j]),Sun(shade[i]));
            Tri(crown[i],crown[j],peak,Sun(shade[i]),Sun(shade[j]),Sun(shade[i]));
        }

        Normalize();
        Mesh=Build(stone);
        Hull=Outline();
    }

    // Center the footprint and make its long side exactly one unit, so that a
    // rock's recorded size is its real length before individual proportions.
    void Normalize()
    {
        var min=_vertices.Aggregate((p,q)=>p.Min(q));
        var max=_vertices.Aggregate((p,q)=>p.Max(q));
        float scale=1/(max.X-min.X);
        var offset=new Vector3((min.X+max.X)*.5f,0,(min.Z+max.Z)*.5f);
        for(int i=0;i<_vertices.Count;i++)_vertices[i]=(_vertices[i]-offset)*scale;
        Width=(max.Z-min.Z)*scale;
        Height=max.Y*scale;
    }

    // Rings run the same way round and are joined from the bottom up, so the
    // order of the corners alone says which side is out, even on a ledge.
    void Tri(Vector3 a,Vector3 b,Vector3 c,Color ca,Color cb,Color cc)
    {
        var normal=(c-a).Cross(b-a);
        if(normal.LengthSquared()<1e-12f)return;
        normal=normal.Normalized();
        _vertices.Add(a);_vertices.Add(b);_vertices.Add(c);
        _colors.Add(ca);_colors.Add(cb);_colors.Add(cc);
        for(int i=0;i<3;i++)_normals.Add(normal);
    }

    Mesh Build(Material stone)
    {
        var mesh=new ArrayMesh();
        using var data=new Godot.Collections.Array();
        data.Resize((int)Mesh.ArrayType.Max);
        data[(int)Mesh.ArrayType.Vertex]=_vertices.ToArray();
        data[(int)Mesh.ArrayType.Normal]=_normals.ToArray();
        data[(int)Mesh.ArrayType.Color]=_colors.ToArray();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,data);
        mesh.SurfaceSetMaterial(0,stone);
        return mesh;
    }

    // The outermost vertex in each of 48 directions. Close enough to the
    // visible rock to stand on, and cheap enough to have hundreds of them.
    Vector3[] Outline()
    {
        const int count=48;
        var corners=_vertices.Distinct().ToArray();
        var points=new HashSet<Vector3>();
        for(int i=0;i<count;i++)
        {
            float y=1-(2*i+1f)/count,r=Sqrt(1-y*y),angle=i*2.399963f;
            var direction=new Vector3(r*Cos(angle),y,r*Sin(angle));
            var farthest=corners[0];
            foreach(var v in corners)if(v.Dot(direction)>farthest.Dot(direction))farthest=v;
            points.Add(farthest);
        }
        return points.ToArray();
    }
}
