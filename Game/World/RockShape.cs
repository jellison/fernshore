using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using static System.MathF;

/// <summary>
/// One weathered rock: a block split by a few fracture planes, with bedding
/// that has broken away in places. It is a unit long on local X, with its base just below the origin.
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
    // How far a point stands out on an upper edge, and its height in the rock.
    readonly List<Vector2> _rims=new();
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
        bool slab=kind==RockKind.Slab,boulder=kind==RockKind.Boulder;
        var (sides,beds)=kind switch {
            RockKind.Stone=>(7,1), RockKind.Cobble=>(9,2),
            RockKind.Boulder=>(14,_random.Next(3,5)), _=>(20,_random.Next(4,7)) };
        float a=.5f,b=a*(slab?Rand(.5f,.74f):Rand(.64f,.98f));
        float h=kind switch { RockKind.Stone=>Rand(.34f,.6f), RockKind.Cobble=>Rand(.36f,.54f),
            RockKind.Boulder=>Rand(.44f,.74f), _=>Rand(.30f,.46f) };
        float square=slab?14:Rand(4,9);

        // Fractures take flat bites out of a squared-off block. Most are nearly
        // upright and make the broad faces. A few knock off a shoulder.
        var cuts=new List<(Vector3 Normal,float Reach,float Tone)>();
        float turn=Rand(0,Tau);
        void Cut(float bearing,float rise,float depth)
        {
            var n=new Vector3(Steady.Cos(bearing)*Steady.Cos(rise),Steady.Sin(rise),Steady.Sin(bearing)*Steady.Cos(rise));
            cuts.Add((n,new Vector3(a*n.X,h*n.Y,b*n.Z).Length()*depth,Rand(.80f,1.13f)));
        }
        int faces=kind==RockKind.Stone?4:slab?_random.Next(6,9):_random.Next(4,7);
        for(int i=0;i<faces;i++)
            Cut(turn+Tau*(i+Rand(-.36f,.36f))/faces,slab?Rand(-.24f,.20f):Rand(-.16f,.32f),i%3==0?Rand(.58f,.72f):Rand(.70f,.97f));
        int shoulders=boulder?_random.Next(1,4):kind==RockKind.Cobble?2:1;
        for(int i=0;i<shoulders;i++)Cut(Rand(0,Tau),Rand(.45f,1),Rand(slab?.84f:.70f,.92f));
        (float R,float Tone) Side(float angle,float y)
        {
            float c=Steady.Cos(angle),s=Steady.Sin(angle),t=Math.Clamp(y/h,0,.97f);
            float full=1/Sqrt(c*c/(a*a)+s*s/(b*b)),r=full*Sqrt(1-Steady.Pow(t,square)),tone=1;
            foreach(var (n,reach,shade) in cuts)
            {
                float toward=n.X*c+n.Z*s;
                if(toward<.05f)continue;
                float at=(reach-n.Y*Max(y,0))/toward;
                if(at<r){r=at;tone=shade;}
            }
            // However the cuts fall, the top stays broad enough to be a boulder.
            return (Max(r,.5f*full),tone);
        }

        // The top slopes one way and may break into a second plane. Every bed
        // follows that slope, so nothing stacks up level.
        Vector2 Slope(float low,float high)=>Steady.FromAngle(Rand(0,Tau))*Rand(low,high);
        var dip=slab?Slope(.07f,.22f):boulder?Slope(.10f,.55f):Slope(.05f,.40f);
        var second=slab?dip+Slope(.04f,.12f):Slope(.35f,.9f);
        float crease=h*(slab?Rand(.96f,1.06f):Rand(1.02f,1.22f)),swell=Rand(0,Tau);
        float Top(float x,float z)
        {
            var p=new Vector2(x,z);
            float y=Min(h-dip.Dot(p),crease-second.Dot(p))+.018f*Steady.Sin(11*x+swell)*Steady.Cos(9*z-swell);
            return Max(y,.42f*h);
        }

        var angles=new float[sides];
        for(int i=0;i<sides;i++)angles[i]=turn+Tau*(i+Rand(-.3f,.3f))/sides;
        // Thin and thick beds together. The lowest runs into the ground.
        var seams=new float[beds+1];
        for(int i=1;i<=beds;i++)seams[i]=seams[i-1]+(slab?(_random.Next(3)==0?Rand(.25f,.5f):Rand(.7f,1.6f)):Rand(.6f,1.6f));
        for(int i=1;i<=beds;i++)seams[i]/=seams[beds];
        seams[0]=-.26f;

        // A bed breaks back over part of the outline and is flush elsewhere.
        // Slabs lose whole corners and are hollowed where a bed is soft.
        // Boulders have one or two short breaks.
        var breaks=new float[beds,sides];
        int broken=boulder?_random.Next(1,beds):0;
        for(int bed=1;bed<beds;bed++)
        {
            if(!slab && bed!=broken && (bed+index)%3!=0)continue;
            for(int k=0;k<(slab?3:1);k++)
            {
                bool hollow=k==2;
                int from=_random.Next(sides),length=slab?_random.Next(3,8):_random.Next(3,7);
                float depth=slab?(hollow?Rand(.04f,.09f):Rand(.07f,.22f)):Rand(.05f,.13f);
                for(int i=0;i<length;i++)
                {
                    int side=(from+i)%sides;
                    float back=depth*Rand(.7f,1.15f);
                    breaks[bed,side]=Max(breaks[bed,side],back);
                    // What lies above a broken corner has mostly gone with it.
                    if(!hollow)for(int up=bed+1;up<beds;up++)
                        breaks[up,side]=Max(breaks[up,side],back*Rand(.85f,1.2f));
                }
            }
        }

        var rings=new List<(Vector3[] Points,Color[] Tones,Vector2[] Rims)>();
        var chips=new float[sides];
        var drift=Vector2.Zero;
        for(int bed=0;bed<beds;bed++)
        {
            float stain=Rand(.92f,1.07f),warm=Rand(-.02f,.025f);
            if(slab && bed>0)drift+=Slope(0,.022f);
            for(int edge=0;edge<2;edge++)
            {
                float t=seams[bed+edge];
                bool crest=edge==1 && bed==beds-1;
                // Both sides of a seam share their chips, so a flush seam stays closed.
                if(edge==1)for(int i=0;i<sides;i++)
                    chips[i]=Rand(-.012f,.012f)-(_random.Next(slab?6:9)==0?Rand(.04f,.12f):0);
                var points=new Vector3[sides];
                var tones=new Color[sides];
                var rims=new Vector2[sides];
                for(int i=0;i<sides;i++)
                {
                    var (r,plane)=Side(angles[i],t*h);
                    float notch=breaks[bed,i];
                    r*=1-notch+(bed==0 && edge==0?0:chips[i]);
                    if(crest)r*=Rand(.86f,.97f);
                    float x=r*Steady.Cos(angles[i])+drift.X,z=r*Steady.Sin(angles[i])+drift.Y;
                    float top=Top(x,z),y=t<0?t*h:t*top;
                    // Worn arrises sag a little, by a different amount at every corner.
                    if(crest)y-=h*Rand(.01f,slab?.06f:.10f);
                    else if(edge==1 && slab)y-=h*Rand(0,.03f);
                    points[i]=new(x,y,z);
                    float above=bed+1<beds?breaks[bed+1,i]:0,below=bed>0?breaks[bed-1,i]:0;
                    float open=.74f+.26f*Math.Clamp(t*1.8f,0,1);
                    if(edge==0 && notch>below+.02f)open*=.70f;       // back of a ledge
                    if(edge==0 && notch<below-.02f)open*=.78f;       // underside
                    if(edge==1 && above<notch-.02f)open*=.72f;       // under an overhang
                    float dust=stain*plane*Rand(.98f,1.02f);
                    tones[i]=new(.74f*dust+warm,.64f*dust,.50f*dust-warm*.6f,Math.Clamp(open,.3f,1));
                    // Exposed upper edges catch the most growth.
                    rims[i]=new(crest?1:edge==1 && above>notch+.02f?.9f:edge==1?.25f:0,Math.Clamp(t,0,1));
                }
                rings.Add((points,tones,rims));
            }
        }
        for(int k=0;k+1<rings.Count;k++)
            for(int i=0;i<sides;i++)
            {
                int j=(i+1)%sides;
                var (p,q)=(rings[k],rings[k+1]);
                void Face(int e,int f,int g)
                {
                    (Vector3,Color,Vector2) At(int n)=>n switch {
                        0=>(p.Points[i],p.Tones[i],p.Rims[i]), 1=>(p.Points[j],p.Tones[j],p.Rims[j]),
                        2=>(q.Points[j],q.Tones[j],q.Rims[j]), _=>(q.Points[i],q.Tones[i],q.Rims[i]) };
                    Tri(At(e),At(f),At(g));
                }
                if(((i+k)&1)==0){Face(0,1,3);Face(1,2,3);}
                else{Face(0,1,2);Face(0,2,3);}
            }

        // The crown is broken ground too. It lies on the sloping top.
        var (rim,shadeOf,_)=rings[^1];
        var heart=Vector3.Zero;
        foreach(var p in rim)heart+=p/sides;
        Color Sun(Color c)=>new(c.R*1.04f,c.G*1.05f,c.B*1.06f,1);
        (Vector3,Color,Vector2) Crown(Vector3 p,Color c,float growth)=>
            (p with {Y=Top(p.X,p.Z)+h*Rand(-.02f,.02f)},Sun(c),new(growth,1));
        var crown=new (Vector3,Color,Vector2)[sides];
        for(int i=0;i<sides;i++)crown[i]=Crown(heart.Lerp(rim[i],Rand(.6f,.84f)),shadeOf[i],.55f);
        var peak=Crown(heart+new Vector3(Rand(-.1f,.1f),0,Rand(-.06f,.06f)),shadeOf[0],.2f);
        for(int i=0;i<sides;i++)
        {
            int j=(i+1)%sides;
            var (p,q)=((rim[i],shadeOf[i],new Vector2(1,1)),(rim[j],shadeOf[j],new Vector2(1,1)));
            Tri(p,q,crown[i]);
            Tri(q,crown[j],crown[i]);
            Tri(crown[i],crown[j],peak);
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
    void Tri((Vector3 At,Color Tone,Vector2 Rim) a,(Vector3 At,Color Tone,Vector2 Rim) b,(Vector3 At,Color Tone,Vector2 Rim) c)
    {
        var normal=(c.At-a.At).Cross(b.At-a.At);
        // A flush seam closes to nothing.
        if(normal.LengthSquared()<1e-10f)return;
        normal=normal.Normalized();
        foreach(var v in new[]{a,b,c})
        {
            _vertices.Add(v.At);_colors.Add(v.Tone);_rims.Add(v.Rim);_normals.Add(normal);
        }
    }

    Mesh Build(Material stone)
    {
        var mesh=new ArrayMesh();
        using var data=new Godot.Collections.Array();
        data.Resize((int)Mesh.ArrayType.Max);
        data[(int)Mesh.ArrayType.Vertex]=_vertices.ToArray();
        data[(int)Mesh.ArrayType.Normal]=_normals.ToArray();
        data[(int)Mesh.ArrayType.Color]=_colors.ToArray();
        data[(int)Mesh.ArrayType.TexUV]=_rims.ToArray();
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
            var direction=new Vector3(r*Steady.Cos(angle),y,r*Steady.Sin(angle));
            var farthest=corners[0];
            foreach(var v in corners)if(v.Dot(direction)>farthest.Dot(direction))farthest=v;
            points.Add(farthest);
        }
        return points.ToArray();
    }
}
