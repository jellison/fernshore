using Godot;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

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

    // Patches whose heights are being sampled on other threads.
    readonly Dictionary<Vector2I,Task<float[]>> _sketches=new();
    // Making a mesh takes the main thread, so only a few are made at a time.
    const int PatchesPerTick=4;
    // One more sample on each side, for the lowest ground around each.
    const int Apron=Tile+3;

    /// <summary>
    /// Keep the distant surface centered below the eye. Call this every tick with
    /// how far the player sees of it, or zero to prepare it out of sight. Returns
    /// whether every patch is in place, and shows them all once it is. After that,
    /// new patches start beyond the view, and one that is reached before it was
    /// ready is finished on the spot.
    /// </summary>
    internal bool UpdateHorizon(Vector2 eye,float view)
    {
        var center=(Vector2I)(eye/FlightSpan).Floor();
        if(horizonMaterial==null || horizonCenter!=center)PlanHorizon(center);
        if(_sketches.Count==0)return true;
        int left=PatchesPerTick;
        foreach(var (key,sketch) in _sketches)
        {
            if(Away(key,eye)>=view && (left<=0 || !sketch.IsCompleted))continue;
            left--;
            _sketches.Remove(key);
            horizon.Add(key,PatchOf(key,sketch.GetAwaiter().GetResult(),view>0));
        }
        if(_sketches.Count>0)return false;
        foreach(var patch in horizon.Values)patch.Visible=true;
        return true;
    }

    private void PlanHorizon(Vector2I center)
    {
        horizonCenter=center;
        horizonMaterial??=Woodland.Material("FlightHorizon");
        horizonMaterial.SetShaderParameter("detailed",_detailed);
        bool Wanted(Vector2I key)=>Math.Abs(key.X-center.X)<=FlightRadius && Math.Abs(key.Y-center.Y)<=FlightRadius;
        foreach(var key in _sketches.Keys)
            if(!Wanted(key))_sketches.Remove(key);
        foreach(var (key,node) in horizon)
        {
            if(Wanted(key))continue;
            horizon.Remove(key);
            node.QueueFree();
        }
        for(int z=-FlightRadius;z<=FlightRadius;z++)
        for(int x=-FlightRadius;x<=FlightRadius;x++)
        {
            var key=center+new Vector2I(x,z);
            if(!horizon.ContainsKey(key) && !_sketches.ContainsKey(key))
                _sketches.Add(key,Task.Run(()=>Sketch(key)));
        }
    }

    // A pure function of the seed, safe on any thread.
    private float[] Sketch(Vector2I key)
    {
        var heights=new float[Apron*Apron];
        for(int j=0,m=0;j<Apron;j++)
        for(int i=0;i<Apron;i++)
            heights[m++]=NaturalVertex(key.X*FlightSpan+(i-1)*FlightStep,key.Y*FlightSpan+(j-1)*FlightStep);
        return heights;
    }

    private MeshInstance3D PatchOf(Vector2I key,float[] heights,bool visible)
    {
        if(_edits.Count>0)
            for(int j=0,m=0;j<Apron;j++)
            for(int i=0;i<Apron;i++,m++)
                if(_edits.TryGetValue(SampleKey(key.X*FlightSpan+(i-1)*FlightStep,key.Y*FlightSpan+(j-1)*FlightStep),out float edit))
                    heights[m]=edit;
        var vertices=new Vector3[(Tile+1)*(Tile+1)];
        var lowest=new Vector2[vertices.Length];
        int n=0;
        for(int j=0;j<=Tile;j++)
        for(int i=0;i<=Tile;i++)
        {
            int px=key.X*FlightSpan+i*FlightStep,pz=key.Y*FlightSpan+j*FlightStep;
            int m=(j+1)*Apron+i+1;
            float low=heights[m];
            for(int b=-1;b<=1;b++)
            for(int a=-1;a<=1;a++)low=Math.Min(low,heights[m+b*Apron+a]);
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
            Mesh=mesh,MaterialOverride=horizonMaterial,ExtraCullMargin=12,Visible=visible,
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(draw);
        return draw;
    }

    // The nearest edge of the surface that is still missing, for the checks.
    internal float HorizonGap(Vector2 eye)
    {
        float gap=float.PositiveInfinity;
        for(int z=-FlightRadius;z<=FlightRadius;z++)
        for(int x=-FlightRadius;x<=FlightRadius;x++)
        {
            var key=horizonCenter+new Vector2I(x,z);
            if(!horizon.TryGetValue(key,out var patch) || !patch.Visible)gap=Math.Min(gap,Away(key,eye));
        }
        return gap;
    }
    private static float Away(Vector2I key,Vector2 eye)
    {
        var corner=(Vector2)key*FlightSpan;
        return eye.DistanceTo(eye.Clamp(corner,corner+Vector2.One*FlightSpan));
    }

    // Patches still being sampled finish on their own and are never used.
    internal void ClearHorizon()
    {
        foreach(var tile in horizon.Values)tile.QueueFree();
        horizon.Clear();
        _sketches.Clear();
        horizonMaterial=null;
    }
}
