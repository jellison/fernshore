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
    float Size,Vector3 Proportions,float Sunk=0,Vector2 Tilt=default)
{
    // Only boulders and slabs stop anyone. Smaller rocks are below the knee.
    public bool Solid=>Kind>=RockKind.Boulder;
    public Basis Basis
    {
        get
        {
            var (s,c)=Steady.SinCos(Yaw);
            var turn=new Basis(new Vector3(c,0,-s),Vector3.Up,new Vector3(s,0,c));
            if(Tilt!=default)
            {
                (s,c)=Steady.SinCos(Tilt.X);
                turn*=new Basis(Vector3.Right,new Vector3(0,c,s),new Vector3(0,-s,c));
                (s,c)=Steady.SinCos(Tilt.Y);
                turn*=new Basis(new Vector3(c,s,0),new Vector3(-s,c,0),Vector3.Back);
            }
            return turn.ScaledLocal(Proportions*Size);
        }
    }
    // How far it can reach from its position in any direction.
    public float Reach=>Size*.5f*Max(Proportions.X,Proportions.Z)*1.1f;

    // Built into a face. Sunk is how far its base lies below the untouched
    // ground at its position. Only these rocks use it, or lean at all.
    public bool InFace=>Flora.InFaceSlots(Slot);
    public int Slot=>(int)Id&((1<<SlotBits)-1);

    internal const int SlotBits=10;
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
        /// reserved ground here or to Clear. A solid rock needs its whole footprint clear. A
        /// knee-high one keeps its middle off cleared ground and off the ways up. Small stones are walked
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
            if(kind==RockKind.Cobble && NearPath(x,z,.2f))return false;
            float low=h,high=h;
            int sides=solid?8:4;
            reach=Max(reach,.4f);
            for(int i=0;i<sides;i++)
            {
                var (sin,cos)=Steady.SinCos(i*Tau/sides);
                float px=x+reach*cos,pz=z+reach*sin;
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
            (timber?SolidGround(x,z,.5f) && !OnGreen(x,z):!NearFace(x,z,1) && !NearPath(x,z,.5f));

        /// <summary>
        /// Whether a rock in a face may reach this far. Its open side needs a strip
        /// as wide as a pack animal, without a second face or a way up in it, so
        /// that the ground around it stays in one piece.
        /// </summary>
        public bool FaceGround(float x,float z,float reach,Vector2 open)
        {
            if(Height(x,z)<1.5f || Clear(x,z) || NearPath(x,z,reach+.4f))return false;
            // The outer cells of a face reach up to a metre past its foot.
            const float body=Expedition.DinoRadius+.07f;
            for(int i=-1;i<=1;i++)
            {
                var p=new Vector2(x,z)+open.Rotated(Steady.SinCos(i*.45f))*(reach+body+1.1f);
                if(NearFace(p.X,p.Y,body) || NearPath(p.X,p.Y,.5f))return false;
            }
            return true;
        }

        // Whether the ground right here is part of a face.
        public bool OnFace(float x,float z)=>IsFace(Mathf.FloorToInt(x),Mathf.FloorToInt(z));
        // The middles of the face cells in this tile.
        public List<Vector2> FaceCells()
        {
            var cells=new List<Vector2>();
            for(int z=_top+Margin;z<_top+Margin+Tile;z++)
            for(int x=_left+Margin;x<_left+Margin+Tile;x++)
                if(IsFace(x,z))cells.Add(new(x+.5f,z+.5f));
            return cells;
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
