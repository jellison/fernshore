using Godot;
using System;
using System.Collections.Generic;

/// <summary>Set dressing for the brush takes. Shrubs and saplings from the game's own
/// plant shapes fold over when a head comes through. The game cannot do this yet.</summary>
internal partial class ThorncrestBrush : Node3D
{
    sealed class Plant { internal Node3D Node; internal Vector2 At; internal float Size,Fall,Speed,Heading; internal Basis Rest; internal bool Down; }
    struct Leaf { internal Vector3 At,Launch; internal float Born,Spin,Size,Floor; internal Vector3 Axis; internal bool Free; }
    readonly List<Plant> plants=new();
    readonly List<Leaf> leaves=new();
    readonly Random dice=new(41);
    MultiMesh cloud;
    Mesh shrub,sapling;
    Coast land;
    float clock;
    float Range(float a,float b)=>a+(b-a)*dice.NextSingle();

    internal ThorncrestBrush(Coast land)=>this.land=land;

    public override void _Ready()
    {
        var wood=Woodland.Material("Wood");
        wood.SetShaderParameter("bast",GD.Load<Texture2D>("res://World/Bast.png"));
        var spray=new ShaderMaterial{Shader=GD.Load<Shader>("res://World/Overhang.gdshader")};
        spray.SetShaderParameter("spray",GD.Load<Texture2D>("res://World/Spray.png"));
        var shape=new FloraShape(2428);shape.Shrub();shrub=shape.Create(wood,spray);
        shape=new FloraShape(1455);shape.Pine(new("213d37"),new("657940"),7.8f,1.53f);sapling=shape.Create(wood,spray);
        var data=new Godot.Collections.Array();data.Resize((int)Mesh.ArrayType.Max);
        data[(int)Mesh.ArrayType.Vertex]=new Vector3[]{new(-.5f,0,0),new(0,.06f,-.24f),new(.5f,0,0),new(-.5f,0,0),new(.5f,0,0),new(0,.06f,.24f)};
        var blade=new ArrayMesh();blade.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,data);
        blade.SurfaceSetMaterial(0,new StandardMaterial3D{VertexColorUseAsAlbedo=true,CullMode=BaseMaterial3D.CullModeEnum.Disabled,ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded});
        cloud=new MultiMesh{Mesh=blade,TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,UseColors=true,InstanceCount=700,VisibleInstanceCount=0};
        AddChild(new MultiMeshInstance3D{Multimesh=cloud,ExtraCullMargin=40,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off});
    }

    internal void Clear()
    {
        foreach(var p in plants)p.Node.QueueFree();
        plants.Clear();leaves.Clear();cloud.VisibleInstanceCount=0;clock=0;
    }

    internal void Grow(Vector2 at,float size,bool tall=false)
    {
        var node=new MeshInstance3D{Mesh=tall?sapling:shrub};AddChild(node);
        var rest=new Basis(Vector3.Up,Range(0,6.28f)).Scaled(Vector3.One*size);
        node.Transform=new(rest,new(at.X,land.Height(at.X,at.Y)-.06f,at.Y));
        plants.Add(new Plant{Node=node,At=at,Size=tall?size*5:size,Rest=rest});
    }

    void Shed(Vector3 at,Vector3 launch,bool free,float size)
    {
        if(leaves.Count>=cloud.InstanceCount)return;
        string[] tones={"46734c","568359","7d9a4e","9c974a","c98a43"};
        cloud.SetInstanceColor(leaves.Count,new Color(tones[dice.Next(tones.Length)]));
        leaves.Add(new Leaf{At=at,Launch=launch,Born=clock,Spin=Range(-9,9),Size=size,Free=free,Floor=land.Height(at.X,at.Z)+.03f,
            Axis=new Vector3(Range(-1,1),Range(-.3f,1),Range(-1,1)).Normalized()});
    }

    /// <summary>Fold anything within reach of the brow away from it.</summary>
    internal void Press(Vector2 brow,Vector2 way,float reach)
    {
        foreach(var p in plants){
            if(p.Down || brow.DistanceTo(p.At)>reach)continue;
            p.Down=true;
            var side=new Vector2(-way.Y,way.X);
            var away=(way*1.1f+side*Mathf.Sign((p.At-brow).Dot(side))*.8f).Normalized();
            p.Heading=Mathf.Atan2(away.X,away.Y);
            var root=p.Node.Position;
            for(int i=0;i<18+(int)(9*p.Size);i++)
                Shed(root+new Vector3(Range(-.5f,.5f)*p.Size,Range(.3f,1)*p.Size,Range(-.5f,.5f)*p.Size),
                    new(way.X*Range(.2f,2.2f)+Range(-1.3f,1.3f),Range(1.2f,3.6f),way.Y+Range(-1.3f,1.3f)),true,Range(.13f,.26f));
        }
    }

    internal int Stick(Vector3 at){Shed(at,default,false,Range(.20f,.32f));return leaves.Count-1;}
    internal void Hold(int i,Vector3 at){var l=leaves[i];if(!l.Free){l.At=at;leaves[i]=l;}}
    internal void Fling(int i,Vector3 launch){var l=leaves[i];if(l.Free)return;l.Free=true;l.Born=clock;l.Launch=launch;leaves[i]=l;}

    internal void Step(float d)
    {
        clock+=d;
        foreach(var p in plants){
            if(!p.Down)continue;
            p.Speed+=(26*(1.36f-p.Fall)-5.5f*p.Speed)*d;p.Fall+=p.Speed*d;
            var axis=new Vector3(Mathf.Cos(p.Heading),0,-Mathf.Sin(p.Heading));
            p.Node.Basis=new Basis(axis,Mathf.Min(p.Fall,1.48f))*p.Rest;
        }
        for(int i=0;i<leaves.Count;i++){
            var l=leaves[i];
            float t=l.Free?clock-l.Born:0;
            float glide=(1-Mathf.Exp(-1.7f*t))/1.7f;            // light, so the air stops them early
            var at=l.At+l.Launch*glide+new Vector3(.12f*Mathf.Sin(5*t+i),-1.7f*t*t/(1+.35f*t),.10f*Mathf.Cos(4*t+i))*Mathf.Min(1,t*3);
            bool down=at.Y<l.Floor;if(down)at.Y=l.Floor;
            float turn=down?i:l.Spin*Mathf.Min(t,1.6f)+i;
            cloud.SetInstanceTransform(i,new(new Basis(down?Vector3.Up:l.Axis,turn).Scaled(Vector3.One*l.Size),at));
        }
        cloud.VisibleInstanceCount=leaves.Count;
    }
}
