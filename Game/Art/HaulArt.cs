using System;
using System.Collections.Generic;
using Godot;
using static System.MathF;

/// <summary>One vertex-painted surface per object, including its bindings and fittings.</summary>
public static class HaulArt
{
    private static readonly Dictionary<string, ArrayMesh> Library = new();

    private static ArrayMesh Shape(string id, Action<Carver> draw)
    {
        if (Library.TryGetValue(id, out var mesh)) return mesh;
        var art = new Carver();
        draw(art);
        return Library[id] = art.Finish();
    }

    public static Node3D Windfall(int variant, bool shore = false)
    {
        int shape = (int)((uint)variant % 3);
        return new MeshInstance3D {
            Name = "Windfall", Mesh = shore ? Shape("Shore" + shape, b => b.Beached(shape))
                : Shape("Windfall" + shape, b => b.Trunks(shape)),
            VisibilityRangeEnd = 95, VisibilityRangeEndMargin = 5
        };
    }

    public static Node3D Stockpile() => new MeshInstance3D {
        Name = "TimberStore", Mesh = Shape("Store", b => b.Store())
    };

    internal static ArrayMesh Panniers(bool harness, int bundles) =>
        Shape((harness ? "Harness" : "Load") + bundles, b => b.Carrier(harness, bundles));

    private sealed class Carver
    {
        private readonly List<Vector3> _points = new(), _normals = new();
        private readonly List<Color> _colors = new();
        private static readonly Color Bark = new("66432e"), Cedar = new("986641"), Ochre = new("c48a46"),
            Leather = new("4a2d22"), Flax = new("cba977"), Teal = new("436765"), Brass = new("be9255");
        private static readonly int[] Both = { -1, 1 };
        private static readonly Vector3 Up = Vector3.Up, X = Vector3.Right, Z = Vector3.Back;

