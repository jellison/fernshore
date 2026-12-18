using System;
using System.Collections.Generic;
using Godot;

/// <summary>Local X runs along the snap line. Each span is a single shared mesh.</summary>
public static class Timber
{
    private static readonly Dictionary<(float, bool, bool), ArrayMesh> Spans = new();
    private static readonly Dictionary<Color, StandardMaterial3D> Ghosts = new();

    public static Node3D Make(float width, bool gate, bool open, Color? preview = null)
    {
        var key = (width, gate, gate && open);
        if (!Spans.TryGetValue(key, out var mesh))
        {
            var builder = new Builder();
            if (gate) builder.Gate(width, open);
            else builder.Stockade(width);
            Spans[key] = mesh = builder.Finish();
        }
        var model = new MeshInstance3D { Mesh = mesh, Name = gate ? "Gate" : "Palisade" };
        if (preview is Color tint)
        {
            if (!Ghosts.TryGetValue(tint, out var material))
            {
                material = new StandardMaterial3D
                {
                    AlbedoColor = new Color(tint, MathF.Min(.55f, tint.A)),
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    EmissionEnabled = true,
                    Emission = new Color(tint, 1),
                    EmissionEnergyMultiplier = .52f,
                    Roughness = 1,
                };
                // Most users alternate between two tints. Bound this for animated previews.
                if (Ghosts.Count == 8) Ghosts.Clear();
                Ghosts[tint] = material;
            }
            model.MaterialOverride = material;
            model.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }
        return model;
    }

    private sealed class Builder
    {
        private readonly List<Vector3> _points = new();
        private readonly List<Vector3> _normals = new();
        private readonly List<Color> _colors = new();
        private readonly List<int> _indices = new();

        private static readonly Color[] Cedar =
        {
            new("9c603c"), new("ad764b"), new("925435"), new("bf8952"),
            new("b57144"), new("985b39"), new("ae7241"), new("905738")
        };
        private static readonly Color Sapwood = new("d7985b"), Rail = new("70432f");
        private static readonly Color Leather = new("4b342b"), Iron = new("38454a");
        private static readonly Color Teal = new("27736e"), Flax = new("deb272");
        private static readonly Color Saffron = new("e49631"), Brass = new("dda651");
        private static readonly int[] Sides = { -1, 1 };

        public ArrayMesh Finish()
        {
            using var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = _points.ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
            arrays[(int)Mesh.ArrayType.Color] = _colors.ToArray();
            arrays[(int)Mesh.ArrayType.Index] = _indices.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            mesh.SurfaceSetMaterial(0, new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true,
                Roughness = .86f, MetallicSpecular = .22f
            });
            return mesh;
        }

        // Accept either input winding and emit clockwise triangles as viewed from outside.
        private void Face(Vector3 outward, Color paint, params Vector3[] ring)
        {
            var n = (ring[1] - ring[0]).Cross(ring[2] - ring[0]).Normalized();
            bool reverse = n.Dot(outward) > 0;
            if (!reverse) n = -n;
            int first = _points.Count;
            foreach (var p in ring)
            {
                _points.Add(p);
                _normals.Add(n);
                _colors.Add(paint);
            }
            for (int i = 2; i < ring.Length; i++)
            {
                _indices.Add(first);
                _indices.Add(first + (reverse ? i : i - 1));
                _indices.Add(first + (reverse ? i - 1 : i));
            }
        }

        // An octagonal section with broad faces to catch the light on hand-hewn edges.
        private static Vector3[] Ring(Vector3 c, Vector3 u, Vector3 v, float bevel) =>
            new[] { c-u+v*(1-bevel), c-u*(1-bevel)+v, c+u*(1-bevel)+v, c+u+v*(1-bevel),
                    c+u-v*(1-bevel), c+u*(1-bevel)-v, c-u*(1-bevel)-v, c-u-v*(1-bevel) };

        private void SidesOf(Vector3[] a, Vector3[] b, Vector3 center, Color paint)
        {
            for (int i = 0; i < a.Length; i++)
            {
                int j = (i+1) % a.Length;
                var normalHint = (a[i]+a[j]+b[i]+b[j]) * .25f - center;
                Face(normalHint, (i & 1) == 0 ? paint.Lightened(.06f) : paint, a[i], a[j], b[j], b[i]);
            }
        }

