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
    private static readonly Color Bark = new("795339");
    private static readonly Color Wood = new("ae8053");

    public FloraShape(int seed) => _random = new System.Random(seed);
    private float Rand(float lo, float hi) => lo + (hi - lo) * (float)_random.NextDouble();
    private static Vector3 Dir(float a) => new(Cos(a), 0, Sin(a));
    private static Color Shade(Color c, float f) =>
        new(Clamp01(c.R * f), Clamp01(c.G * f), Clamp01(c.B * f));
    private static float Clamp01(float f) => Math.Clamp(f, 0f, 1f);

    public Mesh Create(Material material)
    {
        using var data = new Godot.Collections.Array();
        data.Resize((int)Mesh.ArrayType.Max);
        data[(int)Mesh.ArrayType.Vertex] = _vertices.ToArray();
        data[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
        data[(int)Mesh.ArrayType.Color] = _colors.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, data);
        mesh.SurfaceSetMaterial(0, material);
        return mesh;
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
    }

    public void Pine(Color shaded, Color bright, float height, float width)
    {
        Branch(Up * -.95f, Up * height * .91f, .26f, .047f, Bark, 8);
        for (int i = 0; i < 5; ++i)
        {
            var root = Dir(i * Tau / 5) * Rand(.38f,.72f);
            Branch(Up * .56f, root - Up * .16f, .13f,.07f, Bark, 4);
        }
        const int tiers = 6;
        for (int tier = 0; tier < tiers; ++tier)
        {
            float f = tier / (tiers - 1f);
            float rad = width * (1 - .64f * f) * Rand(.94f,1.09f);
            float y = height * (.205f + f * .596f);
            float h = height * (.318f - .119f * f);
            var tip = Up * (y + h) + Dir(tier) * .08f;
            var edge = shaded.Lerp(bright, .14f + f * .76f);
            var crest = shaded.Lerp(bright, .38f + f * .62f);
            var shadow = shaded.Darkened(.21f);
            int sides = tier < 3 ? 18 : 14;
            var foot = new Vector3[sides];
            var rib = new Vector3[sides];
            float twist = Rand(0,Tau);
            for (int i = 0; i < sides; ++i)
            {
                bool spike = i%2==0;
                Vector3 d = Dir(i * Tau / sides + twist);
                float w = Rand(.88f,1.11f);
                foot[i] = Up * (y + h * (spike ? Rand(-.19f,.04f) : Rand(.06f,.17f)))
                        + d * rad * w * (spike ? 1 : .78f);
                rib[i] = Up * (y + h * Rand(.38f,.58f)) + d * rad * (spike ? .63f : .50f);
                if (tier == 0 && spike)
                    Branch(Up * (y + h * .16f), foot[i] * .93f, .073f, .019f, Bark.Darkened(.24f), 4);
            }
            for (int i = 0; i < sides; ++i)
            {
                int j = (i+1)%sides;
                var outDir = foot[i] + foot[j];
                outDir.Y = 0;
                var hem = Shade(edge, Rand(.89f,1.1f));
                var mid = Shade(crest, Rand(.87f,1.11f));
                var high = tier == tiers - 1 ? Shade(bright,1.08f) : shaded;
                Tri(Up*y,foot[i],foot[j],shadow,shadow,shadow,-Up);
                Tri(foot[i],rib[i],foot[j],hem,mid,hem,outDir);
                Tri(foot[j],rib[i],rib[j],hem,mid,mid,outDir);
                Tri(rib[i],rib[j],tip,mid,mid,high,outDir);
            }
        }
    }

    // Irregular volumes with broad bevels. Rocks are squat with a sloping top.
    public void Blob(Vector3 center, Vector3 radius, Color dark, Color light, bool stone = false)
    {
        const int n = 7;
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
        }
    }

    public void Broadleaf(Color shadow, Color light)
    {
        var trunk = Bark.Lightened(.08f);
        Branch(Up * -.75f, new(.11f,3.92f,-.1f),.36f,.17f,trunk,7);
        for (int i=0; i<6; ++i)
        {
            var d = Dir(i * Tau / 6);
            var start = Up * Rand(1.7f, 2.8f);
            var elbow = start + Up + d * .82f;
            var target = d * Rand(1.18f,1.68f) + Up * Rand(4.1f,5f);
            Branch(start, elbow,.17f,.12f,trunk);
            Branch(elbow, target,.12f,.07f,trunk,5);
            Blob(target, new Vector3(1.45f,1.24f,1.55f)*Rand(.80f,1.1f), shadow,
                Shade(light,Rand(.81f,1.1f)));
            if ((i&1)==0)
                Blob(target * 1.18f - Up * .77f, new(.97f,.83f,1f),shadow,light);
        }
        Blob(new(.2f,5.57f,-.04f),new(1.81f,1.63f,1.75f),shadow,light);
    }

    public void Shrub()
    {
        for (int i=0; i<4; ++i)
            Blob(Dir(i * 2.4f) * .27f + Up*.23f, new Vector3(.39f,.48f,.39f)*Rand(.72f,1.24f),
                new("3f6342"),i%2==0 ? new Color("a6ad48") : new Color("84a444"));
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
        for (int i = 0; i < 14; ++i)
        {
            var d = Dir(i * 2.4f);
            var p = d * Rand(.035f,.303f);
            var w = d.Cross(Up) * Rand(.014f,.036f);
            var h = Up * (length * Rand(.55f,1.22f));
            var elbow = p + h * .56f + d * .043f;
            var tip = p + h + d * Rand(.04f,.20f);
            var mid = shade.Lerp(light, Rand(.16f,.54f));
            var baseCol = shade.Darkened(.24f);
            var high = Shade(light,Rand(.91f,1.05f));
            var low = p - Up * .105f;
            Tri(low - w,low + w,elbow - w * .69f,baseCol,baseCol,mid,d);
            Tri(low + w,elbow + w * .69f,elbow - w * .69f,baseCol,mid,mid,d);
            Tri(elbow - w * .69f,elbow + w * .69f,tip,mid,mid,high,d);
        }
    }

    public void Fern()
    {
        Color stem = new("4f7133"), leaf = new("7aa149"), light = new("a5bf50");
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
                    float width = .035f+.056f*Sin(t*Pi);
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
        Color leaf = new("6b8834"), center=new("eda92c");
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
