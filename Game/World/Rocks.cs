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
    float Size,Vector3 Proportions,float Sunk=0)
{
    // Only boulders and slabs stop anyone. Smaller rocks are below the knee.
    public bool Solid=>Kind>=RockKind.Boulder;
    public Basis Basis=>new Basis(Vector3.Up,Yaw).ScaledLocal(Proportions*Size);
    // How far it can reach from its position in any direction.
    public float Reach=>Size*.5f*Max(Proportions.X,Proportions.Z)*1.1f;

    // Built into a face. Sunk is how far its base lies below the untouched
    // ground at its position, and only these rocks use it.
    public bool InFace=>Flora.InFaceSlots(Slot);
    public int Slot=>(int)Id&((1<<SlotBits)-1);

    internal const int SlotBits=9;
    const int TileBias=1<<19;
    internal static long IdAt(Vector2I tile,int slot)=>
        ((long)(tile.X+TileBias)<<(20+SlotBits)) | ((long)(tile.Y+TileBias)<<SlotBits) | (uint)slot;
    internal static Vector2I TileOf(long id)=>
        new((int)(id>>(20+SlotBits))-TileBias,(int)((id>>SlotBits)&0xfffff)-TileBias);
}

public partial class Coast
{
    internal sealed partial class Survey
    {
        /// <summary>
        /// The only test of where rocks may lie. Add a corridor, a road or any other
        /// reserved ground here. A solid rock needs its whole footprint clear. A
        /// knee-high one keeps its middle off cleared ground. Small stones are walked
        /// over, so they only avoid water and sheer drops.
        /// Heights are the untouched ones, so edits never change the answer.
        /// Rocks built into a face have their own rule, FaceGround.
        /// </summary>
        public bool RockGround(float x,float z,float reach,RockKind kind)
        {
            bool solid=kind>=RockKind.Boulder;
            if(solid && !SolidGround(x,z,reach))return false;
            float h=Height(x,z);
            if(h<(solid?.75f:.32f) || kind!=RockKind.Stone && Clear(x,z))return false;
            float low=h,high=h;
            int sides=solid?8:4;
            reach=Max(reach,.4f);
            for(int i=0;i<sides;i++)
            {
                float a=i*Tau/sides,px=x+reach*Cos(a),pz=z+reach*Sin(a);
                if(solid && Clear(px,pz))return false;
                float edge=Height(px,pz);
                low=Min(low,edge);high=Max(high,edge);
            }
            return high-low<(solid?.9f:1.6f)*reach;
        }

        /// <summary>
        /// Room for a trunk, a boulder or a supply of this radius on broken ground.
        /// It keeps off the ways between levels. A pack animal must also be able to
        /// walk right around it, so it can't close a gap between itself and a face.
        /// </summary>
        public bool SolidGround(float x,float z,float radius)=>
            !NearFace(x,z,radius+Flora.Passage) && !NearPath(x,z,radius);

        /// <summary>Loose supplies block nobody, but never hang on a face or crowd a way up.</summary>
        public bool SupplyGround(float x,float z,bool timber)=>
            (timber?SolidGround(x,z,.5f):!NearFace(x,z,1) && !NearPath(x,z,.5f));

        /// <summary>
        /// Whether a rock in a face may reach this far. Its open side needs a strip
        /// as wide as a pack animal, without a second face or a way up in it, so
        /// that the ground around it stays in one piece.
        /// </summary>
        public bool FaceGround(float x,float z,float reach,Vector2 open)
        {
            if(Height(x,z)<1.5f || Clear(x,z) || NearPath(x,z,reach+.4f))return false;
            const float body=Expedition.DinoRadius+.07f;
            for(int i=-2;i<=2;i++)
            {
                var p=new Vector2(x,z)+open.Rotated(i*.6f)*(reach+body+.1f);
                if(NearFace(p.X,p.Y,body))return false;
            }
            return true;
        }

        // The nearest cell of a face, by its middle.
        public bool FindFace(Vector2 from,int reach,out Vector2 on)
        {
            on=default;
            float best=float.PositiveInfinity;
            int x=Mathf.FloorToInt(from.X),z=Mathf.FloorToInt(from.Y);
            for(int j=z-reach;j<=z+reach;j++)
            for(int i=x-reach;i<=x+reach;i++)
            {
                float d=from.DistanceSquaredTo(new(i+.5f,j+.5f));
                if(d>=best || !IsFace(i,j))continue;
                best=d;on=new(i+.5f,j+.5f);
            }
            return float.IsFinite(best);
        }
        // Rise per metre along each axis, over the width of one cell either side.
        public Vector2 Rise(Vector2 p)=>new(
            .5f*(Height(p.X+1,p.Y)-Height(p.X-1,p.Y)),
            .5f*(Height(p.X,p.Y+1)-Height(p.X,p.Y-1)));
    }

    internal bool RockGround(float x,float z,float reach,RockKind kind)=>GroundAt(x,z).RockGround(x,z,reach,kind);
    internal bool SolidGround(float x,float z,float radius)=>!Continental || GroundAt(x,z).SolidGround(x,z,radius);
    internal bool SupplyGround(float x,float z,bool timber)=>!Continental || GroundAt(x,z).SupplyGround(x,z,timber);
}
