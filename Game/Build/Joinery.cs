using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// Modular timber work, in metres. Every piece and its ghost share the same single-surface mesh.
/// The grain texture and the preview material library are also shared with the original stockade.
/// </summary>
public static class Joinery
{
    private static readonly Dictionary<(Piece, bool), ArrayMesh> Models = new();
    private static StandardMaterial3D finish;

    public static Node3D Model(Piece kind, bool open, Color? preview = null)
    {
        var key = (kind, open && kind == Piece.Door);
        if (!Models.TryGetValue(key, out var geometry))
        {
            var shop = new Workshop();
            switch (kind)
            {
                case Piece.Foundation: shop.Foundation(); break;
                case Piece.Floor: shop.Floor(); break;
                case Piece.Roof: shop.Roof(); break;
                case Piece.Wall: shop.Wall(); break;
                case Piece.Door: shop.Door(open); break;
                case Piece.Chest: shop.Chest(); break;
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
            Models[key] = geometry = shop.Finish();
        }
        return Timber.Instance(geometry, kind.ToString(), preview);
    }

    private sealed class Workshop
    {
        private readonly List<Vector3> vertices = new(), normals = new();
        private readonly List<Vector2> uv = new();
        private readonly List<Color> colors = new();
        private readonly List<int> indices = new();
        private static readonly int[] Sides = { -1, 1 };
        private static readonly Color[] Planks =
        {
            new("987659"), new("a28060"), new("957257"), new("9d7955"),
            new("a98562"), new("89684b"), new("947351"), new("ae8967")
        };
        private static readonly Color Heart = new("714930"), Oak = new("805b40"),
            Foot = new("50372a"), Pitch = new("352820"), Copper = new("bc8d50"),
            Patina = new("396662"), Wax = new("ceac72"), Iron = new("41484a");
        private const int Strips = Timber.Builder.Strips;
        private int board;

        public ArrayMesh Finish()
        {
            using var data = new Godot.Collections.Array();
            data.Resize((int)Mesh.ArrayType.Max);
            data[(int)Mesh.ArrayType.Vertex] = vertices.ToArray();
            data[(int)Mesh.ArrayType.Normal] = normals.ToArray();
            data[(int)Mesh.ArrayType.TexUV] = uv.ToArray();
            data[(int)Mesh.ArrayType.Color] = colors.ToArray();
            data[(int)Mesh.ArrayType.Index] = indices.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, data);
            finish ??= new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true,
                AlbedoTexture = Timber.Builder.WoodAtlas(),
                Roughness = .85f, MetallicSpecular = .24f
            };
            mesh.SurfaceSetMaterial(0, finish);
            return mesh;
        }

        private void Face(Vector3 outside, Color color, params Vector3[] corners)
        {
            Vector3 normal = (corners[1]-corners[0]).Cross(corners[2]-corners[0]).Normalized();
            bool flip = normal.Dot(outside) > 0;
            int first = vertices.Count;
            foreach (var point in corners)
            {
                vertices.Add(point);
                normals.Add(flip ? normal : -normal);
                colors.Add(color);
                uv.Add(new(.5f/Strips, .5f));
            }
            // Godot uses clockwise winding on visible faces.
            for (int i=2; i<corners.Length; i++)
            {
                indices.Add(first);
                indices.Add(first + (flip ? i : i-1));
                indices.Add(first + (flip ? i-1 : i));
            }
        }

        private void BoardFace(Vector3 outside, Color color, Vector3 a, Vector3 b,
            Vector3 c, Vector3 d, int grain)
        {
            int i = vertices.Count;
            Face(outside, color, a, b, c, d);
            if (grain == 0) return;
            float run = Math.Clamp(a.DistanceTo(d)*.72f, .13f, .975f);
            float v = .01f + (.98f-run)*((grain*13)%23)/23f;
            int strip = 1 + grain % (Strips - 1);
            float left = (strip+.047f)/Strips, right = (strip+.953f)/Strips;
            uv[i]   = new(left,v);
            uv[i+1] = new(right,v);
            uv[i+2] = new(right,v+run);
            uv[i+3] = new(left,v+run);
        }

