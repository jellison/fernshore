using Godot;
using System;
using System.Collections.Generic;
using static System.MathF;

/// <summary>One surface per gathering patch. The outer stem tips and roots overlap the terrain.</summary>
public static class ForageArt
{
    // Retain a small palette of reusable shapes while the coast is populated.
    // A released coast doesn't keep references to renderer resources alive.
    private static readonly Dictionary<(string, int), WeakReference<ArrayMesh>> Library = new();

    public static Node3D Create(string kind, int variant)
    {
        int shape = (int)((uint)variant % 3u);
        var key = (kind, shape);
        if (!Library.TryGetValue(key, out var entry) ||
            !entry.TryGetTarget(out var mesh) || !GodotObject.IsInstanceValid(mesh))
        {
            mesh = new Patch(1571 + 877 * shape).Build(kind);
            Library[key] = new WeakReference<ArrayMesh>(mesh);
        }
        return new MeshInstance3D
        {
            Mesh = mesh, ExtraCullMargin = .11f,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
            VisibilityRangeEnd = 82, VisibilityRangeEndMargin = 4
        };
    }

    private sealed class Patch
    {
        private readonly List<Vector3> _points = new(), _normals = new();
        private readonly List<Color> _colors = new();
        private readonly Random _rng;
        private static readonly Vector3 Up = Vector3.Up;
        private static readonly Color Stem = new("649345");
        private static readonly Color Bud = new("a4bc4c");
        private static readonly Color Amber = new("f39714");
        private static readonly Color Pollen = new("ffcf40");

        public Patch(int seed) => _rng = new Random(seed);
        private float Pick(float a, float b) => a + (b - a) * (float)_rng.NextDouble();
        private static Vector3 Dir(float angle) => new(Cos(angle), 0, Sin(angle));

        public ArrayMesh Build(string kind)
        {
            switch (kind)
            {
                case "wood": Driftwood(); break;
                case "stone": Flint(); break;
                case "bloom": case "reed": case "poppy": Wildflowers(kind); break;
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
            using var data = new Godot.Collections.Array();
            data.Resize((int)Mesh.ArrayType.Max);
            data[(int)Mesh.ArrayType.Vertex] = _points.ToArray();
            data[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
            data[(int)Mesh.ArrayType.Color] = _colors.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, data);
            bool stone = kind == "stone";
            Material skin = stone || kind == "wood" ? new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true,
                Roughness = stone ? .36f : .9f, MetallicSpecular = stone ? .28f : .14f
            } : new ShaderMaterial { Shader = GD.Load<Shader>("res://World/Forage.gdshader") };
            mesh.SurfaceSetMaterial(0, skin);
            return mesh;
        }

        private void Tri(Vector3 a, Vector3 b, Vector3 c, Color ca, Color cb, Color cc, Vector3 outwards)
        {
            var normal = (c - a).Cross(b - a).Normalized();
            if (normal.Dot(outwards) < 0)
            {
                (b, c) = (c, b);
                (cb, cc) = (cc, cb);
                normal = -normal;
            }
            _points.Add(a); _points.Add(b); _points.Add(c);
            _colors.Add(ca); _colors.Add(cb); _colors.Add(cc);
            _normals.Add(normal); _normals.Add(normal); _normals.Add(normal);
        }

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color low, Color high, Vector3 normal)
        {
            Tri(a, b, c, low, low, high, normal);
            Tri(c, b, d, high, low, high, normal);
        }

        private void StemTo(Vector3 root, Vector3 tip, float width, Color color)
        {
            var axis = (tip - root).Normalized();
            var rim = axis.Cross(Abs(axis.X) < .8f ? Vector3.Right : Up).Normalized() * width;
            for (int i = 0; i < 5; ++i)
            {
                var next = rim.Rotated(axis, Tau / 5);
                Quad(root + rim, root + next, tip + rim * .74f, tip + next * .74f,
                    color.Darkened(.18f), color.Lightened(.08f), rim + next);
                rim = next;
            }
        }