        private void Beam(Vector3 start, Vector3 end, float width, float depth, Color paint, float bevel = .18f)
        {
            var axis = (end - start).Normalized();
            var u = new Vector3(axis.Y, -axis.X, 0) * (width * .5f);
            var v = Vector3.Back * (depth * .5f);
            var a = Ring(start,u,v,bevel);
            var b = Ring(end,u,v,bevel);
            SidesOf(a,b,(start+end)*.5f,paint);
            Face(-axis,paint,a);
            Face(axis,paint,b);
        }

        private void Post(float x, float bottom, float top, float width, float depth, Color paint) =>
            Beam(new Vector3(x,bottom,0),new Vector3(x,top,0),width,depth,paint);

        // Tapered splits in the flat, axe-cut faces of the boards.
        private void Grain(float x, float depth, float spacing, int index, float limit, Color paint)
        {
            foreach (int sign in Sides)
            {
                var outward = Vector3.Back * sign;
                for (int s = 0; s < 4; s++)
                {
                    int k = index*13+s*7;
                    float y = .07f + k%9*.095f;
                    float len = MathF.Min(limit-y, .31f+(k*7%8)*.12f);
                    float px = x + (s-1.5f) * spacing * .153f;
                    Vector3 p = new(px,y,(depth+.001f)*sign);
                    Face(outward, s%2 == 0 ? paint.Darkened(.16f) : paint.Lightened(.075f),
                        p,p+new Vector3(.009f,.22f,0),p+new Vector3(.004f,len,0));
                }
            }
        }

        private void Fastener(float x, float y, float z, float radius, Color paint)
        {
            var tip = new Vector3(x,y,z+MathF.Sign(z)*radius*.35f);
            var baseRing = new Vector3[6];
            for (int i = 0; i < 6; i++)
            {
                float angle = i*Mathf.Tau/6;
                baseRing[i] = new Vector3(x+MathF.Cos(angle)*radius,y+MathF.Sin(angle)*radius,z);
            }
            for (int i = 0; i < 6; i++)
                Face(Vector3.Back * z, paint, baseRing[i], baseRing[(i+1)%6], tip);
        }

        public void Stockade(float width)
        {
            int count = Math.Max(3, (int)MathF.Round(width/.245f));
            float spacing = width/count, half = width/2;
            var rand = new Random(63);
            for (int i = 0; i < count; i++)
            {
                float x = (i+.5f)*spacing - half;
                float depth = .084f + rand.NextSingle()*.009f;
                float y = 1.83f + rand.NextSingle()*.07f;
                if (i == 2) y = 1.9f;
                var c = new Vector3(x, 0, 0);
                var radius = Vector3.Right*(spacing*.5f-.001f);
                var front = Vector3.Back * depth;
                var baseRing = Ring(c-Vector3.Up*.42f,radius,front,.32f);
                var topRing = Ring(c+Vector3.Up*y,radius,front,.32f);
                var tip = c+new Vector3(rand.NextSingle()*.046f-.023f,y+.16f+rand.NextSingle()*.09f,0);
                if (i == 2) tip.Y = 2.15f;
                var cap = Ring(tip,radius*.29f,front*.21f,.32f);
                Color paint = Cedar[i%Cedar.Length];
                SidesOf(baseRing,topRing,c+Vector3.Up*.6f,paint);
                SidesOf(topRing,cap,(c+Vector3.Up*y+tip)*.5f,Sapwood.Lerp(paint,.2f));
                Face(Vector3.Down, paint, baseRing);
                Face(Vector3.Up, Sapwood, cap);
                Grain(x,depth,spacing,i+1,y-.05f,paint);
            }
            foreach (int side in Sides)
            foreach (float h in new[]{.46f,1.51f})
            {
                float z = side*.113f;
                Beam(new(-half,h,z),new(half,h,z),.14f,.06f,Rail);
                foreach (int edge in Sides)
                {
                    float x = edge*(half-spacing*.53f);
                    foreach (int winding in Sides)
                        Beam(new(x-.058f,h-.094f*winding,side*.152f),
                            new(x+.058f,h+.094f*winding,side*.152f),
                            .032f,.03f,winding>0 ? Flax : Flax.Darkened(.18f),.55f);
                }
                Fastener(-spacing*.5f,h,side*.144f,.023f,Iron);
                Fastener(spacing*.5f,h,side*.144f,.023f,Iron);
            }
        }