        // A board's local long axis follows a -> b. Cut a small flat on each edge,
        // preserving the broad face and its longitudinal grain even on the rafters.
        private void Board(Vector3 a, Vector3 b, float width, float depth, Color color,
            bool timber = true, Vector3 face = default)
        {
            Vector3 axis = (b-a).Normalized();
            if (face == Vector3.Zero)
                face = MathF.Abs(axis.Z) > .95f ? Vector3.Up : Vector3.Back;
            Vector3 u = face.Cross(axis).Normalized(), v = axis.Cross(u);
            float w = width*.5f, d = depth*.5f;
            float e = MathF.Min(.012f, MathF.Min(w,d)*(timber ? .25f : .38f));
            Vector3[] Section(Vector3 p) => new[] {
                p-u*(w-e)+v*d, p+u*(w-e)+v*d, p+u*w+v*(d-e), p+u*w-v*(d-e),
                p+u*(w-e)-v*d, p-u*(w-e)-v*d, p-u*w-v*(d-e), p-u*w+v*(d-e)
            };
            var start = Section(a);
            var end = Section(b);
            int grain = timber ? ++board : 0;
            for (int i=0; i<8; i++)
            {
                int j = (i+1)%8;
                var hint = (start[i]+start[j])*.5f-a;
                bool flat = i%2 == 0;
                BoardFace(hint, flat ? color : color.Lightened(.048f),
                    start[i],start[j],end[j],end[i],flat ? grain : 0);
            }
            Face(-axis, color, start);
            Face(axis, color, end);
        }

        // Low forged pegs. Their outer rings sit flush against the wood.
        private void Peg(Vector3 seat, Vector3 normal, float radius, Color metal)
        {
            Vector3 u = (MathF.Abs(normal.Y) > .95f ? Vector3.Right : Vector3.Up)
                .Cross(normal).Normalized();
            Vector3 v = normal.Cross(u);
            var baseRing = new Vector3[8];
            var cap = new Vector3[8];
            for (int i=0; i<8; i++)
            {
                float angle = Mathf.Tau*i/8;
                Vector3 r = (u*MathF.Cos(angle) + v*MathF.Sin(angle))*radius;
                baseRing[i] = seat+r;
                cap[i] = seat+r*.68f+normal*radius*.44f;
            }
            for (int i=0; i<8; i++)
            {
                int j = (i+1)%8;
                Face(baseRing[i]-seat,metal.Darkened(.26f),baseRing[i],baseRing[j],cap[j],cap[i]);
            }
            Face(normal,metal,cap);
        }

        public void Foundation()
        {
            // Broad sill timbers, recessed skirt and four piles disappearing into soil.
            foreach (int x in Sides)
            foreach (int z in Sides)
            {
                float px=x*.873f,pz=z*.873f;
                Board(new(px,-.65f,pz),new(px,-.146f,pz),.244f,.244f,Foot);
                Board(new(px,-.29f,pz),new(px,-.236f,pz),.251f,.251f,Iron,false);
            }
            foreach (int s in Sides)
            {
                for (int i=0; i<3; i++)
                {
                    float h=-.24f-i*.154f;
                    Color shade = Oak.Darkened(i*.15f);
                    Board(new(-.76f,h,s*.897f),new(.76f,h,s*.897f),.157f,.103f,shade);
                    Board(new(s*.897f,h,-.76f),new(s*.897f,h,.76f),.103f,.157f,shade);
                }
                Board(new(-.997f,-.123f,s*.906f),new(.997f,-.123f,s*.906f),.182f,.185f,Heart);
                Board(new(s*.906f,-.123f,-.813f),new(s*.906f,-.123f,.813f),.185f,.182f,Heart);
                foreach (int end in Sides)
                {
                    Peg(new(s*.878f,-.122f,end*.998f),Vector3.Back*end,.028f,Iron);
                    Peg(new(end*.998f,-.122f,s*.71f),Vector3.Right*end,.028f,Iron);
                }
            }
            // Rough-sawn structural boards read darker and wider than the finish floor.
            for (int i=0; i<6; i++)
            {
                float z=(i-2.5f)/3f;
                Board(new(-.998f,-.042f,z),new(.998f,-.042f,z),.328f,.084f,
                    Planks[i].Darkened(.29f),true,Vector3.Up);
            }
        }

