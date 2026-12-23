using Godot;
using System;
using System.Collections.Generic;
using static System.MathF;

internal enum RockKind { Stone, Cobble, Boulder, Slab }

/// <summary>
/// One rock as the seed placed it. The ID is made from its tile and its slot in
/// that tile, so it survives streaming, load order and rejected neighbours.
/// Everything a future harvest needs to put it back is here or follows from it.
/// </summary>
internal readonly record struct Rock(long Id,RockKind Kind,int Shape,Vector2 Position,float Yaw,
    float Size,Vector3 Proportions)
{
    // Only boulders and slabs stop anyone. Smaller rocks are below the knee.
    public bool Solid=>Kind>=RockKind.Boulder;
    public Basis Basis=>new Basis(Vector3.Up,Yaw).ScaledLocal(Proportions*Size);
    // How far it can reach from its position in any direction.
    public float Reach=>Size*.5f*Max(Proportions.X,Proportions.Z)*1.1f;

    internal const int SlotBits=8;
    const int TileBias=1<<19;
    internal static long IdAt(Vector2I tile,int slot)=>
        ((long)(tile.X+TileBias)<<(20+SlotBits)) | ((long)(tile.Y+TileBias)<<SlotBits) | (uint)slot;
    internal static Vector2I TileOf(long id)=>
        new((int)(id>>(20+SlotBits))-TileBias,(int)((id>>SlotBits)&0xfffff)-TileBias);
}

public partial class Coast
{
    /// <summary>
    /// The only test of where rocks may lie. Add a corridor, a road or any other
    /// reserved ground here. A solid rock needs its whole footprint clear. A
    /// knee-high one keeps its middle off cleared ground. Small stones are walked
    /// over, so they only avoid water and sheer drops.
    /// Heights are the untouched ones, so edits never change the answer.
    /// </summary>
    internal bool RockGround(float x,float z,float reach,RockKind kind)
    {
        bool solid=kind>=RockKind.Boulder;
        if(solid && !SolidGround(x,z,reach))return false;
        float h=WorldHeight(x,z,true);
        if(h<(solid?.75f:.32f) || kind!=RockKind.Stone && Clear(x,z))return false;
        float low=h,high=h;
        int sides=solid?8:4;
        reach=Max(reach,.4f);
        for(int i=0;i<sides;i++)
        {
            float a=i*Tau/sides,px=x+reach*Cos(a),pz=z+reach*Sin(a);
            if(solid && Clear(px,pz))return false;
            float edge=WorldHeight(px,pz,true);
            low=Min(low,edge);high=Max(high,edge);
        }
        return high-low<(solid?.9f:1.6f)*reach;
    }

    /// <summary>
    /// Room for a trunk, a boulder or a supply of this radius on broken ground.
    /// It keeps off the ways between levels. A pack animal must also be able to
    /// walk right around it, so it can't close a gap between itself and a face.
    /// </summary>
    internal bool SolidGround(float x,float z,float radius)=>!Continental ||
        !NearFace(x,z,radius+Flora.Passage) && !NearPath(x,z,radius);

    /// <summary>Loose supplies block nobody, but never hang on a face or crowd a way up.</summary>
    internal bool SupplyGround(float x,float z,bool timber)=>!Continental ||
        (timber?SolidGround(x,z,.5f):!NearFace(x,z,1) && !NearPath(x,z,.5f));
}
