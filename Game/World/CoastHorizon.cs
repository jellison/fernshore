using Godot;
using System;
using System.Collections.Generic;

public partial class Coast
{
    private MeshInstance3D _sea;
    private MeshInstance3D _backdrop;
    private MeshInstance3D _shoal;
    private readonly List<(float x, float z, float width)> _stacks=new();

    private void RefreshSeabed()
    {
        // The offshore stacks are scenery. Their submerged ledges tint the
        // shallows and catch surf without adding to the walking surface.
        var bed=(float[])_surface.Clone();
        foreach (var (x,z,w) in _stacks)
        {
            int left=Math.Max(-Half,(int)MathF.Floor(x-w*2));
            int right=Math.Min(Half,(int)MathF.Ceiling(x+w*2));
            int north=Math.Max(-Half,(int)MathF.Floor(z-w*2));
            int south=Math.Min(Half,(int)MathF.Ceiling(z+w*2));
            for (int iz=north;iz<=south;iz++)
            for (int ix=left;ix<=right;ix++)
            {
                float d=MathF.Sqrt((ix-x)*(ix-x)+(iz-z)*(iz-z))/w + .08f*Hash(ix,iz);
                int index=(iz+Half)*Side+ix+Half;
                float depth=.03f+3f*MathF.Max(0,d-1.10f);
                bed[index]=Mix(MathF.Max(-depth,bed[index]),bed[index],Ease(1.5f,1.95f,d));
            }
        }
        byte[] data=new byte[_surface.Length*sizeof(float)];
        Buffer.BlockCopy(bed,0,data,0,data.Length);
        using var image=Image.CreateFromData(Side, Side, false, Image.Format.Rf, data);
        if (_bed==null) _bed=ImageTexture.CreateFromImage(image);
        else _bed.Update(image);
    }