        public void Floor()
        {
            // The combined top is 55 mm above structural grade. Leave a fine,
            // dark reveal between adjacent boards, with pegs over the two joists.
            for (int i=0; i<11; i++)
            {
                float x=(i-5)*2f/11f;
                Board(new(x,.029f,-.998f),new(x,.029f,.998f),2f/11f-.002f,.052f,Planks[(i*3)%8]);
                foreach (int s in Sides)
                    Peg(new(x+(i%2==0 ? .024f : -.024f),.055f,s*.908f),Vector3.Up,.012f,Foot);
            }
        }

        // Split cedar shakes are overlapped and staggered. Only the upper plane,
        // exposed split edges and lower cut show above the roof decking.
        private void Shake(int side, float x0, float x1, float y, float z0, float z1, Color tint)
        {
            Vector3 A(float x,float z) => new(side*x,y-x*.485f,z);
            Vector3 a=A(x0,z0), b=A(x0,z1), c=A(x1,z1), d=A(x1,z0);
            // The exposed rake at the end of a row must meet the underlying
            // decking even above the thickest overlap near the ridge.
            Vector3 down = Vector3.Down*.046f;
            Vector3 edge = Vector3.Down*(y-2.664f);
            BoardFace(Vector3.Up,tint,a,b,c,d,++board);
            Face(Vector3.Right*side,tint.Darkened(.26f),d,c,c+down,d+down);
            Vector3 far = z1>.99f ? edge : down, near = z0<-.99f ? edge : down;
            Face(Vector3.Back,tint.Darkened(.14f),b,c,c+far,b+far);
            Face(Vector3.Forward,tint.Darkened(.14f),a,d,d+near,a+near);
        }

        public void Roof()
        {
            // Low gable, ridge along local Z. Trusses and eaves sit inside a
            // two metre square so adjoining ridges and valleys meet cleanly.
            var split = new Random(413);
            foreach (int side in Sides)
            {
                Board(new(side*.931f,2.127f,-.999f),new(side*.931f,2.127f,.999f),.136f,.185f,Heart);
                Board(new(side*.95f,2.061f,-.998f),new(side*.95f,2.061f,.998f),.098f,.038f,Patina,false);
                for (int batten=0; batten<5; batten++)
                {
                    float x=.101f+batten*.194f;
                    Vector3 At(float z) => new(side*x,2.671f-x*.485f,z);
                    Board(At(-.998f),At(.998f),.217f,.056f,Planks[batten].Darkened(.21f),
                        true,new Vector3(.485f*side,1,0));
                }
                for (int row=0; row<4; row++)
                {
                    float start=row*.229f;
                    int tiles=8+(row%2);
                    float z0=-.999f;
                    for (int i=0; i<tiles; i++)
                    {
                        float z1 = i==tiles-1 ? .999f :
                            -1f + (i+1)*.25f - (row%2)*.125f + (split.NextSingle()-.5f)*.048f;
                        float end = start+.294f+split.NextSingle()*.018f;
                        float lift = .042f*(3-row)+split.NextSingle()*.006f;
                        var color = Planks[split.Next(8)].Lerp(new Color("69655d"),.44f);
                        // Offset the rake a fraction per layer to avoid
                        // coplanar faces where the upper row laps the lower.
                        float setback=row*.0018f;
                        Shake(side,start,end,2.705f+lift,i==0 ? z0+setback : z0,
                            i==tiles-1 ? z1-setback : z1-.0018f,color);
                        z0=z1;
                    }
                }
            }
            Board(new(0,2.807f,-.999f),new(0,2.807f,.999f),.145f,.116f,Heart);
            foreach (int s in Sides)
            {
                float z=s*.935f;
                Board(new(-.96f,2.134f,z),new(.96f,2.134f,z),.135f,.122f,Oak);
                Board(new(0,2.137f,z),new(0,2.673f,z),.106f,.112f,Heart);
                foreach (int edge in Sides)
                {
                    Board(new(edge*.97f,2.132f,z),new(0,2.604f,z),.116f,.124f,Heart);
                    Board(new(edge*.364f,2.177f,z),new(0,2.476f,z),.062f,.07f,Oak);
                    Peg(new(edge*.812f,2.175f,s*.998f),Vector3.Back*s,.024f,Copper);
                }
                // Copper-set timber pin at the king post.
                Peg(new(0,2.586f,s*.998f),Vector3.Back*s,.029f,Copper);
            }
        }

