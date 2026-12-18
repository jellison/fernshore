using Godot;
using static System.MathF;

// Static, vertex-painted props. Geometry is shared between all caches and
// between patients, including the folds in the pennant and the dressing.
public partial class RecoveryArt : Node3D
{
    static ArrayMesh pack, wound, dressing, bundle;
    public bool Loose { get; set; }
    public override void _Ready()
    {
        AddChild(new MeshInstance3D {
            Name=Loose?"Bundle":"TrailMarker", Layers=3,
            Mesh=Loose ? (bundle ??= new Stitch().Pouch()) : (pack ??= new Stitch().TravelPack())
        });
    }

    internal static ArrayMesh Collar(bool bound) =>
        bound ? dressing ??= new Stitch().Neck(true) : wound ??= new Stitch().Neck(false);

    private sealed class Stitch
    {
        readonly SurfaceTool mesh = new();
        readonly static Color hide = new("522f21"), hem = new("b58351"), gold = new("e6b565"),
            brass = new("bd7d3d"), linen = new("f0dcb1"), canvas = new("376460");
        public Stitch(){ mesh.Begin(Mesh.PrimitiveType.Triangles); }

        ArrayMesh Finish()
        {
            var shape = mesh.Commit();
            mesh.Dispose();
            shape.SurfaceSetMaterial(0, new StandardMaterial3D {
                VertexColorIsSrgb=true, VertexColorUseAsAlbedo=true,
                CullMode=BaseMaterial3D.CullModeEnum.Disabled, Roughness=.89f, MetallicSpecular=.13f
            });
            return shape;
        }
        void Triangle(Vector3 a, Vector3 b, Vector3 c, Color color)
        {
            mesh.SetNormal((c-a).Cross(b-a).Normalized());
            mesh.SetColor(color);
            mesh.AddVertex(a); mesh.AddVertex(b); mesh.AddVertex(c);
        }
        void Patch(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
        {
            Triangle(a,b,c,color); Triangle(a,c,d,color);
        }
        void Cord(Vector3 a,Vector3 b,float radius,Color color,float taper=1)
        {
            var axis = (b-a).Normalized();
            var u = axis.Cross(Abs(axis.Y)<.9f ? Vector3.Up : Vector3.Right).Normalized() * radius;
            for (int i=1;i<=10;i++)
            {
                var v = u.Rotated(axis,Tau/10);
                Patch(a+u,b+u*taper,b+v*taper,a+v,color);
                Triangle(a,a+u,a+v,color);
                Triangle(b,b+v*taper,b+u*taper,color);
                u=v;
            }
        }

        // Reconstruct the local cross sections of the animated neck mesh so
        // the cuts and rolled edges stay attached throughout the collapse.
        public ArrayMesh Neck(bool treated)
        {
            Vector3 At(float angle, float depth, float bias)
            {
                float t = (depth + 1.51f) / .181f;
                float w = .261f + .033f*t + .006f*t*t + bias;
                float h = .347f + .034f*t + .007f*t*t + bias;
                float center = .394f - .167f*t + .008f*t*t;
                return new(w*Cos(angle), center+h*Sin(angle), depth+.85f);
            }
            if (!treated)
            {
                foreach (int side in new[]{1,-1})
                for (int cut=0;cut<3;cut++)
                {
                    Vector3 Edge(int i,float halfWidth)
                    {
                        float t = i/10f;
                        float a = .56f - .93f*t - .13f*cut - (cut==1 ? .48f*t*t : 0);
                        float depth = -1.57f + .087f*cut + .096f*t + .009f*Sin(7*t);
                        return At(side==1?a:PI-a, depth+halfWidth*Sin(PI*t), .013f);
                    }
                    for(int i=0;i<10;i++)
                    {
                        Patch(Edge(i,-.027f),Edge(i+1,-.027f),Edge(i+1,0),Edge(i,0),new("702225"));
                        Patch(Edge(i,0),Edge(i+1,0),Edge(i+1,.027f),Edge(i,.027f),new("c3412f"));
                    }
                }
            }
            else
            {
                void Wrap(float z, float width, float radius, float slope, Color col)
                {
                    Vector3 Edge(int i,float d) {
                        float a=Tau*i/32;
                        return At(a,z+width*d+slope*Sin(a),radius);
                    }
                    for (int i=0;i<32;i++)
                        Patch(Edge(i,-1),Edge(i+1,-1),Edge(i+1,1),Edge(i,1),col);
                }
                Wrap(-1.427f,.166f,.017f,0,hem);
                Wrap(-1.427f,.155f,.024f,0,linen);
                Wrap(-1.423f,.067f,.031f,.104f,new("cdbb90"));
                Wrap(-1.423f,.06f,.035f,.104f,new("fff1cf"));
                Wrap(-1.417f,.026f,.04f,-.096f,canvas);
                Wrap(-1.417f,.007f,.043f,-.096f,new("7ba78e"));
            }
            return Finish();
        }

        // A folded cloth pouch tied with a yellow cord. Only death caches
        // use the tall pennant so that stray items never look like casualties.
        public ArrayMesh Pouch()
        {
            Vector3 Ring(int i,float y,float radius)
            {
                float a=i*Tau/20;
                float r=radius*(1+.062f*Cos(5*a)+.05f*Sin(7*a));
                return new(.31f*r*Cos(a)+.112f*y, y+.012f*Sin(5*a), .243f*r*Sin(a));
            }
            void Strip(float lo,float hi,float a,float b,Color tint)
            {
                for(int i=0;i<20;i++)
                    Patch(Ring(i,lo,a),Ring(i,hi,b),Ring(i+1,hi,b),Ring(i+1,lo,a),tint);
            }
            Strip(-.057f,.06f,.69f,1,hide);
            Strip(.06f,.225f,1,.93f,new("c07844"));
            Strip(.225f,.253f,.93f,.86f,linen);
            Strip(.253f,.36f,.86f,.32f,new("d08d4c"));
            Strip(.36f,.395f,.32f,.28f,gold);
            Strip(.395f,.481f,.28f,.56f,new("e1a461"));
            Strip(.481f,.425f,.56f,0,hem);
            Cord(new(.025f,.391f,.066f),new(-.147f,.268f,.192f),.016f,gold);
            Cord(new(.063f,.391f,.066f),new(.13f,.239f,.221f),.017f,gold);
            return Finish();
        }

        public ArrayMesh TravelPack()
        {
            // Canvas sack and leather base. Two rows of riveted straps hold
            // a rolled blanket, with a curved sewn flap opening to the south.
            Vector3 P(int i,float y,float r)
            {
                float a = Tau*i/16;
                float Soft(float t)=>CopySign(Pow(Abs(t),.53f),t);
                return new(.37f*Soft(Cos(a))*r, y, .222f*Soft(Sin(a))*r-.055f*y);
            }
            void Belt(float bottom,float top,float lo,float hi,Color col)
            {
                for(int i=0;i<16;i++)Patch(P(i,bottom,lo),P(i,top,hi),P(i+1,top,hi),P(i+1,bottom,lo),col);
            }
            Belt(-.04f,.112f,.76f,1,hide);
            Belt(.112f,.13f,1,1,hem);
            Belt(.13f,.418f,1,.95f,canvas);
            Belt(.418f,.451f,.95f,1.04f,hide);
            Belt(.451f,.472f,1.04f,1.04f,hem);
            Belt(.472f,.63f,1.04f,.94f,new("577e70"));
            Belt(.63f,.69f,.94f,.64f,canvas);
            for(int i=0;i<16;i++)Triangle(new(0,.69f,-.039f),P(i,.69f,.64f),P(i+1,.69f,.64f),canvas);
            Vector3 Roll(float x)=>new(x,.742f,-.04f);
            Cord(Roll(-.448f),Roll(.448f),.136f,new("bd7846"));
            foreach(int sign in new[]{1,-1})
            {
                Cord(Roll(sign*.441f),Roll(sign*.451f),.103f,hide);
                Cord(Roll(sign*.45f),Roll(sign*.453f),.085f,hem);
                Cord(Roll(sign*.45f),Roll(sign*.454f),.042f,hide);
                float x=sign*.204f;
                Cord(Roll(x-.032f),Roll(x+.032f),.145f,hide);
                foreach(int face in new[]{1,-1})
                {
                    Vector3 R(float y,float z,float u)=>new(x+u,y,face*z-.055f*y);
                    var seam=new (float y,float z)[]{(.025f,.19f),(.119f,.23f),(.4f,.222f),(.458f,.24f),(.616f,.222f),(.774f,.138f)};
                    for(int j=1;j<seam.Length;j++)
                    {
                        var a=seam[j-1];var b=seam[j];
                        Patch(R(a.y,a.z,-.031f),R(a.y,a.z,.031f),R(b.y,b.z,.031f),R(b.y,b.z,-.031f),hide);
                    }
                    Patch(R(.305f,.23f,-.048f),R(.305f,.23f,.048f),R(.401f,.235f,.048f),R(.401f,.235f,-.048f),brass);
                    Patch(R(.325f,.237f,-.029f),R(.325f,.237f,.029f),R(.384f,.239f,.029f),R(.384f,.239f,-.029f),hide);
                    Cord(R(.36f,.234f,0),R(.36f,.249f,0),.015f,gold);
                }
            }
            // A knot and a folded, forked pennant stand above tall grass.
            Vector3 Staff(float y)=>new(-.325f-.056f*y,y,-.127f);
            Cord(Staff(-.2f),Staff(1.9f),.035f,hide,.72f);
            Cord(Staff(1.88f),Staff(1.935f),.034f,hem,.5f);
            Vector3 Cloth(int i,float h)
            {
                float t=i/9f;
                return Staff(1.824f)+new Vector3(.724f*t-.135f*t*t*t*(1-Abs(h*2-1)),
                    -.139f*t-.36f*h+.033f*Sin(t*7.8f),.079f*Sin(t*Tau)-.126f*t);
            }
            for(int i=0;i<9;i++)
            {
                void Stripe(float a,float b,Color col)=>Patch(Cloth(i,a),Cloth(i+1,a),Cloth(i+1,b),Cloth(i,b),col);
                Stripe(0,.083f,gold); Stripe(.083f,.7f,new("f6682e"));
                Stripe(.7f,.8f,linen); Stripe(.8f,1,new("ba421b"));
            }
            for(int i=0;i<2;i++)
            {
                float y=1.492f+.31f*i;
                Cord(Staff(y-.045f),Staff(y+.039f),.045f,new("d25531"));
                Cord(Staff(y-.01f),Staff(y+.011f),.049f,linen);
            }
            return Finish();
        }
    }
}