        public ArrayMesh Finish()
        {
            using var data = new Godot.Collections.Array();
            data.Resize((int)Mesh.ArrayType.Max);
            data[(int)Mesh.ArrayType.Vertex] = _points.ToArray();
            data[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
            data[(int)Mesh.ArrayType.Color] = _colors.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, data);
            mesh.SurfaceSetMaterial(0, new StandardMaterial3D {
                VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true,
                Roughness = .87f, MetallicSpecular = .13f
            });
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
        private void Satchel(Vector3 center, Vector3 size, Color color)
        {
            var half = size * .5f;
            Vector3 Corner(int i, float height, float scale)
            {
                float angle = (i + .5f) * Tau / 12;
                static float Round(float t) => CopySign(Pow(Abs(t), .42f), t);
                return center + half * new Vector3(Round(Cos(angle)) * scale, height, Round(Sin(angle)) * scale);
            }
            for (int i = 0; i < 12; i++)
            {
                var normal = Corner(i, 0, 1) + Corner(i + 1, 0, 1) - 2 * center;
                var bottom = Corner(i, -1, .86f);
                var top = Corner(i, 1, .93f);
                Quad(bottom, Corner(i + 1, -1, .86f), Corner(i + 1, -.75f, 1), Corner(i, -.75f, 1),
                    color.Darkened(.13f), normal);
                Quad(Corner(i, -.75f, 1), Corner(i + 1, -.75f, 1), Corner(i + 1, .72f, 1), Corner(i, .72f, 1),
                    color, normal);
                Quad(top, Corner(i + 1, 1, .93f), Corner(i + 1, .72f, 1), Corner(i, .72f, 1), color, normal);
                Tri(center + Up * half.Y, top, Corner(i + 1, 1, .93f), color, Up);
                Tri(center - Up * half.Y, bottom, Corner(i + 1, -1, .86f), color, -Up);
            }
        }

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

        // Two sun-bleached trunks, each worth two timber. The fork rises above
        // the grass so these read differently from loose sticks and small plants.
        public void Beached(int variant)
        {
            float skew = .12f * (variant - 1);
            Color ash = new("aa8d6e"), salt = new("c3a583");
            Pole(new(-1.08f, .19f, -.12f), new(.92f, .17f, -.24f + skew), .21f, ash, true, .88f);
            Pole(new(-.75f, .19f, .33f + skew), new(1.10f, .18f, .18f), .2f, Cedar, true, .94f);
            Pole(new(-.40f, .21f, -.15f), new(-.12f, .67f, -.23f), .112f, ash, true, .74f);
            Pole(new(-.22f, .51f, -.2f), new(-.44f, .75f, -.32f), .058f, salt, true, .55f);
            Pole(new(.24f, .22f, .23f), new(.6f, .49f, .50f), .085f, Bark, true, .66f);
            Pole(new(.11f, .022f, .55f), new(-.47f, .018f, .69f), .038f, salt, false, .58f);
        }

        public void Trunks(int variant)
        {
            float skew = .11f * (variant - 1);
            Pole(new(-1.15f, .17f, -.15f), new(1.07f, .14f, -.27f + skew), .23f, Cedar, true, .87f);
            Pole(new(-.91f, .11f, .26f), new(1.16f, .16f, .24f - skew), .198f, Bark, true, 1.09f);
            Pole(new(-1.09f, .44f, .09f), new(.85f, .51f, -.04f), .18f, new("845939"), true, .89f);
            // Split limb and broken-off side branches distinguish windfall from camp's stacked wood.
            Pole(new(-.51f, .45f, .09f), new(-.29f, .83f, .26f), .082f, Bark, true, .62f);
            Pole(new(-.39f, .65f, .18f), new(-.51f, .79f, .32f), .044f, Bark, false, .43f);
            Pole(new(.28f, .46f, 0), new(.58f, .68f, -.21f), .069f, Cedar, true, .72f);
            Pole(new(.12f, .14f, .21f), new(-.12f, .27f, .59f), .064f, Bark, true, .71f);
            for (int i = 0; i < 5; i++)
            {
                float x = i * .28f - .67f;
                Pole(new(x, .012f, .47f), new(x + .26f, .02f, .47f + .12f * Sin(i + variant)),
                    .025f, Ochre, false, .22f);
            }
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

        public void Carrier(bool harness, int bundles)
        {
            if (harness)
            {
                // Woven belly bands follow the chest cross sections, clear of the leg joints.
                foreach (float z in new[] { -.416f, -.028f })
                {
                    for (int i = 0; i < 22; i++)
                    {
                        Vector3 Arc(int j) => new(.601f * Cos(j * Tau / 22), 1.577f + .68f * Sin(j * Tau / 22), z);
                        var a = Arc(i); var b = Arc(i + 1);
                        var normal = (a + b) * .5f - new Vector3(0, 1.577f, z);
                        var w = Z * .049f;
                        Quad(a - w, b - w, b + w, a + w, Leather, normal);
                        var lip = normal.Normalized() * .002f;
                        Quad(a - .53f*w + lip, b - .53f*w + lip, b + .53f*w + lip, a + .53f*w + lip, Flax, normal);
                    }
                }
            }
            foreach (int side in Both)
            {
                Vector3 P(float x, float y, float z) => new(x * side, y, z);
                if (harness)
                {
                    foreach (float z in new[] { -.071f, .371f })
                    {
                        float rise = z < 0 ? 0 : .06f;
                        Cord(.034f, Flax, P(0, 2.25f + rise, z), P(.22f, 2.209f + rise, z),
                            P(.429f, 2.072f + rise, z), P(.55f, 1.928f, z), P(.672f, 1.833f, z));
                    }
                    // Double canvas panniers with flaps, contrasting trim, buckles and leather tongues.
                    Satchel(P(.708f, 1.712f, .128f), new(.308f, .414f, .624f), Leather);
                    Satchel(P(.741f, 1.719f, .128f), new(.299f, .357f, .593f), Teal);
                    Satchel(P(.735f, 1.888f, .128f), new(.33f, .151f, .645f), new("577c76"));
                    Cord(.011f, Ochre, P(.827f, 1.849f, -.16f), P(.9f, 1.818f, -.067f),
                        P(.9f, 1.818f, .323f), P(.827f, 1.849f, .418f));
                    for (int j = 0; j < 6; j++)
                        Box(P(.9f, 1.849f, j * .049f), new(.007f, .008f, .027f), Flax);
                    foreach (float z in new[] { -.07f, .326f })
                    {
                        Box(P(.90f, 1.734f, z), new(.024f, .421f, .055f), Leather);
                        Box(P(.913f, 1.75f, z), new(.012f, .09f, .093f), Brass);
                        Box(P(.921f, 1.75f, z), new(.009f, .056f, .057f), Leather);
                        Pole(P(.916f, 1.627f, z), P(.925f, 1.627f, z), .012f, Brass);
                    }
                    Cord(.024f, Flax, P(.51f, 1.932f, -.416f), P(.624f, 1.933f, -.242f), P(.728f, 1.95f, -.16f));
                }
                if (bundles == 0) continue;
                // Keep the leading ends behind the stirrups and inside the existing gate clearance.
                Pole(P(.761f, 2.051f, -.148f), P(.761f, 2.051f, 1.247f), .102f, Cedar, true);
                if (bundles == 2)
                    Pole(P(.731f, 2.24f, -.083f), P(.731f, 2.24f, 1.151f), .094f, Bark, true);
                float high = bundles == 2 ? 2.332f : 2.15f;
                // Each rear sling runs underneath the load and meets its twin over the rump.
                Cord(.02f, Flax, P(0, 2.264f, .749f), P(.209f, 2.223f, .749f),
                    P(.43f, 2.062f, .749f), P(.704f, 1.928f, .749f), P(.847f, 1.95f, .749f),
                    P(.889f, 2.043f, .749f), P(.854f, high - .038f, .749f),
                    P(.744f, high, .749f), P(.627f, high - .057f, .749f), P(.62f, 1.969f, .749f));
                foreach (float z in new[] { -.028f, .302f })
                {
                    Cord(.018f, Flax, P(.612f, 1.895f, z), P(.623f, high - .083f, z),
                        P(.686f, high - .012f, z), P(.79f, high, z),
                        P(.856f, high - .055f, z), P(.884f, 1.899f, z));
                    Pole(P(.881f, 1.923f, z - .03f), P(.881f, 1.923f, z + .03f), .031f, Ochre);
                }
            }
        }
    }
}
