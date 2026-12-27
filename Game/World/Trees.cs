using Godot;
using System;
using static System.MathF;

// Where trees stand. A tile has 25 spots for one, and a single rule says for each of
// them whether a tree grows there. The rule knows nothing about the other tiles, the
// rocks or what was asked before, so the tree one sees from far away is the one that
// stands there on arrival. The number of its spot is how a save remembers a tree.
public partial class Flora
{
    /// <summary>One tree as the seed planted it. Kind counts the models of TimberMesh.</summary>
    internal readonly record struct Trunk(int Slot,int Kind,float X,float Y,float Z,float Size,float Turn)
    {
        public bool Broad=>Kind>=3;
        public float Girth=>(Broad?.31f:.23f)*Size;
        public Transform3D Pose
        {
            get
            {
                var (s,c)=Steady.SinCos(Turn);
                return new(new Vector3(c*Size,0,-s*Size),Vector3.Up*Size,new Vector3(s*Size,0,c*Size),new(X,Y,Z));
            }
        }
    }
    const int TreeRows=5;
    internal const int TreeSlots=TreeRows*TreeRows;
    // The thickest trunk is .42 m from its middle to its bark.
    const float Thickest=.31f*1.35f;
    // How far a tree may stand from the middle of its spot. That is far enough to hide the
    // rows, and two neighbors could come too close, so the luckier one gets the room.
    const float Straying=2.6f,TreeGap=Passage+2*Thickest;
    // A rock keeps half a passage inside its own tile, and so does a tree.
    const float TreeInset=Passage*.5f+Thickest;
    // No spot has a better chance than this. Some always stay open for rocks.
    const float BestChance=.94f;
    // Rolls that belong to trees. See Groups in Rockery.cs.
    const int Woods=6144;

    // A spot of a tile, or of the next one if the row or column runs over the edge, in
    // metres from the corner of the tile. Low luck is good.
    static Vector2 Spot(int seed,Vector2I tile,int column,int row,out float luck,out Roll roll)
    {
        int right=column<0?-1:column<TreeRows?0:1,down=row<0?-1:row<TreeRows?0:1;
        column-=right*TreeRows;row-=down*TreeRows;
        roll=new Roll(seed,tile+new Vector2I(right,down),Woods+column*TreeRows+row);
        float Place(float unit,int n)
        {
            const float stride=Cell/TreeRows;
            float low=Max((n+.5f)*stride-Straying,TreeInset),high=Min((n+.5f)*stride+Straying,Cell-TreeInset);
            return low+(high-low)*unit;
        }
        var at=new Vector2(right*Cell+Place(roll.Unit(),column),down*Cell+Place(roll.Unit(),row));
        luck=roll.Unit();
        return at;
    }

    // How likely a tree grows on a spot of open, level ground.
    float Chance(float x,float z,float mountain)
    {
        float grove=_grove.Density(x,z),chance=.49f+.53f*grove-.05f*Max(0,-grove);
        if(mountain>0)
        {
            // Whole stretches of a ledge are woods and others open ground, with room to
            // build. Both are larger than the groves of the lowland.
            float wide=_grove.Density(x*.23f+211,z*.23f-87);
            chance=Mathf.Lerp(chance,Math.Clamp(.56f+.62f*grove+.50f*wide,.03f,BestChance),mountain);
        }
        // Make up for the spots that give way to a neighbor.
        return chance*(1+.22f*chance);
    }

    /// <summary>How thick the woods are around a place, for whoever is too far away to
    /// make out single trees.</summary>
    internal float Wooded(float x,float z,float mountain,float height,float steep)
    {
        float open=Math.Clamp((height-1.2f)/1.2f,0,1)*Math.Clamp((1-steep)/.35f,0,1);
        return open<=0?0:Math.Clamp(Chance(x,z,mountain)*open,0,1);
    }

    /// <summary>
    /// Whether a tree grows on one spot of a tile, and which. The ground is a survey of
    /// that tile, or a glance at it for whoever draws it from afar. Its land must be ready.
    /// Whether the tree has been felled since is not its business. See TreeId.
    /// </summary>
    internal bool TreeAt(Vector2I tile,int slot,Coast.Survey ground,out Trunk tree)
    {
        tree=default;
        int column=slot/TreeRows,row=slot%TreeRows;
        var at=Spot(_seed,tile,column,row,out float luck,out var roll);
        if(luck>=BestChance)return false;
        float x=tile.X*Cell+at.X,z=tile.Y*Cell+at.Y;
        float mountain=ground.Mountainous(x,z),chance=Chance(x,z,mountain);
        if(luck>=chance)return false;
        // The cheap questions come first. Most spots are settled by now.
        for(int i=-1;i<=1;i++)for(int j=-1;j<=1;j++)
            if((i!=0 || j!=0) && at.DistanceSquaredTo(Spot(_seed,tile,column+i,row+j,out float other,out _))<TreeGap*TreeGap && other<luck)return false;
        float y=ground.Height(x,z);
        if(y<1.8f || ground.Clear(x,z))return false;
        float summit=mountain>0?ground.Summit(x,z,y):0;
        if(luck>=chance*(1-.45f*summit))return false;
        // Broad crowns grow in the lowland only.
        bool broad=_grove.Density(z,-x)+roll.In(-.62f,.62f)>.30f+.035f*(y-12)+.4f*mountain;
        int kind=broad?3+roll.Below(2):roll.Below(3);
        // Wind keeps them low near the top.
        float size=roll.In(.65f,1.35f)*(1-.22f*summit);
        tree=new(slot,kind,x,y,z,size,roll.In(0,Tau));
        return ground.SolidGround(x,z,tree.Girth);
    }

    private void PlantTrees(Vector2I key,Coast.Survey ground)
    {
        trunks.AddRange(new (Batch,int)[TreeSlots]);
        for(int slot=0;slot<TreeSlots;slot++)
        {
            if(!TreeAt(key,slot,ground,out var tree))continue;
            Index(new Obstacle(tree.X,tree.Z,tree.Girth,slot));
            Stand((Form)tree.Kind,tree.Pose,tree.Girth,(tree.Broad?4.1f:6.7f)*tree.Size,slot);
        }
    }
}
