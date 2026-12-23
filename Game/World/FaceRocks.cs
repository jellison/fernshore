using Godot;
using System;
using System.Collections.Generic;
using static System.MathF;

// The face itself is split stone. See FaceBeds.cs. Blocks that fell from it lie
// along its foot, and a few slabs sit in its rim. Nothing is set into the wall
// between them, where a loose block would seem to hover.
public partial class Flora
{
    const int FaceSolids=88,Scree=96;
    internal static bool InFaceSlots(int slot)=>slot>=FirstFace;
    enum Course { Foot, Rim }

    // Rocks in one face may touch. There is nothing behind them to reach, and
    // the strip in front of each is checked by FaceGround.
    void FaceRocks(Vector2I key,int seed,Coast.Survey land,List<Vector2> face)
    {
        var corner=(Vector2)key*Coast.Tile;
        var built=new List<(Rock Rock,Vector3[] Circles)>();
        for(int slot=FirstFace;slot<FirstFace+Math.Min(FaceSolids,face.Count);slot++)
        {
            var roll=new Roll(seed,key,slot);
            var course=(Course)((slot-FirstFace)%2);
            var on=face[roll.Below(face.Count)];
            var up=land.Rise(on);
            if(up.Length()<Coast.Climbable)continue;
            up=up.Normalized();
            var (foot,rim)=(Follow(land,on,-up),Follow(land,on,up));
            float low=land.Height(foot.X,foot.Y),rise=land.Height(rim.X,rim.Y)-low;
            // Near a way up the face runs out into a bank. Leave it bare.
            if(rise<2.4f)continue;

            bool slab=course==Course.Rim || roll.Unit()<.4f;
            float size=slab?roll.In(2.6f,4.4f):1.2f+1.7f*Steady.Pow(roll.Unit(),1.4f);
            var rock=Cut(ref roll,key,slot,slab?RockKind.Slab:RockKind.Boulder,on,size,
                slab?(int)course*4:0); // A different slab at each height.
            var shape=ShapeOf(rock);
            float deep=shape.Width*rock.Size*rock.Proportions.Z,tall=shape.Height*rock.Size*rock.Proportions.Y;
            // Where the lower outside edge meets the face, and how far it stands out.
            float level=course==Course.Foot?-.12f:rise-tall*roll.In(.35f,.6f);
            // A cap rests on the rim. Any farther out and its flat underside would show.
            float proud=course==Course.Foot?roll.In(.25f,.8f):roll.In(-.45f,-.05f);
            var edge=foot.Lerp(rim,course==Course.Foot?0:Along(land,foot,rim,low+level));
            var center=edge+up*(.5f*deep-proud);
            // The long side follows the face.
            float yaw=Steady.Atan2(-up.X,-up.Y)+roll.In(-.16f,.16f);
            // Broken beds sag and lean. Those on level ground stay upright.
            var tilt=course==Course.Foot?default:new Vector2(roll.In(-.10f,.22f),roll.In(-.17f,.17f));
            rock=rock with {Position=center,Yaw=yaw,Tilt=tilt,Sunk=land.Height(center.X,center.Y)-(low+level)};
            // Sink it until the ground covers every lower corner. Leave out what
            // would hardly show above the rim after that.
            float open=0;
            var basis=rock.Basis;
            foreach(var point in shape.Hull)
            {
                if(point.Y>.12f*shape.Height)continue;
                var p=basis*point;
                open=Max(open,low+level+p.Y-land.Height(center.X+p.X,center.Y+p.Z));
            }
            if(course==Course.Rim && level+tall-open<rise+.25f)continue;
            rock=rock with {Sunk=rock.Sunk+open};

            var circles=Footprint(rock);
            bool fits=true;
            foreach(var c in circles)
            {
                var p=new Vector2(c.X,c.Y);
                float inset=c.Z+.9f;
                fits&=p.X-corner.X>=inset && p.Y-corner.Y>=inset && p.X-corner.X<=Coast.Tile-inset && p.Y-corner.Y<=Coast.Tile-inset
                    && !Blocked(p.X,p.Y,c.Z+Passage) &&
                    land.FaceGround(p.X,p.Y,c.Z,course==Course.Foot?-up:up);
                if(!fits)break;
            }
            foreach(var (other,_) in built)
                if(fits && (Course)((other.Slot-FirstFace)%2)==course &&
                    other.Position.DistanceTo(center)<.40f*(other.Size+rock.Size))fits=false;
            if(fits)built.Add((rock,circles));
        }
        foreach(var (rock,circles) in built)Raise(rock,circles);
    }

    // Walk straight up or down to where the ground turns gentle.
    static Vector2 Follow(Coast.Survey land,Vector2 p,Vector2 way)
    {
        float h=land.Height(p.X,p.Y);
        for(int i=0;i<24;i++)
        {
            var next=p+way*.25f;
            float y=land.Height(next.X,next.Y);
            if(Abs(y-h)<.25f*Coast.Climbable)break;
            p=next;h=y;
        }
        return p;
    }
    static float Along(Coast.Survey land,Vector2 foot,Vector2 rim,float height)
    {
        float low=0,high=1;
        for(int i=0;i<7;i++)
        {
            float middle=(low+high)*.5f;
            var p=foot.Lerp(rim,middle);
            if(land.Height(p.X,p.Y)<height)low=middle;else high=middle;
        }
        return low;
    }

    // Grass, ferns and flowers in the soil on the ledges. They share the
    // batches of the tile's other plants.
    void LedgePlants(int seed,Vector2I key,IReadOnlyList<Coast.Perch> perches)
    {
        var middle=((Vector2)key+Vector2.One*.5f)*Coast.Tile;
        for(int i=0;i<perches.Count;i++)
        {
            var roll=new Roll(seed,key,6144+i);
            var (at,chance)=perches[i];
            if(at.Y<1.5f || roll.Unit()>.9f*chance)continue;
            float kind=roll.Unit();
            var form=kind<.36f?Form.Fern:kind<.72f?Form.Grass:kind<.94f?Form.Straw:Form.Daisy;
            BatchAt(form,middle.X,middle.Y).Items.Add(new(new(Basis.Identity.Rotated(Up,roll.In(0,Tau)).Scaled(Vector3.One*roll.In(.55f,1.15f)),at-Up*.03f),null));
        }
    }

    delegate void Dropped(ref Roll roll,int slot,RockKind kind,Vector2 at,float size);
    void Scatter(Vector2I key,int seed,Coast.Survey land,List<Vector2> face,Dropped drop)
    {
        int first=FirstFace+FaceSolids;
        for(int slot=first;slot<first+Math.Min(Scree,face.Count);slot++)
        {
            var roll=new Roll(seed,key,slot);
            var on=face[roll.Below(face.Count)];
            var down=-land.Rise(on);
            if(down.Length()<Coast.Climbable)continue;
            var at=Follow(land,on,down.Normalized())+down.Normalized()*roll.In(.1f,2.4f);
            bool cobble=roll.Unit()<.42f;
            drop(ref roll,slot,cobble?RockKind.Cobble:RockKind.Stone,at,cobble?roll.In(.36f,.95f):roll.In(.14f,.38f));
        }
    }
}