    private void BuildHorizon(int seed)
    {
        _stacks.Clear();
        if (!_built)
        {
            var water = new ShaderMaterial { Shader=GD.Load<Shader>("res://World/CoastWater.gdshader") };
            water.SetShaderParameter("span",(float)Span);
            _sea = new MeshInstance3D {
                Name="WesternSound", Mesh=new PlaneMesh { Size=new Vector2(880,880) },
                MaterialOverride=water, CastShadow=GeometryInstance3D.ShadowCastingSetting.Off
            };
            _backdrop=new MeshInstance3D {
                Name="BackRanges",
                CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,
                MaterialOverride=new StandardMaterial3D {
                    VertexColorUseAsAlbedo=true, VertexColorIsSrgb=true,
                    ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,
                    CullMode=BaseMaterial3D.CullModeEnum.Disabled
                }
            };
            _shoal=new MeshInstance3D {
                Name="TidalRocks",
                MaterialOverride=new StandardMaterial3D {
                    VertexColorUseAsAlbedo=true, VertexColorIsSrgb=true,
                    Roughness=1, CullMode=BaseMaterial3D.CullModeEnum.Disabled
                }
            };
            AddChild(_sea);
            AddChild(_backdrop);
            AddChild(_shoal);
        }

        var rng=new Random(seed);
        var vertices=new List<Vector3>();
        var normals=new List<Vector3>();
        var colors=new List<Color>();
        float Rand(float min,float max)=>Mix(min,max,rng.NextSingle());

        void Tri(Vector3 a,Vector3 b,Vector3 c,Color ca,Color cb,Color cc)
        {
            var normal=(c-a).Cross(b-a).Normalized();
            if (normal.LengthSquared()<.2f) return;
            vertices.Add(a); vertices.Add(b); vertices.Add(c);
            colors.Add(ca); colors.Add(cb); colors.Add(cc);
            normals.Add(normal); normals.Add(normal); normals.Add(normal);
        }

        // Painted distant ridges: asymmetrical summits, side spurs, dipping snow field.
        void Mountains(float radius,bool far)
        {
            int slices=far?163:192;
            float[] band={0f,.29f,.58f,.83f,1f};
            Color[] shadow=far ?
                new Color[] {new("7994a5"),new("7392a5"),new("687f9e"),new("818bad"),new("b0b4c9")} :
                new Color[] {new("4c727c"),new("587a88"),new("547381"),new("677e97"),new("7d89a4")};
            Color[] light=far ?
                new Color[] {new("879dab"),new("8c9cb1"),new("a7a4b6"),new("c9b5b4"),new("ffe0c5")} :
                new Color[] {new("567973"),new("65897a"),new("859681"),new("ad9f8f"),new("dda881")};
            var rock=new Vector3[slices,band.Length];
            Vector3 sun = new Vector3(-.91f,.12f,.4f).Normalized();
            for(int j=0;j<slices;j++)
            {
                float ang=Mathf.Tau*j/slices;
                float openWater=Ease(.48f,.91f,-MathF.Sin(ang));
                float broad=Noise(2+MathF.Cos(ang)*4,MathF.Sin(ang)*4);
                float fringe=Noise(MathF.Cos(ang)*21,12+MathF.Sin(ang)*21);
                float peak=(far ? 83f : 41f) + broad*(far?29f:20f) + fringe*(far?23f:13f) + Rand(-8f,8f);
                float a=ang>MathF.PI?ang-Mathf.Tau:ang;
                // Staged skyline above the inland trail.
                if (far && MathF.Abs(a)<.85f)
                {
                    float hero=Math.Max(0f,1f-MathF.Abs(a+.185f)/.375f);
                    float shoulder=Math.Max(0f,1f-MathF.Abs(a-.42f)/.25f);
                    peak=Mix(peak,66f+71f*hero+51f*shoulder+Rand(-8,8),Ease(.85f,.58f,MathF.Abs(a)));
                }
                peak=Mix(peak,far?Rand(0,8):Rand(-8,4),openWater);
                float spur=Rand(-15,16);
                for(int k=0;k<band.Length;k++)
                {
                    float blend=band[k];
                    float h=Mix(-4f,peak,blend);
                    if (k>0 && k<band.Length-1) h+=Rand(-6,6);
                    float theta=ang+Rand(-.012f,.012f)+blend*.075f;
                    float r=radius+(far?72:36)*blend+spur+Rand(-9,9);
                    rock[j,k]=new Vector3(MathF.Sin(theta)*r,h,-MathF.Cos(theta)*r);
                }
            }
            void Face(Vector3 a,Vector3 b,Vector3 c,int ai,int bi,int ci)
            {
                Vector3 n=(c-a).Cross(b-a).Normalized();
                float factor=Ease(-.05f,.95f,n.Dot(sun)) * Rand(.67f,1);
                float tint=Rand(.95f,1.04f);
                Color Dye(int k, float y)
                {
                    Color color=shadow[k].Lerp(light[k],factor);
                    float snow=far?Ease(88,103,y+Rand(-8,8)):0;
                    color=color.Lerp(new Color("aebdcd").Lerp(new Color("ffe2bf"),factor),snow);
                    return new Color(color.R*tint,color.G*tint,color.B*tint);
                }
                Tri(a,b,c,Dye(ai,a.Y),Dye(bi,b.Y),Dye(ci,c.Y));
            }
            for (int j=0;j<slices;j++)
            for (int k=1;k<band.Length;k++)
            {
                int next=(j+1)%slices;
                var a=rock[j,k-1];var b=rock[j,k];var c=rock[next,k];var d=rock[next,k-1];
                Face(a,b,c,k-1,k,k); Face(a,c,d,k-1,k,k-1);
            }
        }
        Mountains(265,true);
        Mountains(171,false);
        _backdrop.Mesh=MeshOf(vertices.ToArray(),normals.ToArray(),colors.ToArray());
        vertices.Clear(); normals.Clear(); colors.Clear();

        // Broken basalt stacks in the tidal shallows. The broad side of each stack
        // rises vertically while the sea-facing side fans out into a scree skirt.
        void Stack(float x,float z,float w,float h)
        {
            while (x>-52 && (Height(x+w*1.4f,z)>-.95f || Height(x+w,z-w)>-.95f || Height(x+w,z+w)>-.95f))
                x-=1;
            _stacks.Add((x,z,w));
            int sides=7;
            float lean=Rand(-.25f,.24f)*w, angle=Rand(0,1);
            var bottom=new Vector3[sides];
            var ledge=new Vector3[sides];
            var crown=new Vector3[sides];
            var black=new Color("3d5255");
            var mid=new Color("455661").Lerp(new Color("82786c"),Rand(.05f,.9f));
            var cap=mid.Lerp(new Color("baa976"),.56f);
            var tip=new Vector3(x+lean,h,z);
            for(int i=0;i<sides;i++)
            {
                float a=angle+i*Mathf.Tau/sides;
                var d=new Vector3(MathF.Sin(a),0,MathF.Cos(a))*w*Rand(.85f,1.2f);
                bottom[i]=new Vector3(x,-1f,z)+d*1.18f;
                ledge[i]=new Vector3(x,.23f*h,z)+d*Rand(.74f,.93f);
                crown[i]=new Vector3(x+lean*.87f,Rand(.69f,.96f)*h,z)+d*Rand(.31f,.65f);
            }
            for (int i=0;i<sides;i++)
            {
                int k=(i+1)%sides;
                Tri(bottom[i],ledge[i],ledge[k],black,mid,mid);
                Tri(bottom[i],ledge[k],bottom[k],black,mid,black);
                Tri(ledge[i],crown[i],crown[k],mid,mid,cap);
                Tri(ledge[i],crown[k],ledge[k],mid,cap,mid);
                Tri(crown[i],tip,crown[k],cap,cap,cap);
            }
        }
        Stack(-23,-47,5.2f,9.3f);
        Stack(-18.5f,-43,2.4f,4.1f);
        Stack(-44,-62,8f,14);
        Stack(-51,-58,5f,7);
        for(int i=0;i<20;i++)
        {
            float z=Rand(-120,118);
            float x=Rand(-121,-53);
            float size=Rand(2,8);
            // Leave the mouth of the bay open to the horizon.
            float height=Rand(.52f,2.35f)*size*Mix(.22f,1,Ease(10,41,MathF.Abs(z)));
            Stack(x,z,size,height);
            Stack(x+size*.53f,z-size*.85f,size*Rand(.36f,.73f),height*Rand(.21f,.57f));
        }
        _shoal.Mesh=MeshOf(vertices.ToArray(),normals.ToArray(),colors.ToArray());
        RefreshSeabed();
        if (!_built)
            ((ShaderMaterial)_sea.MaterialOverride).SetShaderParameter("sea_floor",_bed);
    }
}
