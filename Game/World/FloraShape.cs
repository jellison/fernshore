using Godot;
using System;
using System.Collections.Generic;
using static System.MathF;

/// <summary>Reusable low-poly models. Ring colors give bark, crowns and stones their own gradients.</summary>
internal sealed class FloraShape
{
    private readonly List<Vector3> _vertices = new();
    private readonly List<Vector3> _normals = new();
    private readonly List<Color> _colors = new();
    private readonly System.Random _random;
    private static readonly Vector3 Up = Vector3.Up;
    private static readonly Color Bark = new("67463b");
    private static readonly Color Wood = new("a77a4c");

    public FloraShape(int seed) => _random = new System.Random(seed);
    private float Rand(float lo, float hi) => lo + (hi - lo) * (float)_random.NextDouble();
    private static Vector3 Dir(float a) => new(Cos(a), 0, Sin(a));
    private static Color Shade(Color c, float f) =>
        new(Clamp01(c.R * f), Clamp01(c.G * f), Clamp01(c.B * f));
    private static float Clamp01(float f) => Math.Clamp(f, 0f, 1f);

    // All detail is local to the prototype. The placement RNG and the trunk
    // footprint used by navigation remain independent of leaves and roots.
    private readonly List<Vector3> _sprays = new();
    private readonly List<Vector2> _sprayUvs = new();
    private readonly List<Color> _sprayColors = new();