        // Folded leaves catch the light along a raised midrib. The reed blades
        // are steeper and narrower than the rosettes at the foot of a sunbloom.
        private void Leaf(Vector3 root, Vector3 reach, float rise, float width, Color tipColor)
        {
            var widthAxis = reach.Normalized().Cross(Up) * width;
            var tip = root + reach + Up * rise;
            var rib = root.Lerp(tip, .54f) + Up * (width * .77f + rise * .18f);
            var low = tipColor.Darkened(.48f);
            var mid = tipColor.Darkened(.08f);
            foreach (int sign in new[] { -1, 1 })
            {
                var wing = rib + widthAxis * sign - Up * (width * .34f);
                var lip = tip.Lerp(wing, .58f) + widthAxis * (.19f * sign) + Up * (width * .21f);
                Tri(root, rib, wing, low, mid, low.Lerp(mid, .65f), Up);
                Tri(wing, rib, lip, mid, mid, tipColor, Up);
                Tri(rib, lip, tip, mid, tipColor, tipColor.Lightened(.08f), Up);
            }
        }

        private void Wildflowers(string kind)
        {
            bool reed = kind == "reed", bells = kind == "poppy";
            Color green = reed ? new("85af72") : bells ? new("699f72") : new("91b54e");
            int count = reed ? 12 : bells ? 6 : 8;
            float phase = Pick(0, Tau);
            for (int i = 0; i < count; i++)
            {
                float az = phase + 2.40f * i;
                float f = Sqrt(i / (count - 1f));
                var dir = Dir(az);
                var root = dir * (.42f * f) - Up * .13f;
                float h = (reed ? 1.19f : bells ? 1.08f : .94f) - .29f * f + Pick(-.08f, .08f);
                var top = root + Up * (h + .13f) + dir * Pick(.08f, .19f);
                var stem = bells ? new Color("695463") : Stem;
                StemTo(root, top, reed ? .012f : .021f, stem);
                for (int j = 0; j < 5; j++)
                {
                    var start = root.Lerp(top, j < 3 ? .09f : .31f + .21f * (j - 3));
                    Leaf(start, Dir(az + 2.34f * j) * Pick(.19f, .38f),
                        reed ? Pick(.39f, .84f) : Pick(.075f, .265f),
                        reed ? .039f : Pick(.065f, .107f), green.Darkened(Pick(0, .2f)));
                }
                if (bells)
                {
                    for (int j = 0; j < 3; j++)
                    {
                        var basePt = top.Lerp(root, .145f * j);
                        var facing = Dir(az + 2.4f * j);
                        var crook = basePt + facing * .084f + Up * .058f;
                        var bud = crook + facing * .075f - Up * .033f;
                        StemTo(basePt, crook + facing * .009f, .012f, stem);
                        StemTo(crook - facing * .008f, bud + facing * .006f, .011f, Stem);
                        Bell(bud, facing, 1 - j * .14f);
                    }
                }
                else
                {
                    Daisy(top, dir, reed ? Pick(.082f, .111f) : Pick(.146f, .19f), reed);
                    if (!reed) continue;
                    var side = Dir(az + 1.92f);
                    var split = top + side * .15f - Up * Pick(.08f, .19f);
                    StemTo(root.Lerp(top, .65f), split, .009f, Stem);
                    Daisy(split, side, .083f, true);
                }
            }
        }

        // Sunblooms have a copper seed head rimmed by gold and a crown of rays.
        // Flax has five cupped blue petals with a much smaller pale throat.
        private void Daisy(Vector3 center, Vector3 dir, float r, bool flax)
        {
            var axis = (Up + dir * Pick(.43f, 1.39f)).Normalized();
            var side = dir.Cross(Up);
            int count = flax ? 5 : 11;
            float core = r * (flax ? .22f : .375f);
            var baseCol = flax ? new Color("4852c7") : new Color("da5910");
            var edgeCol = flax ? new Color("7ecfff") : new Color("ffe349");
            var eye = flax ? new Color("fff8d4") : new Color("87340e");
            for (int j = 0; j < count; ++j)
            {
                var a = side.Rotated(axis, Tau * j / count);
                var b = side.Rotated(axis, Tau * (j + 1) / count);
                var v = (a + b).Normalized();
                var across = axis.Cross(v) * r * (flax ? .45f : .207f);
                var lip = center + v * r * Pick(.92f, 1.05f) + axis * r * Pick(.11f, .32f);
                var ridge = center + v * r * .69f + axis * r * .075f;
                Vector3 left = ridge - across, right = ridge + across;
                var along = v * r * .085f;
                var root = center + v * core * .43f;
                var end = edgeCol.Lerp(flax ? new Color("b9e4ff") : Amber, Pick(.04f, .55f));
                var mid = baseCol.Lerp(end, .66f);
                Tri(root, left, ridge, baseCol, mid, mid, axis);
                Tri(root, ridge, right, baseCol, mid, mid, axis);
                Tri(left, ridge, lip - across * .6f - along, mid, mid, end, axis);
                Tri(right, ridge, lip + across * .6f - along, mid, mid, end, axis);
                Tri(ridge, lip, lip - across * .6f - along, mid, end, end, axis);
                Tri(ridge, lip, lip + across * .6f - along, mid, end, end, axis);
                var rim = flax ? Pollen : Amber;
                var x = center + a * core;
                var y = center + b * core;
                var u = center + (a * .76f + axis * .34f) * core;
                var w = center + (b * .76f + axis * .34f) * core;
                Quad(x, y, u, w, rim, flax ? eye : Pollen, axis);
                Tri(u, w, center + axis * core * .56f, eye, eye, eye.Darkened(.28f), axis);
                Tri(x, y, center - axis * core * .5f, Bud, Bud, Stem, -axis);
            }
        }

