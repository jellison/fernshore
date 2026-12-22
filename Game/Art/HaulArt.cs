using System.Collections.Generic;
using Godot;
using static System.MathF;

/// <summary>One vertex-painted surface per object, including its bindings and fittings.</summary>
public static class HaulArt
{
    private static ArrayMesh stockpile;

    public static Node3D Stockpile()
    {
        if (stockpile == null)
        {
            var art = new Carver();
            art.Store();
            stockpile = art.Finish();
        }
        return new MeshInstance3D { Name = "TimberStore", Mesh = stockpile };
    }

    private sealed class Carver
    {
        private readonly List<Vector3> _points = new(), _normals = new();
        private readonly List<Color> _colors = new();
        private readonly List<Vector2> _grain = new();
        private static readonly Color Bark = new("66432e"), Cedar = new("ab5c33"),
            Leather = new("4a2d22"), Flax = new("cba977"), Teal = new("206462"), Brass = new("e9aa50");
        private static readonly int[] Both = { -1, 1 };
        private static readonly Vector3 Up = Vector3.Up, X = Vector3.Right, Z = Vector3.Back;

        public ArrayMesh Finish()
        {
            using var data = new Godot.Collections.Array();
            data.Resize((int)Mesh.ArrayType.Max);
            data[(int)Mesh.ArrayType.Vertex] = _points.ToArray();
            data[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
            data[(int)Mesh.ArrayType.Color] = _colors.ToArray();
            data[(int)Mesh.ArrayType.TexUV]=_grain.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, data);
            mesh.SurfaceSetMaterial(0, Carpentry.Finish());
            return mesh;
        }

        private void Tri(Vector3 a, Vector3 b, Vector3 c, Color col, Vector3 outwards)
        {
            Vector3 normal = (c - a).Cross(b - a).Normalized();
            if (normal.Dot(outwards) < 0)
            {
                (b, c) = (c, b);
                normal = -normal;
            }
            _points.Add(a); _points.Add(b); _points.Add(c);
            _normals.Add(normal); _normals.Add(normal); _normals.Add(normal);
            _colors.Add(col); _colors.Add(col); _colors.Add(col);
            for(int k=0;k<3;k++)_grain.Add(Carpentry.Plain);
        }

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col, Vector3 outwards)
        {
            Tri(a, b, c, col, outwards);
            Tri(a, c, d, col, outwards);
        }

        private void Box(Vector3 center, Vector3 size, Color color)
        {
            var half = size * .5f;
            foreach (int sign in Both)
            {
                void Face(Vector3 normal, Vector3 u, Vector3 v)
                {
                    var p = center + half * normal * sign;
                    Quad(p - u - v, p + u - v, p + u + v, p - u + v, color, normal * sign);
                }
                Face(X, half * Up, half * Z);
                Face(Up, half * X, half * Z);
                Face(Z, half * X, half * Up);
            }
        }