        public void Wall()
        {
            // The ends of each post are mitred on both faces. Two panels can
            // meet straight or turn a corner without colliding at the joint.
            foreach (int s in Sides)
            {
                Vector3[] Section(float y) => new Vector3[] {
                    new(s*.842f,y,-.093f),new(s*.904f,y,-.093f),new(s*.999f,y,0),
                    new(s*.904f,y,.093f),new(s*.842f,y,.093f)
                };
                var foot = Section(-.34f);
                var top = Section(2.15f);
                var center = new Vector3(.89f*s,0,0);
                for (int i=0; i<foot.Length; i++)
                {
                    int j=(i+1)%foot.Length;
                    BoardFace((foot[i]+foot[j])*.5f-center,Heart,foot[i],foot[j],top[j],top[i],++board);
                }
                Face(Vector3.Down,Foot,foot);
                Face(Vector3.Up,Oak,top);
            }
            // Thin bevels along each tongue-and-groove seam. A recessed core
            // fills the hairline joints when strongly backlit by the sky.
            Board(new(-.843f,.905f,0),new(.843f,.905f,0),2.488f,.061f,Pitch);
            for (int i=0; i<12; i++)
            {
                float y=-.34f+(i+.5f)*.1975f;
                Color tint = Planks[(i*5+1)%8].Darkened(i<2 ? .31f : .077f);
                Board(new(-.846f,y,0),new(.846f,y,0),.196f,.132f,tint);
            }
            Board(new(-.843f,2.09f,0),new(.843f,2.09f,0),.12f,.174f,Heart);
            foreach (int f in Sides)
            {
                Board(new(-.84f,.136f,f*.083f),new(.84f,.136f,f*.083f),.128f,.042f,Foot);
                Board(new(-.83f,2.094f,f*.096f),new(.83f,2.094f,f*.096f),.064f,.024f,Patina,false);
                foreach (int s in Sides)
                {
                    float x=.77f*s;
                    Board(new(x,-.34f,f*.102f),new(x,2.15f,f*.102f),.117f,.088f,Oak);
                    foreach (float y in new[]{.198f,1.872f})
                    {
                        Board(new(x,y-.088f,f*.149f),new(x,y+.088f,f*.149f),.125f,.015f,Patina,false);
                        Board(new(x,y-.013f,f*.158f),new(x,y+.013f,f*.158f),.128f,.009f,Wax,false);
                        Peg(new(x,y+.048f,f*.157f),Vector3.Back*f,.016f,Copper);
                    }
                }
            }
        }