        private void Bell(Vector3 bud, Vector3 facing, float scale)
        {
            var axis = (facing * .37f - Up).Normalized();
            var side = Up.Cross(facing);
            var neck = new Color("39234e");
            var body = new Color("5e2a96");
            var edge = new Color("b880eb");
            for (int i = 0; i < 10; ++i)
            {
                var a = side.Rotated(axis, Tau * i / 10);
                var b = side.Rotated(axis, Tau * (i + 1) / 10);
                Vector3 At(Vector3 radial, float h, float radius) => bud + (axis * h + radial * radius) * scale;
                Vector3 Lip(Vector3 radial, int j) => j % 2 == 0 ? At(radial, .208f, .123f) : At(radial, .176f, .089f);
                var p = At(a, .041f, .067f);
                var q = At(b, .041f, .067f);
                var m = At(a, .126f, .078f);
                var n = At(b, .126f, .078f);
                var outward = a + b;
                Tri(bud, p, q, neck, body, body, outward);
                Quad(p, q, m, n, body, body.Lerp(edge, .33f), outward);
                Quad(m, n, Lip(a, i), Lip(b, i + 1), body, edge, outward);
                if (i % 2 == 0)
                    Tri(At(a, -.004f, .019f), At(b, -.004f, .019f), At(a, .056f, .11f),
                        Stem, Stem, Bud, outward);
            }
            StemTo(bud, bud + axis * (.235f * scale), .014f * scale, Pollen);
        }

        // A flaked prism with a thin, broken band of chalk cortex and pale
        // ridges along the conchoidal scars. Satellite chips sink into the soil.
        private void Flint()
        {
            for (int i = 0; i < 10; i++)
            {
                var radial = Dir(i * 2.4f);
                var center = radial * (i == 0 ? 0 : i < 5 ? .41f : Pick(.52f, .72f));
                float r = i == 0 ? .39f : i < 5 ? Pick(.21f, .31f) : Pick(.08f, .155f);
                float h = i == 0 ? Pick(.44f, .56f) : r * Pick(.51f, 1.17f);
                var baseCol = new Color("181822");
                var ink = new Color("232f3e");
                var edge = new Color("77a1b5");
                var chalk = new Color("ac9981");
                int n = i == 0 ? 9 : 6;
                var belly = new Vector3[n];
                var shoulder = new Vector3[n];
                var bevel = new Vector3[n];
                var tip = center + Up * h + radial * r * .43f;
                for (int j = 0; j < n; ++j)
                {
                    var v = Dir(Tau * j / n + i);
                    belly[j] = center + r * v * Pick(.89f, 1.06f) + Up * h * Pick(.21f, .42f);
                    shoulder[j] = center + r * v * Pick(.53f, .85f) + Up * h * Pick(.53f, .87f);
                    bevel[j] = shoulder[j].Lerp(tip, .081f) + Up * .008f;
                }
                for (int j = 0; j < n; ++j)
                {
                    int k = (j + 1) % n;
                    var a = belly[j];
                    var b = belly[k];
                    var v = a + b - 2 * center;
                    v.Y = 0;
                    var wash = ink.Lerp(edge, Pick(.06f, .37f));
                    var footA = center.Lerp(a, .83f) - Up * (.15f + .41f * h);
                    var footB = center.Lerp(b, .83f) - Up * (.15f + .41f * h);
                    Quad(footA, footB, a, b, baseCol, ink, v);
                    var scar = (a + b + shoulder[j] + shoulder[k]) / 4 - v * .038f;
                    Tri(a, b, scar, ink, ink, baseCol, v);
                    Tri(a, shoulder[j], scar, ink, wash, ink, v);
                    Tri(b, shoulder[k], scar, ink, edge, wash, v);
                    Tri(shoulder[j], shoulder[k], scar, wash, wash, ink, v);
                    var band = j % 4 == 0 ? ink : edge;
                    Quad(shoulder[j], shoulder[k], bevel[j], bevel[k], band, band.Lightened(.12f), v + Up);
                    var crust = (i + j) % n < 2;
                    Tri(bevel[j], bevel[k], tip, crust ? chalk : wash, crust ? chalk : ink,
                        crust ? chalk.Darkened(.25f) : ink.Lerp(edge, .6f), Up);
                }
            }
        }

