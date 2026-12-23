using Godot;
using System.Collections.Generic;

public partial class Coast
{
    // A distant, visual-only surface for the debug camera. Use the existing
    // tile indices with a 16 m spacing. No colliders, saves or extra actors.
    const int FlightStep=16, FlightSpan=Tile*FlightStep, FlightRadius=3;
    readonly Dictionary<Vector2I,MeshInstance3D> horizon=new();
    ShaderMaterial horizonMaterial;
    Vector2I horizonCenter;
    // West, north, east and south edge of the detailed ground.
    Vector4 _detailed;

    /// <summary>The area where every tile is loaded. The distant surface leaves it alone.</summary>
    internal void Detailed(Vector2I center,int radius)
    {
        _detailed=new((center.X-radius)*Tile,(center.Y-radius)*Tile,(center.X+radius+1)*Tile,(center.Y+radius+1)*Tile);
        horizonMaterial?.SetShaderParameter("detailed",_detailed);
    }

    internal void UpdateHorizon(Vector2 eye)
    {
        var center=(Vector2I)(eye/FlightSpan).Floor();
        if(horizon.Count>0 && horizonCenter==center)return;
        horizonCenter=center;
        horizonMaterial??=Woodland.Material("FlightHorizon");
        horizonMaterial.SetShaderParameter("detailed",_detailed);
        foreach(var (key,node) in horizon)
        {
            var delta=(key-horizonCenter).Abs();
            if(delta.X<=FlightRadius && delta.Y<=FlightRadius)continue;
            horizon.Remove(key);
            node.QueueFree();
        }
        for(int z=-FlightRadius;z<=FlightRadius;z++)
        for(int x=-FlightRadius;x<=FlightRadius;x++)
        {
            var key=horizonCenter+new Vector2I(x,z);
            if(horizon.ContainsKey(key))continue;
            // One more sample on each side, for the lowest ground around each.
            const int apron=Tile+3;
            var heights=new float[apron*apron];
            for(int j=0,m=0;j<apron;j++)
            for(int i=0;i<apron;i++)
                heights[m++]=Vertex(key.X*FlightSpan+(i-1)*FlightStep,key.Y*FlightSpan+(j-1)*FlightStep);
            var vertices=new Vector3[(Tile+1)*(Tile+1)];
            var lowest=new Vector2[vertices.Length];
            int n=0;
            for(int j=0;j<=Tile;j++)
            for(int i=0;i<=Tile;i++)
            {
                int px=key.X*FlightSpan+i*FlightStep,pz=key.Y*FlightSpan+j*FlightStep;
                int m=(j+1)*apron+i+1;
                float low=heights[m];
                for(int b=-1;b<=1;b++)
                for(int a=-1;a<=1;a++)low=System.Math.Min(low,heights[m+b*apron+a]);
                lowest[n]=new(low,0);
                vertices[n++]=new Vector3(px,heights[m],pz);
            }
            using var arrays=new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex]=vertices;
            arrays[(int)Mesh.ArrayType.TexUV]=lowest;
            arrays[(int)Mesh.ArrayType.Index]=_faces;
            var mesh=new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
            var draw=new MeshInstance3D {
                Mesh=mesh,MaterialOverride=horizonMaterial,ExtraCullMargin=12,
                CastShadow=GeometryInstance3D.ShadowCastingSetting.Off
            };
            AddChild(draw);
            horizon.Add(key,draw);
        }
    }

    internal void ClearHorizon()
    {
        foreach(var tile in horizon.Values)tile.QueueFree();
        horizon.Clear();
        horizonMaterial=null;
    }
}