    public Mesh Create(Material material, Material leaves)
    {
        var mesh = new ArrayMesh();
        using var data = new Godot.Collections.Array();
        data.Resize((int)Mesh.ArrayType.Max);
        data[(int)Mesh.ArrayType.Vertex] = _vertices.ToArray();
        data[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
        data[(int)Mesh.ArrayType.Color] = _colors.ToArray();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, data);
        mesh.SurfaceSetMaterial(0, material);
        if (_sprays.Count > 0)
        {
            using var panels = new Godot.Collections.Array();
            panels.Resize((int)Mesh.ArrayType.Max);
            panels[(int)Mesh.ArrayType.Vertex] = _sprays.ToArray();
            panels[(int)Mesh.ArrayType.TexUV] = _sprayUvs.ToArray();
            panels[(int)Mesh.ArrayType.Color] = _sprayColors.ToArray();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, panels);
            mesh.SurfaceSetMaterial(1, leaves);
        }
        return mesh;
    }

    private void Drape(Vector3 start, Vector3 radial, float width, float drop, Color dye)
    {
        var span=radial.Cross(Up)*width;
        var end=start+radial*width*.56f-Up*drop;
        void Corner(Vector3 p,float u,float v)
        {
            _sprays.Add(p);
            _sprayUvs.Add(new(u,v));
            _sprayColors.Add(dye);
        }
        var left=start-span;
        var right=start+span;
        var tip=end+span*.82f;
        Corner(left,0,0); Corner(right,1,0); Corner(tip,1,1);
        Corner(left,0,0); Corner(tip,1,1); Corner(end-span*.82f,0,1);
    }

    private void Tri(Vector3 a, Vector3 b, Vector3 c, Color ca, Color cb, Color cc, Vector3 outward)
    {
        Vector3 normal = (c - a).Cross(b - a).Normalized();
        if (normal.Dot(outward) < 0)
        {
            (b,c)=(c,b);
            (cb,cc)=(cc,cb);
            normal = -normal;
        }
        _vertices.Add(a);
        _vertices.Add(b);
        _vertices.Add(c);
        _colors.Add(ca);
        _colors.Add(cb);
        _colors.Add(cc);
        _normals.Add(normal);
        _normals.Add(normal);
        _normals.Add(normal);
    }

    private void Branch(Vector3 a, Vector3 b, float bottom, float top, Color color, int sides = 6, bool capBase = false)
    {
        int first=_colors.Count;
        var axis = (b - a).Normalized();
        var u = (Abs(axis.Y) < .9f ? axis.Cross(Up) : axis.Cross(Vector3.Right)).Normalized();
        var v = axis.Cross(u);
        var end = color.Lerp(Wood,.26f);
        Vector3 Radial(int i) => u * Cos(i * Tau / sides) + v * Sin(i * Tau / sides);
        for (int i = 0; i < sides; ++i)
        {
            var d = Radial(i);
            var e = Radial(i+1);
            var low = Shade(color, Rand(.72f, .94f));
            var high = Shade(color, Rand(.92f, 1.08f));
            Tri(a + d * bottom, a + e * bottom, b + d * top, low,low,high,d+e);
            Tri(b + d * top, a + e * bottom, b + e * top, high,low,high,d+e);
            Tri(b, b + d * top, b + e * top, end,end,end,axis);
            if (capBase) Tri(a, a + d * bottom, a + e * bottom, end,end,end,-axis);
        }
        // Alpha is a per-face wood mask, independent of the underlying color.
        for (int i=first; i<_colors.Count; ++i) _colors[i]=new Color(_colors[i],0f);
    }

    private void Trunk(float width, float height, Color bark)
    {
        Branch(-Up*.67f,Up*.97f,width*1.49f,width,bark.Darkened(.14f),9);
        Branch(Up*.97f,Up*height,width,width*.41f,bark,9);
        for(int i=0;i<6;i++)
        {
            var d=Dir(i*Tau/6+Rand(-.18f,.18f));
            var knee=d*width*1.55f+Up*width*.45f;
            Branch(Up*width*2.65f+d*width*.45f,knee,width*.49f,width*.40f,bark,4);
            Branch(knee,d*width*Rand(2.1f,3.43f)-Up*.23f,width*.42f,.023f,bark,4);
        }
    }

    // Low broad blades folded along the midrib. Roots grow in the same
    // instance as the trunk, so clearing a tree also removes the undergrowth.
    private void Understory()
    {
        var shade = new Color("142f32");
        for (int i=0; i<3; i++)
        {
            var center=Dir(i*2.4f+Rand(-.42f,.42f))*Rand(.37f,.79f)-Up*.18f;
            var tip=i==1 ? new Color("a5a347") : new Color("468c64");
            for(int j=0;j<10;j++)
            {
                var d=Dir(j*2.4f+i);
                var s=d.Cross(Up)*Rand(.048f,.096f);
                var vein=center+d*Rand(.14f,.29f)+Up*Rand(.32f,.62f);
                var point=vein+d*Rand(.14f,.32f)+Up*Rand(-.18f,.18f);
                var c=Shade(tip,Rand(.65f,1.08f));
                var mid=c.Darkened(.31f);
                var a=vein-s-Up*.043f;
                var b=vein+s-Up*.058f;
                Tri(center,a,vein,shade,mid,c,Up);
                Tri(vein,a,point,c,mid,c,Up);
                Tri(center,vein,b,shade,mid,mid,Up);
                Tri(vein,point,b,mid,c,mid,Up);
            }
        }
    }

    public void Pine(Color shaded, Color bright, float height, float width)
    {
        Trunk(.244f,height*.94f,Bark);
        const int tiers=7;
        for(int tier=0;tier<tiers;tier++)
        {
            float t=tier/(tiers-1f);
            float r=width*(1.16f-.90f*t)*Rand(.91f,1.1f);
            float y=height*(.29f+t*.574f);
            float h=height*(.216f-.07f*t);
            float turn=Rand(0,Tau);
            var color=shaded.Lerp(bright,.11f+t*.79f);
            var peak=Up*(y+h)+Dir(turn)*.18f;
            var heart=Up*(y+.19f*h);
            var core=shaded.Darkened(.32f);
            int count=tier<4 ? 8 : 6;
            for(int j=0;j<count;j++)
            {
                var d=Dir(turn+Tau*j/count);
                var span=d.Cross(Up)*r*Rand(.32f,.52f);
                var point=Up*(y+Rand(-.19f,.12f)*h)+d*Rand(.79f,1.14f)*r;
                var fork=point.Lerp(peak,.25f);
                var l=fork-span-Up*h*.13f;
                var b=fork+span-Up*h*.18f;
                var sun=Shade(color,Rand(.94f,1.34f));
                Tri(peak,l,point,shaded,sun,color,d+Up);
                Tri(peak,point,b,shaded,color,sun,d+Up);
                Tri(heart,l,point,core,shaded,color,d-Up);
                Tri(heart,point,b,core,color,shaded,d-Up);
                if(tier<2)
                {
                    Branch(heart,point.Lerp(heart,.16f),.072f,.018f,Bark,4);
                    Drape(fork,d,r*.43f,h*.66f,sun);
                }
                if(tier<5)
                {
                    var spur=point+span*.38f+d*r*.17f;
                    Tri(fork,point,spur,shaded,color,sun,d+Up);
                    Tri(fork,spur,b,shaded,sun,color,d+Up);
                }
            }
        }
        Understory();
    }

    // Irregular volumes with broad bevels. Rocks are squat with a sloping top.
    public void Blob(Vector3 center, Vector3 radius, Color dark, Color light, bool stone = false)
    {
        int start=_vertices.Count;
        int n = stone ? 9 : 7;
        float yaw = Rand(0,Tau);
        var lo = new Vector3[n];
        var belt = new Vector3[n];
        var hi = new Vector3[n];
        Vector3 P(float x, float y, float z) => center + new Vector3(x, y, z) * radius;
        Vector3 peak = P(.06f,1,-.11f);
        Vector3 basePt = P(-.15f,-1,.1f);
        for (int i = 0; i < n; ++i)
        {
            float a = i * Tau / n + yaw + Rand(-.11f,.11f);
            var dir = Dir(a) * Rand(.88f,1.12f);
            lo[i] = center + (dir * (stone ? .94f : .73f) - Up * Rand(.5f,.84f)) * radius;
            belt[i] = center + (dir + Up * Rand(-.12f,.27f)) * radius;
            var u = Dir(a + (stone ? .05f : .29f)) * Rand(.51f,.8f);
            hi[i] = center + (u + Up * Rand(.52f,.92f)) * radius;
        }
        Color mid = dark.Lerp(light,.47f);
        for (int i = 0; i < n; i++)
        {
            int j=(i+1)%n;
            var d=Shade(dark,Rand(.94f,1.06f));
            var m=Shade(mid,Rand(.84f,1.12f));
            var l=Shade(light,Rand(.84f,1.06f));
            var dir = belt[i]+belt[j]-2*center;
            Tri(basePt,lo[i],lo[j],d,d,d,-Up);
            Tri(lo[i],belt[i],lo[j],d,m,d,dir);
            Tri(lo[j],belt[i],belt[j],d,m,m,dir);
            Tri(belt[i],belt[j],hi[i],m,m,l,dir);
            Tri(hi[i],belt[j],hi[j],l,m,l,dir);
            Tri(hi[i],hi[j],peak,l,l,light,Up);
            if(stone || (i&1)!=0) continue;
            // Terminal leaf fans catch small patches of light at the canopy edge.
            var outwards=(belt[i]-center).Normalized();
            var across=outwards.Cross(Up).Normalized();
            var shoulder=belt[i].Lerp(hi[i],Rand(.23f,.68f));
            var fan=shoulder+radius*(outwards*.17f+Up*.045f);
            var glow=Shade(light,Rand(.76f,1.0f));
            for(int sign=-1;sign<=1;sign+=2){
                var corner=shoulder+radius*(across*(.23f*sign)-Up*.12f);
                var end=fan+radius*(across*(.13f*sign)-Up*Rand(.09f,.27f));
                Tri(hi[i],corner,fan,l,m,glow,outwards);
                Tri(fan,corner,end,glow,m,glow,Up+outwards);
                Tri(shoulder,corner,end,d,d,m,-Up);
            }
        }
        // Preserve the silhouette, blend hard planes within each crown.
        if (!stone) for (int i=start; i<_vertices.Count; i++){
            var radial=((_vertices[i]-center) / radius).Normalized();
            _normals[i]=_normals[i].Lerp(radial,.63f).Normalized();
        }
    }

    public void Broadleaf(Color shadow, Color light)
    {
        var trunk = Bark.Lightened(.066f);
        Trunk(.337f,6.78f,trunk);
        for (int i=0; i<6; ++i)
        {
            var d=Dir(i*2.4f);
            var start=Up*(2.52f+i*.59f);
            var elbow=start+Up*Rand(.72f,1.23f)+d*1.16f;
            var target=elbow+Dir(i*2.4f+.34f)*Rand(.9f,1.62f)+Up*Rand(.51f,1.2f);
            Branch(start,elbow,.15f,.105f,trunk,5);
            Branch(elbow,target,.117f,.057f,trunk,4);
            var tone=Shade(light,Rand(.72f,1.14f));
            var size=Rand(1.58f,2.21f);
            Blob(target,new Vector3(1,.74f,.96f)*size,shadow,tone);
            var fork=elbow+d.Cross(Up)*.83f+Up*1.28f;
            Branch(elbow,fork,.079f,.025f,trunk,4);
            Blob(fork,new(1.11f,1.04f,1.26f),shadow,light);
            for(int j=0;j<7;j++)
            {
                var dir=Dir(j*Tau/7f+i);
                var root=target+dir*size*.74f;
                Drape(root,dir,size*.53f,size*Rand(.83f,1.36f),tone);
            }
        }
        Blob(Up*8.28f,new(2.15f,1.95f,2.09f),shadow,light);
        Understory();
        // Small shelves grow through the bark on one side of broadleaf trees.
        // Reuse the trunk batch, its cover mask and the same collision footprint.
        float face=Rand(0,Tau);
        for(int k=0;k<4;k++)
        {
            var d=Dir(face+.39f*Sin(4*k));
            var heart=d*.363f+Up*(.47f+.125f*k);
            var r=k==1?.226f:Rand(.112f,.181f);
            Color lip=new("e9bf7d"), cap=new("b65a28"), underside=new("603425");
            Vector3 Rim(int i)=>heart+Dir(face+(i-3)*.55f)*r+Up*(r*.087f*Cos(4*i+k));
            for(int i=0;i<6;i++)
            {
                var a=Rim(i);
                var b=Rim(i+1);
                var c=heart+Up*.067f;
                var e=a.Lerp(c,.26f);
                var f=b.Lerp(c,.26f);
                Tri(heart-Up*.04f,b,a,underside,cap,cap,-Up);
                Tri(a,b,e,lip,lip,cap,Up);
                Tri(b,f,e,lip,cap,cap,Up);
                Tri(e,f,c,cap,cap,underside,Up);
            }
        }
    }

    public void Shrub()
    {
        for (int i=0; i<4; ++i)
            Blob(Dir(i * 2.4f) * .27f + Up*.23f, new Vector3(.39f,.48f,.39f)*Rand(.72f,1.24f),
                new("173a39"),i%2==0 ? new Color("46734c") : new Color("568359"));
    }

    public void Pebbles()
    {
        for (int i=0; i<4; ++i)
            Blob(Dir(i*1.77f) * Rand(.08f,.2f), new Vector3(.14f,.09f,.10f) * Rand(.26f,1.18f),
                new("68604e"),new("c5b799"),true);
    }

    public void Log()
    {
        Branch(new(-1.08f,-.01f,0),new(.9f,.08f,.12f),.16f,.087f,new("b7916c"),7,capBase:true);
        Branch(new(-.46f,.01f,.03f),new(-.14f,.24f,-.2f),.085f,.038f,new("af8c66"),6);
        Branch(new(-.14f,.24f,-.2f),new(-.11f,.29f,-.38f),.038f,.023f,new("bd9867"),5);
        Branch(new(.17f,.01f,.04f),new(.64f,.05f,.44f),.062f,.035f,new("d3b78d"),5);
    }

    public void Grass(Color shade, Color light, float length)
    {
        for (int i = 0; i < 12; ++i)
        {
            var d = Dir(i * 2.4f + Rand(-.36f,.36f));
            var p = d * Rand(.015f,.36f);
            var w = d.Cross(Up) * Rand(.017f,.036f);
            var h = Up * (length * Rand(.49f,1.25f));
            var elbow = p + h * .58f + d * .039f;
            var tip = p + h + d * Rand(.081f,.28f) + new Vector3(.056f,0,.013f);
            var mid = shade.Lerp(light, Rand(.16f,.54f));
            var baseCol = shade.Darkened(.41f);
            var high = Shade(light,Rand(.91f,1.05f));
            var low = p - Up * .105f;
            Tri(low - w,low + w,elbow - w * .69f,baseCol,baseCol,mid,d);
            Tri(low + w,elbow + w * .69f,elbow - w * .69f,baseCol,mid,mid,d);
            Tri(elbow - w * .69f,elbow + w * .69f,tip,mid,mid,high,d);
        }
        // A few dry leaves below the blades share their batch and culling.
        for(int i=0;i<3;i++)
        {
            var d=Dir(Rand(0,Tau));
            var p=d*Rand(.02f,.25f)+Up*.023f;
            var v=Dir(Rand(0,Tau))*Rand(.11f,.21f);
            var side=v.Cross(Up)*.195f;
            var mid=p+v*.5f+Up*.014f;
            var c=i==0 ? new Color("c98a43") : new Color("a05938");
            var edge=c.Darkened(.38f);
            Tri(p,mid-side,p+v,edge,c,c,Up);
            Tri(p,p+v,mid+side,edge,c,edge,Up);
        }
    }

    public void Fern()
    {
        Color stem = new("264540"), leaf = new("478864"), light = new("98ab52");
        for (int i=0; i<9; ++i)
        {
            var d=Dir(i*2.4f);
            float length = Rand(.36f,.65f), rise = Rand(.33f,.6f);
            var side=d.Cross(Up);
            Vector3 Rib(float t) => length*t*d + Up*(rise*(1.42f*t-.74f*t*t)+.11f*Sin(t*Pi)-.04f);
            for (int n = 0; n<6; ++n)
            {
                float t = n/6f;
                var p=Rib(t);
                var q=Rib(t+1/6f);
                var w=side * .012f;
                Tri(p-w,p+w,q-w,stem,stem,leaf,Up);
                Tri(p+w,q-w,q+w,stem,leaf,leaf,Up);
                if (n > 0)
                {
                    float width = .041f+.093f*Sin(t*Pi);
                    for (int sign=-1;sign<=1;sign+=2)
                    {
                        var tip = p + d * .112f + side * sign * width + Up*.016f;
                        Tri(p, tip, q, leaf,light,leaf, Up);
                    }
                }
            }
        }
    }

    private const float Pi = MathF.PI;

    public void Flowers(Color blossom)
    {
        Color leaf = new("49613b"), center=new("eda92c");
        for (int i=0; i<4; ++i)
        {
            var d=Dir(i*2.4f);
            var stem = d*Rand(.06f,.19f);
            var crown = stem + d * .08f + Up * Rand(.23f,.49f);
            var w=d.Cross(Up)*.011f;
            Tri(stem-w-Up*.1f,stem+w-Up*.1f,crown-w,leaf,leaf,leaf,d);
            Tri(stem+w-Up*.1f,crown-w,crown+w,leaf,leaf,leaf,d);
            Tri(stem+Up*.1f,stem+d*.13f+Up*.22f,crown,leaf,leaf,leaf,Up);
            var normal = (d * .5f + Up).Normalized();
            var rib = normal.Cross(d).Normalized();
            var cross = normal.Cross(rib);
            Vector3 Petal(float a) => rib * Cos(a) + cross * Sin(a);
            for (int j=0; j<6; j++)
            {
                float a=j*Tau/6;
                var u=Petal(a);
                Tri(crown,crown+u*.021f,crown+Petal(a+Tau/6)*.021f,center,center,center,normal);
                var root = crown + u * .009f;
                var tip = crown + u*.062f + normal*.013f;
                var breadth = normal.Cross(u)*.026f;
                var mid = root.Lerp(tip,.66f);
                Tri(root,mid+breadth,mid-breadth,blossom,blossom,blossom,normal);
                Tri(mid+breadth,tip,mid-breadth,blossom,blossom,blossom,normal);
            }
        }
    }
}