        // Two folding shutters per side collapse against the jamb when opened.
        // All hardware stays within the collision footprint of the posts.
        public void Door(bool open)
        {
            Board(new(-.999f,2.168f,0),new(.999f,2.168f,0),.154f,.269f,Heart);
            foreach (int side in Sides)
            {
                float jamb=.951f*side;
                Board(new(jamb,-.34f,0),new(jamb,2.1f,0),.096f,.262f,Oak);
                Board(new(.845f*side,-.34f,-.138f),new(.845f*side,2.1f,-.138f),.20f,.072f,Heart);
                foreach (float y in new[]{.198f,1.872f})
                {
                    Board(new(jamb,y-.093f,0),new(jamb,y+.093f,0),.104f,.282f,Patina,false);
                    Board(new(jamb,y-.013f,0),new(jamb,y+.013f,0),.108f,.295f,Wax,false);
                }
                foreach (int end in Sides)
                {
                    float z=end*.143f;
                    Board(new(0,2.184f,z),new(.994f*side,2.184f,z),.078f,.02f,Patina,false);
                    Peg(new(.949f*side,2.184f,end*.153f),Vector3.Back*end,.024f,Copper);
                }

                for (int i=0; i<4; i++)
                {
                    Color plank = Planks[(i*3+side+1)%8];
                    float x = side*(.008f+(i+.5f)*.222f);
                    if (open)
                    {
                        float fold = side*(.723f+i*.052f);
                        Board(new(fold,.06f,.026f),new(fold,2.086f,.026f),.219f,.038f,
                            plank,true,Vector3.Right);
                        foreach (float y in new[]{.34f,1.79f})
                        {
                            float z = i%2==0 ? .141f : -.092f;
                            float pin = fold+.026f*side;
                            Board(new(pin,y-.066f,z),new(pin,y+.066f,z),.027f,.027f,
                                Iron,false);
                            Peg(new(pin,y,z+MathF.Sign(z)*.014f),MathF.Sign(z)*Vector3.Back,.012f,Copper);
                        }
                        continue;
                    }
                    Board(new(x,.06f,0),new(x,2.086f,0),.219f,.071f,plank);
                    foreach (int f in Sides)
                    {
                        foreach (float y in new[]{.34f,1.79f})
                        {
                            Board(new(x-.11f,y,f*.051f),new(x+.11f,y,f*.051f),.093f,.038f,Heart);
                            Peg(new(x,y,f*.071f),Vector3.Back*f,.015f,Iron);
                            float pin=side*(i+1)*.222f;
                            Board(new(pin,y-.068f,f*.079f),new(pin,y+.068f,f*.079f),.025f,.025f,
                                Iron,false);
                        }
                    }
                }
                if (open) continue;
                foreach (int f in Sides)
                {
                    float z=f*.056f;
                    Board(new(.067f*side,.084f,z),new(.067f*side,2.065f,z),.106f,.046f,Patina);
                    Board(new(.808f*side,.386f,z),new(.175f*side,1.75f,z),.097f,.04f,Oak);
                    Board(new(.071f*side,.91f,f*.093f),new(.071f*side,1.216f,f*.093f),.079f,.028f,
                        Iron,false);
                    Peg(new(.071f*side,1.17f,f*.108f),Vector3.Back*f,.024f,Copper);
                    Peg(new(.071f*side,.95f,f*.108f),Vector3.Back*f,.014f,Copper);
                    Loop(new(.071f*side,1.109f,f*.126f),.04f,.071f,.009f,Copper);
                }
            }
        }

        private void Loop(Vector3 center, float rx, float ry, float radius, Color color)
        {
            // A hammered oval pull with a flattened cross section.
            const int count=14;
            Vector3 Point(float a, float r, float z) =>
                center+new Vector3((rx+r)*MathF.Cos(a),(ry+r)*MathF.Sin(a),z);
            for (int i=0; i<count; i++)
            {
                float a=i*Mathf.Tau/count, b=(i+1)*Mathf.Tau/count;
                foreach (int s in Sides)
                {
                    float h=s*radius;
                    Face(Vector3.Back*s,color,Point(a,-radius,h),Point(b,-radius,h),
                         Point(b,radius,h),Point(a,radius,h));
                    Face((Point(a,0,0)-center)*s,color.Darkened(.16f),
                         Point(a,h,-radius),Point(b,h,-radius),Point(b,h,radius),Point(a,h,radius));
                }
            }
        }

