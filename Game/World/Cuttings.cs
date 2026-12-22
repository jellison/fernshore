using Godot;
using System;
using static System.MathF;

// One transient batch per nearby harvest. Local-space gravity ends at the
// terrain plane already fitted to the patch, including on sloping ground.
internal sealed class Cuttings
{
    private static ArrayMesh chip;
    private static ArrayMesh Chip()
    {
        Vector3 a=new(-.5f,0,0),b=new(0,.19f,-.36f),c=new(.5f,0,.06f),d=new(.14f,.24f,.39f),e=new(0,-.26f,0);
        using var data=new Godot.Collections.Array();
        data.Resize((int)Mesh.ArrayType.Max);
        data[(int)Mesh.ArrayType.Vertex]=new Vector3[]{a,b,c,a,c,d,e,a,b,e,b,c,e,c,d,e,d,a};
        var mesh=new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,data);
        mesh.SurfaceSetMaterial(0,new StandardMaterial3D {
            VertexColorUseAsAlbedo=true,CullMode=BaseMaterial3D.CullModeEnum.Disabled,
            ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded
        });
        return mesh;
    }

    private readonly record struct Fleck(Vector3 Start,Vector3 Launch,Vector3 Axis,Vector3 Size,float Spin,float Life);
    private readonly Fleck[] pieces;
    private readonly MultiMeshInstance3D burst;
    private readonly MultiMesh mesh;
    private readonly bool light;
    private readonly string kind;
    private float age;
    public readonly ForageArt Plant;

    public Cuttings(ForageArt patch,string type,int seed)
    {
        Plant=patch;
        kind=type;
        light=kind is "bloom" or "poppy" or "reed";
        age=kind is "timber" or "poppy"?-.117f:-.01f;
        pieces=new Fleck[kind=="timber"?32:light?24:18];
        mesh=new MultiMesh {
            Mesh=chip??=Chip(),TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,
            UseColors=true,InstanceCount=pieces.Length
        };
        burst=new MultiMeshInstance3D {
            Multimesh=mesh,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,Visible=false
        };
        patch.AddChild(burst);
        string[] colors=kind switch {
            "bloom"=>["ffb431","ffde69","e56a18","a1bd43"],
            "reed"=>["77cbe6","d9fafb","40749e","a9bd54"],
            "poppy"=>["eb97f4","b378df","6e468c","ffd15d"],
            "stone"=>["94c8dc","c1e8f2","426285","f9edbb"],
            _=>["d38742","f7c075","784733","ffd79a"]
        };
        var rng=new Random(seed+935);
        float Range(float a,float b)=>a+(b-a)*rng.NextSingle();
        for(int i=0;i<pieces.Length;i++)
        {
            Vector3 ray=new(Cos(2.4f*i),0,Sin(2.4f*i));
            var size=kind switch {
                "timber" or "wood"=>new Vector3(.184f,.047f,.071f),
                "stone"=>new Vector3(.094f,.085f,.098f),
                _=>new Vector3(.117f,.029f,.089f)
            };
            var p=ray*Range(.03f,.32f)+Vector3.Up*(light?Range(.42f,.89f):Range(.12f,.28f));
            var v=ray*Range(.54f,light?1.39f:2.32f)+Vector3.Up*Range(.67f,light?1.78f:3.25f);
            pieces[i]=new Fleck(p,v,(ray+Vector3.Up*Range(-.74f,.74f)).Normalized(),
                size*Range(.55f,1.24f),Range(-19,19),light?Range(.63f,1.12f):Range(.39f,.78f));
            mesh.SetInstanceColor(i,new Color(colors[i%colors.Length]));
        }
    }

    public bool Advance(float dt,CoastAudio audio)
    {
        age+=dt;
        if(age<0)return true;
        if(!burst.Visible)
        {
            Plant.Impact();
            audio.Gather(kind,Plant.GlobalPosition+Vector3.Up*(light?.68f:.27f));
            burst.Visible=true;
        }
        if(age>=1.12f || !Plant.Spent || !Plant.Visible)
        {
            burst.QueueFree();
            return false;
        }
        for(int i=0;i<pieces.Length;i++)
        {
            var f=pieces[i];
            float t=Min(age,f.Life);
            float travel=light?(1-Exp(-2*t))*.5f:t;
            var p=f.Start+f.Launch*travel;
            p.Y-=(light?1.89f:5.83f)*t*t;
            if(light)p.X+=.114f*Sin(t*8+i)*t;
            p.Y=Max(.021f,p.Y);
            float size=1-Mathf.SmoothStep(.5f,1,t/f.Life);
            var basis=new Basis(f.Axis,f.Spin*t)*Basis.FromScale(f.Size*size);
            mesh.SetInstanceTransform(i,new Transform3D(basis,p));
        }
        return true;
    }
}
