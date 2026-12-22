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
        if(Wilderness)return;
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
            var water = Woodland.Material("CoastWater");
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
                    ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded, DisableFog=true,
                    CullMode=BaseMaterial3D.CullModeEnum.Disabled
                }
            };
            _shoal=new MeshInstance3D {
                Name="TidalRocks",
                MaterialOverride=Woodland.Material("CoastStone")
            };
            AddChild(_sea);
            AddChild(_backdrop);
            AddChild(_shoal);
        }

        _sea.Visible=_shoal.Visible=!Wilderness;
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

        // Paint mountain folds on nested ridgelines. Bending each crest progressively
        // downslope creates hanging valleys, fluting and broken snow pockets.
        void Mountains(float radius,bool far)
        {
            const int slices=536, levels=12;
            var ridge=new Vector3[slices,levels+1];
            var sun=new Vector3(-.81f,.41f,.17f).Normalized();
            for(int j=0;j<slices;j++)
            {
                float a=Mathf.Tau*j/slices;
                float ax=MathF.Cos(a),az=MathF.Sin(a);
                float openWater=Wilderness?0:Ease(.51f,.94f,-az);
                float relief=Noise(2+ax*4,az*4);
                float folds=Noise(ax*23,12+az*23);
                float spine=Noise(ax*38+16,az*38)*5+Noise(ax*59,az*59)*3.5f;
                float peak=(far?88:34)+relief*(far?30:13)+folds*(far?19:9);
                if (a>MathF.PI) a-=Mathf.Tau;
                if (far && !Wilderness)
                {
                    float hero=Math.Max(0f,1f-MathF.Abs(a+.205f)/.435f);
                    float tooth=Math.Max(0f,1f-MathF.Abs(a-.37f)/.305f);
                    peak=Mix(peak,64f+69*hero+52*tooth+folds*9,Ease(.83f,.55f,MathF.Abs(a)));
                }
                peak=Mix(peak+(far?1:.55f)*spine+Rand(-1.75f,1.75f),far?-3:-5,openWater);
                for(int k=0;k<=levels;k++)
                {
                    float t=k/(float)levels;
                    float stretch=Noise(12+ax*14+t*2,az*14+t);
                    float detail=Noise(ax*45+t*1.7f,az*45+t*2.6f);
                    float drape=t*(1-t)*3.6f;
                    float drift=.07f*t+drape*(.057f*Noise(ax*6+11,az*6)+.009f*stretch) + Rand(-.003f,.003f);
                    float r=radius+(far?78f:46f)*t+stretch*13+folds*7+detail*3+Rand(-1.3f,1.3f);
                    float h=Mix(-5,peak,t)+drape*(stretch*10+detail*5+Rand(-2.1f,2.1f));
                    ridge[j,k]=new Vector3(MathF.Sin(a+drift)*r,h,-MathF.Cos(a+drift)*r);
                }
            }
            var low=new Color(far?"b2bfbd":"a2b2b5");
            var high=new Color(far?"748799":"506979");
            var blush=new Color(far?"e0c9ac":"caae89");
            var frostGrey=new Color("becdd4");
            var frostGold=new Color("ffe5b9");
            void Face(Vector3 a,Vector3 b,Vector3 c)
            {
                var n=(c-a).Cross(b-a).Normalized();
                float lambert=Ease(.02f,.95f,n.Dot(sun));
                // Broad cool faces and a narrow band of warm morning light.
                float light=(far?.36f:.27f)*(.35f*lambert+.65f*Ease(.51f,.63f,lambert));
                var snow=frostGrey.Lerp(frostGold,lambert);
                float tint=Rand(.974f,1.019f);
                Color Dye(Vector3 p)
                {
                    float altitude=Ease(5f,far?104f:60,p.Y);
                    var color=low.Lerp(high,altitude).Lerp(blush,light*altitude);
                    if(far)
                    {
                        float drift=Noise(p.X*.19f,p.Z*.19f)*13f;
                        float frost=Ease(96,102,p.Y+drift+17*(MathF.Abs(n.Y)-.65f));
                        color=color.Lerp(snow,frost*.8f);
                    }
                    return new Color(color.R*tint,color.G*tint,color.B*tint);
                }
                Tri(a,b,c,Dye(a),Dye(b),Dye(c));
            }
            for(int j=0;j<slices;j++)
            {
                int next=(j+1)%slices;
                for(int k=1;k<=levels;k++)
                {
                    var a=ridge[j,k-1];var b=ridge[j,k];
                    var c=ridge[next,k];var d=ridge[next,k-1];
                    Face(a,b,c);Face(a,c,d);
                }
                if(far||ridge[j,levels].Y<7)continue;
                var top=ridge[j,levels];
                // The last pines beyond the playable shore overlap the blue saddle.
                var right=new Vector3(-top.Z,0,top.X).Normalized();
                for(int i=0;i<3;i++)
                {
                    var p=top.Lerp(ridge[next,levels],(i+Rand(0,.8f))/3f);
                    p-=new Vector3(p.X,0,p.Z).Normalized()*1.4f;
                    float h=Rand(2.5f,5.1f);
                    var w=right*(h*.21f);
                    var color=new Color("617a78").Lerp(new Color("a2b2b5"),Ease(52,5,p.Y)*.92f);
                    Tri(p-w-Vector3.Up*2,p+Vector3.Up*(h-2),p+w-Vector3.Up*2,color,color,color);
                }
            }
        }
        Mountains(265,true);
        Mountains(171,false);
        _backdrop.Mesh=MeshOf(vertices.ToArray(),normals.ToArray(),colors.ToArray());
        if(Wilderness)return;
        vertices.Clear(); normals.Clear(); colors.Clear();

        // Broken basalt stacks in the tidal shallows. The broad side of each stack
        // rises vertically while the sea-facing side fans out into a scree skirt.
        void Stack(float x,float z,float w,float h)
        {
            while (x>-52 && (Height(x+w*1.4f,z)>-.95f || Height(x+w,z-w)>-.95f || Height(x+w,z+w)>-.95f))
                x-=1;
            _stacks.Add((x,z,w));
            int sides=12;
            float lean=Rand(-.25f,.24f)*w, angle=Rand(0,1);
            var bottom=new Vector3[sides];
            var ledge=new Vector3[sides];
            var belt=new Vector3[sides];
            var shelf=new Vector3[sides];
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
                ledge[i]=new Vector3(x,.07f*h,z)+d*Rand(.9f,1.05f);
                belt[i]=new Vector3(x+lean*.26f,Rand(.19f,.26f)*h,z)+d*Rand(.71f,.89f);
                shelf[i]=new Vector3(x+lean*.69f,Rand(.58f,.68f)*h,z)+d*Rand(.64f,.77f);
                crown[i]=new Vector3(x+lean*.87f,Rand(.69f,.96f)*h,z)+d*Rand(.31f,.65f);
            }
            for (int i=0;i<sides;i++)
            {
                int k=(i+1)%sides;
                Tri(bottom[i],ledge[i],ledge[k],black,mid,mid);
                Tri(bottom[i],ledge[k],bottom[k],black,mid,black);
                var stratum=mid.Lerp(black,Rand(.03f,.38f));
                Tri(ledge[i],belt[i],belt[k],black,mid,mid);
                Tri(ledge[i],belt[k],ledge[k],black,mid,black);
                Tri(belt[i],shelf[i],shelf[k],mid,stratum,stratum);
                Tri(belt[i],shelf[k],belt[k],mid,stratum,mid);
                Tri(shelf[i],crown[i],crown[k],stratum,mid,cap);
                Tri(shelf[i],crown[k],shelf[k],stratum,cap,stratum);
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
        ((ShaderMaterial)_sea.MaterialOverride).SetShaderParameter("sea_floor",_bed);
    }
}