        public void Chest()
        {
            // A low cedar sea chest. Feet and corners project just beyond the
            // inset plank sides. A stepped lid overhangs the box and catches light.
            foreach (int s in Sides)
            {
                Board(new(s*.534f,0,0),new(s*.534f,.105f,0),.181f,.677f,Foot);
                for (int i=0; i<4; i++)
                {
                    float y=.157f+i*.126f;
                    Board(new(-.624f,y,s*.304f),new(.624f,y,s*.304f),.124f,.073f,
                        Planks[(i*3+2)%8]);
                    Board(new(s*.573f,y,-.308f),new(s*.573f,y,.308f),.076f,.124f,Planks[i]);
                }
                Board(new(-.64f,.122f,s*.339f),new(.64f,.122f,s*.339f),.079f,.065f,Foot);
                Board(new(s*.608f,.122f,-.34f),new(s*.608f,.122f,.34f),.064f,.079f,Foot);
                Board(new(-.639f,.55f,s*.344f),new(.639f,.55f,s*.344f),.048f,.032f,Patina,false);
                Board(new(-.645f,.605f,s*.342f),new(.645f,.605f,s*.342f),.065f,.039f,Pitch,false);
                Board(new(s*.609f,.604f,-.352f),new(s*.609f,.604f,.352f),.077f,.062f,Pitch,false);
                // Side carry handles with twin brass anchors.
                Board(new(s*.648f,.38f,-.118f),new(s*.648f,.38f,.118f),.052f,.033f,Iron,false);
                foreach (int f in Sides)
                {
                    float x=s*.604f;
                    Board(new(x,.094f,f*.303f),new(x,.618f,f*.303f),.091f,.103f,Heart);
                    Board(new(x,.105f,f*.303f),new(x,.225f,f*.303f),.101f,.121f,Iron,false);
                    Peg(new(x,.166f,f*.364f),Vector3.Back*f,.016f,Copper);
                    Board(new(s*.6f,.375f,f*.10f),new(s*.651f,.375f,f*.10f),.06f,.045f,Iron,false);
                    Peg(new(s*.672f,.38f,f*.10f),Vector3.Right*s,.015f,Copper);
                }
            }

            Board(new(-.659f,.656f,0),new(.659f,.656f,0),.71f,.086f,Heart,true,Vector3.Up);
            for (int i=-2; i<=2; i++)
            {
                float z=.137f*i;
                float h=.789f-.0135f*i*i;
                Board(new(-.648f,h-.059f,z),new(.648f,h-.059f,z),.136f,.118f,
                    Planks[2+i],true,Vector3.Up);
            }
            // Bent dark straps are continuous over the camber of the lid.
            foreach (int s in Sides)
            {
                float x=s*.447f;
                foreach (int f in Sides)
                {
                    float z=f*.35f;
                    Board(new(x,.117f,z),new(x,.704f,z),.07f,.033f,Iron,false);
                    Board(new(x,.708f,z),new(x,.782f,f*.208f),.071f,.026f,Iron,false,Vector3.Up);
                    Board(new(x,.78f,f*.21f),new(x,.804f,0),.071f,.026f,Iron,false,Vector3.Up);
                    foreach (float y in new[]{.179f,.51f,.662f})
                        Peg(new(x,y,f*.368f),Vector3.Back*f,.015f,Copper);
                }
                Board(new(x-.061f,.605f,-.371f),new(x+.061f,.605f,-.371f),.036f,.037f,Copper,false);
                Peg(new(x,.818f,0),Vector3.Up,.018f,Copper);
            }
            // Hinged hasp in front, flanked by two painted lozenges.
            Board(new(0,.337f,.354f),new(0,.709f,.354f),.123f,.033f,Iron,false);
            Board(new(0,.394f,.374f),new(0,.678f,.374f),.079f,.014f,Copper,false);
            Board(new(-.066f,.599f,.378f),new(.066f,.599f,.378f),.037f,.024f,Wax,false);
            Peg(new(0,.444f,.382f),Vector3.Back,.025f,Foot);
            foreach (int s in Sides)
            {
                float x=.238f*s;
                void Inlay(float w, float h, float z, Color color) => Face(Vector3.Back,color,
                    new(x-w,.355f,z),new(x,.355f+h,z),new(x+w,.355f,z),new(x,.355f-h,z));
                Inlay(.094f,.135f,.342f,Patina);
                Inlay(.052f,.091f,.344f,Wax);
                Inlay(.029f,.054f,.346f,Patina);
            }
        }
    }
}