        private void Driftwood()
        {
            // Two forks lie at different angles and support a third, sun-bleached stick.
            for (int i = 0; i < 3; ++i)
            {
                float size = 1 - i * .095f;
                var d = Dir((i == 0 ? .12f : i == 1 ? 1.86f : 3.6f) + Pick(-.19f, .19f));
                var side = d.Cross(Up);
                var bark = new Color("996043").Lightened(i * .08f);
                var start = -d * .82f * size + Up * .063f;
                var fork = Up * (.115f + i * .122f) + side * .066f;
                var end = d * .87f * size + Up * .04f;
                var branch = fork + d * .33f + side * .34f + Up * Pick(-.016f, .105f);
                var snag = fork + d * Pick(.22f, .38f) - side * .24f + Up * .159f;
                Limb(start, fork, .113f * size, .093f * size, bark);
                Limb(fork - d * .05f, end, .095f * size, .061f * size, bark);
                Limb(fork, branch, .067f * size, .041f * size, bark);
                Limb(fork, snag, .049f * size, .032f * size, bark);
            }
        }

        private void Limb(Vector3 start, Vector3 end, float r, float t, Color bark)
        {
            var axis = (end - start).Normalized();
            var side = axis.Cross(Up).Normalized();
            Color wood = new("edc381"), pith = new("ac6537");
            int n = 8;
            var elbow = start.Lerp(end, Pick(.36f, .64f)) + side * r * Pick(-.77f, .77f) + Up * t * .22f;
            var lo = new Vector3[n];
            var mid = new Vector3[n];
            var hi = new Vector3[n];
            for (int i = 0; i < n; ++i)
            {
                var ray = side.Rotated(axis, Tau * i / n);
                lo[i] = start + (ray + axis * Pick(-.15f, .18f)) * r;
                mid[i] = elbow + ray * ((r + t) * Pick(.42f, .62f));
                hi[i] = end + (ray + axis * Pick(-.31f, .37f)) * t;
            }
            for (int i = 0; i < n; ++i)
            {
                int j = (i + 1) % n;
                var normal = side.Rotated(axis, Tau * (i + .5f) / n);
                var shadow = bark.Darkened(Pick(.04f, .36f));
                var face = normal.Y > .4f ? bark.Lightened(Pick(.05f, .19f)) : shadow;
                Quad(lo[i], lo[j], mid[i], mid[j], shadow, face, normal);
                Quad(mid[i], mid[j], hi[i], hi[j], face, bark, normal);
                // Fine fissures and split ends follow each side of the bend.
                var lift = normal * .002f;
                var root = mid[i].Lerp(mid[j], .27f) + lift;
                var scar = shadow.Darkened(.25f);
                Tri(mid[i] + lift, root, mid[i].Lerp(lo[i], Pick(.32f, .89f)) + lift,
                    shadow, scar, face, normal);
                Tri(hi[i] + lift, hi[j] + lift, hi[i].Lerp(mid[i], Pick(.12f, .63f)) + lift,
                    wood, pith, face, normal);
                // Amber sapwood rim and a darker centre on each break.
                void Rings(Vector3 a, Vector3 b, Vector3 center, Vector3 outward)
                {
                    var u = center.Lerp(a, .74f);
                    var v = center.Lerp(b, .74f);
                    Quad(a, b, u, v, face, wood, outward);
                    Tri(u, v, center, wood, wood, i == 2 ? shadow : pith, outward);
                }
                Rings(hi[i], hi[j], end, axis);
                Rings(lo[i], lo[j], start, -axis);
            }
        }
    }
}