        // Rounded ends and a taper keep soft canvas bags distinct from the rigid tool chest.
        // Timber has dark bark, staggered flecks and fresh cut heartwood on both ends.
        // Simple poles use the same sweep for leather ties, knots and hardware.
        private void Pole(Vector3 a, Vector3 b, float radius, Color paint, bool timber = false, float taper = 1)
        {
            var axis = (b - a).Normalized();
            var rim = axis.Cross(Abs(axis.Y) > .9f ? X : Up).Normalized() * radius;
            int count = timber ? 11 : 6;
            for (int i = 0; i < count; i++)
            {
                var u = rim.Rotated(axis, Tau * i / count);
                var v = rim.Rotated(axis, Tau * (i + 1) / count);
                var n = (u + v).Normalized();
                var shade = timber ? paint.Darkened(.08f * (1 + Sin(i * 5.04f + a.Z))) : paint;
                Quad(a + u, a + v, b + v * taper, b + u * taper, shade, n);
                if(timber)
                {
                    // Follow each pole from cut to cut, independent of its tilt.
                    int strip=1+i%(Carpentry.Strips-1);
                    for(int k=_points.Count-6;k<_points.Count;k++)
                    {
                        var p=_points[k];
                        bool nearEnd=p==a+u||p==a+v;
                        bool left=p==a+u||p==b+u*taper;
                        _grain[k]=new((strip+(left?.135f:.865f))/Carpentry.Strips,nearEnd?.01f:.99f);
                    }
                }
                if (!timber)
                {
                    Tri(a, a + u, a + v, paint, -axis);
                    Tri(b, b + u * taper, b + v * taper, paint, axis);
                    continue;
                }
                var start = a + u.Lerp(v, .42f) + n * .0012f;
                var end = b + u.Lerp(v, .42f) * taper + n * .0012f;
                var notch = start.Lerp(end, i % 3 * .11f);
                Tri(notch, notch + (v - u) * .34f, start.Lerp(end, .79f + .17f * Cos(i)), shade.Lightened(.11f), n);
                void Cut(Vector3 p, float s, Vector3 dir)
                {
                    var r = u * s; var t = v * s;
                    Quad(p + r, p + t, p + t * .86f, p + r * .86f, Bark, dir);
                    Quad(p + r * .86f, p + t * .86f, p + t * .63f, p + r * .63f, new("e4b478"), dir);
                    Quad(p + r * .63f, p + t * .63f, p + t * .53f, p + r * .53f, new("b87d44"), dir);
                    Tri(p, p + r * .53f, p + t * .53f, new("d69859"), dir);
                }
                Cut(a, 1, -axis);
                Cut(b, taper, axis);
            }
        }

        private void Cord(float radius, Color col, params Vector3[] points)
        {
            for (int i = 1; i < points.Length; i++)
                Pole(points[i - 1], points[i], radius, col);
        }

        public void Store()
        {
            // An open crib of four rows of logs, flanked by a cedar tool chest.
            foreach (int end in Both)
            {
                float z = end * .411f;
                Box(new(-.46f, .024f, z), new(1.56f, .19f, .15f), Bark);
                foreach (float x in new[] { -1.164f, .244f })
                {
                    Pole(new(x, -.13f, z), new(x, 1.24f, z), .068f, Cedar);
                    for (int i = 0; i < 3; i++)
                        Pole(new(x, 1.04f + i * .032f, z), new(x, 1.068f + i * .032f, z), .077f, Flax);
                }
            }
            for (int row = 0; row < 4; row++)
                for (int k = 0; k < 5 - row % 2; k++)
                {
                    float x = -.46f + (k - 2 + (row % 2) * .5f) * .254f;
                    float y = .241f + row * .221f;
                    Pole(new(x, y, -.59f), new(x, y, .585f + .058f * Cos(5 * k + row)),
                        .126f, (row + k) % 2 == 1 ? Cedar : Bark, true);
                }
            const float mid = .81f;
            foreach (int side in Both)
                Box(new(mid + side * .318f, .037f, .054f), new(.11f, .24f, .92f), Bark);
            for (int i = 0; i < 4; i++)
                Box(new(mid, .222f + i * .134f, .054f), new(.82f, .13f, .94f), Cedar.Darkened(.045f * i));
            Box(new(mid, .685f, .054f), new(.87f, .054f, .98f), Leather);
            Box(new(mid, .76f, .054f), new(.845f, .128f, .96f), Teal);
            foreach (int side in Both)
            {
                float x = mid + side * .278f;
                Box(new(x, .839f, .054f), new(.075f, .034f, .989f), Bark);
                foreach (int end in Both)
                {
                    float z = .054f + end * .49f;
                    Box(new(x, .485f, z), new(.075f, .714f, .037f), Leather);
                    foreach (float y in new[] { .212f, .583f, .763f })
                        Pole(new(x, y, z), new(x, y, z + end * .026f), .017f, Brass);
                }
            }
            Box(new(mid, .657f, .559f), new(.146f, .22f, .032f), Brass);
            Box(new(mid, .628f, .582f), new(.069f, .052f, .052f), Leather);
            foreach (int side in Both)
                Cord(.017f, Flax, new(mid + side * .42f, .54f, -.09f), new(mid + side * .48f, .439f, -.058f),
                    new(mid + side * .48f, .439f, .152f), new(mid + side * .42f, .54f, .184f));
        }
    }
}