        private void Pennant(float x, int side)
        {
            // A sun-colored hanging swallowtail with a turquoise lozenge.
            Vector3 front = Vector3.Back*side;
            Vector3 At(float dx, float y, float depth) => new(x+dx,y,depth*side);
            Face(front,Saffron,At(-.106f,3.19f,.144f),At(.106f,3.19f,.144f),
                At(.106f,2.71f,.156f),At(-.106f,2.71f,.156f));
            Face(front,Saffron,At(-.106f,2.71f,.156f),At(0,2.71f,.156f),At(-.106f,2.5f,.161f));
            Face(front,Saffron,At(.106f,2.71f,.156f),At(0,2.71f,.156f),At(.106f,2.5f,.161f));
            Face(front,Teal,At(-.082f,2.94f,.157f),At(0,3.09f,.157f),
                At(.082f,2.94f,.157f),At(0,2.79f,.157f));
            Face(front,Flax,At(-.039f,2.94f,.159f),At(0,3.016f,.159f),
                At(.039f,2.94f,.159f),At(0,2.864f,.159f));
        }

        private void Gatepost(float x)
        {
            Post(x,-.42f,3.45f,.25f,.25f,Rail);
            Grain(x,.125f,.22f,7,2.57f,Rail);
            Post(x,-.42f,.28f,.264f,.27f,Leather);
            Post(x,.25f,.32f,.27f,.285f,Iron);
            Post(x,3.15f,3.38f,.27f,.309f,Teal);
            Post(x,3.35f,3.39f,.27f,.314f,Brass);
            foreach (var y in new[]{.49f,2.19f})
            {
                Post(x,y-.12f,y+.12f,.266f,.27f,Leather);
                for(int i = -1; i <= 1; i++)
                    Post(x,y+i*.042f-.017f,y+i*.042f+.017f,.27f,.29f,
                        i == 0 ? Flax : Flax.Darkened(.11f));
            }
            foreach (int side in Sides)
            {
                Pennant(x,side);
                Fastener(x,3.25f,side*.156f,.038f,Brass);
                Fastener(x,.14f,side*.136f,.035f,Iron);
            }
        }

        public void Gate(float width, bool open)
        {
            foreach (int leaf in Sides)
            {
                Gatepost(leaf*(width*.5f-.135f));
                if (open) continue;
                float outer = width*.5f-.276f, inner = .014f;
                int count = Math.Max(2,(int)MathF.Ceiling((outer-inner)/.215f));
                float spacing = (outer-inner)/count;
                for(int i=0; i<count; i++)
                {
                    float x = leaf*(inner+spacing*(i+.5f));
                    float h = 2.18f+.204f*i/(count-1);
                    var wood = Cedar[(i*3+1)%Cedar.Length];
                    Post(x,-.42f,h,spacing-.003f,.133f,wood);
                    Grain(x,.0665f,spacing,i+1,h-.09f,wood);
                }
                foreach (int side in Sides)
                {
                    float a = leaf*inner, b = leaf*outer;
                    float z = side*.089f;
                    Beam(new(b-.065f*leaf,.46f,z),new(a+.065f*leaf,1.99f,z),.14f,.064f,Rail);
                    foreach (var h in new[]{.37f,2.055f})
                    {
                        Beam(new(a,h,side*.107f),new(b,h,side*.107f),.168f,.087f,Rail);
                        Beam(new(a,h+.042f,side*.153f),new(b,h+.042f,side*.153f),
                            .035f,.017f,Flax,.42f);
                        foreach (float offset in new[]{.06f,outer*.67f,outer-.10f})
                            Fastener(leaf*offset,h-.018f,side*.152f,.03f,Brass);
                    }
                    Beam(new(.076f*leaf,.46f,z), new(.076f*leaf,1.968f,z),.108f,.095f,Teal);
                    Beam(new(.076f*leaf,1.06f,side*.14f),
                        new(.076f*leaf,1.36f,side*.14f),.096f,.014f,Iron);
                    Fastener(.076f*leaf,1.21f,side*.148f,.039f,Brass);
                }
            }
        }
    }
}
