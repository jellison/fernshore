using Godot;
using System;
using System.Collections.Generic;
using static System.MathF;

// A face on its own is one smooth wall. Slabs built into it at three heights
// break its outline, and blocks that fell from it lie along the foot.
public partial class Flora
{
    const int FaceSolids=132,Scree=96;
    internal static bool InFaceSlots(int slot)=>slot>=FirstFace;
    enum Course { Foot, Middle, Rim }

    // Rocks in one face may touch. There is nothing behind them to reach, and
    // the strip in front of each is checked by FaceGround.
    void FaceRocks(Vector2I key,int seed,Coast land)
    {
        var corner=(Vector2)key*Coast.Tile;
        var built=new List<(Rock Rock,Vector3[] Circles)>();
        for(int slot=FirstFace;slot<FirstFace+FaceSolids;slot++)
        {
            var roll=new Roll(seed,key,slot);
            var course=(Course)((slot-FirstFace)%3);
            var from=corner+new Vector2(roll.In(1,Coast.Tile-1),roll.In(1,Coast.Tile-1));
            if(!land.FindFace(from,3,out var on))continue;
            var up=land.Rise(on);
            if(up.Length()<Coast.Climbable)continue;
            up=up.Normalized();
            var (foot,rim)=(Follow(land,on,-up),Follow(land,on,up));
            float low=land.WorldHeight(foot.X,foot.Y,true),rise=land.WorldHeight(rim.X,rim.Y,true)-low;
            // Near a way up the face runs out into a bank. Leave it bare.
            if(rise<2.4f)continue;

            bool slab=course!=Course.Foot || roll.Unit()<.5f;
            float size=slab?roll.In(2.5f,3.9f):1.2f+1.7f*Pow(roll.Unit(),1.4f);
            var rock=Cut(ref roll,key,slot,slab?RockKind.Slab:RockKind.Boulder,on,size,
                slab?(int)course*4:0); // A different slab at each height.
            var shape=ShapeOf(rock);
            float deep=shape.Width*rock.Size*rock.Proportions.Z,tall=shape.Height*rock.Size*rock.Proportions.Y;
            // Where the lower outside edge meets the face, and how far it stands out.
            float level=course switch{
                Course.Foot=>-.12f, Course.Middle=>rise*roll.In(.34f,.62f), _=>rise-tall*roll.In(.42f,.72f)};
            if(course==Course.Middle && level<1.35f+tall*.3f)continue;
            float proud=course==Course.Foot?roll.In(.25f,.8f):roll.In(-.05f,.25f);
            var edge=foot.Lerp(rim,course==Course.Foot?0:Along(land,foot,rim,low+level));
            var center=edge+up*(.5f*deep-proud);
            // The long side follows the face.
            float yaw=Atan2(-up.X,-up.Y)+roll.In(-.16f,.16f);
            rock=rock with {Position=center,Yaw=yaw,Sunk=land.WorldHeight(center.X,center.Y,true)-(low+level)};

            var circles=Footprint(rock);
            bool fits=true;
            foreach(var c in circles)
            {
                var p=new Vector2(c.X,c.Y);
                float inset=c.Z+Passage*.5f;
                fits&=p.X-corner.X>=inset && p.Y-corner.Y>=inset && p.X-corner.X<=Coast.Tile-inset && p.Y-corner.Y<=Coast.Tile-inset
                    && !Blocked(p.X,p.Y,c.Z+Passage) && land.FaceGround(p.X,p.Y,c.Z,course==Course.Rim?up:-up);
                if(!fits)break;
            }
            foreach(var (other,_) in built)
                if(fits && (Course)((other.Slot-FirstFace)%3)==course &&
                    other.Position.DistanceTo(center)<.40f*(other.Size+rock.Size))fits=false;
            if(fits)built.Add((rock,circles));
        }
        foreach(var (rock,circles) in built)Raise(rock,circles);
    }

    // Walk straight up or down to where the ground turns gentle.
    static Vector2 Follow(Coast land,Vector2 p,Vector2 way)
    {
        float h=land.WorldHeight(p.X,p.Y,true);
        for(int i=0;i<24;i++)
        {
            var next=p+way*.25f;
            float y=land.WorldHeight(next.X,next.Y,true);
            if(Abs(y-h)<.25f*Coast.Climbable)break;
            p=next;h=y;
        }
        return p;
    }
    static float Along(Coast land,Vector2 foot,Vector2 rim,float height)
    {
        float low=0,high=1;
        for(int i=0;i<7;i++)
        {
            float middle=(low+high)*.5f;
            var p=foot.Lerp(rim,middle);
            if(land.WorldHeight(p.X,p.Y,true)<height)low=middle;else high=middle;
        }
        return low;
    }

    delegate void Dropped(ref Roll roll,int slot,RockKind kind,Vector2 at,float size);
    void Scatter(Vector2I key,int seed,Coast land,Dropped drop)
    {
        var corner=(Vector2)key*Coast.Tile;
        for(int slot=FirstFace+FaceSolids;slot<RockSlots;slot++)
        {
            var roll=new Roll(seed,key,slot);
            var from=corner+new Vector2(roll.In(.5f,Coast.Tile-.5f),roll.In(.5f,Coast.Tile-.5f));
            if(!land.FindFace(from,3,out var on))continue;
            var down=-land.Rise(on);
            if(down.Length()<Coast.Climbable)continue;
            var at=Follow(land,on,down.Normalized())+down.Normalized()*roll.In(.1f,2.4f);
            bool cobble=roll.Unit()<.42f;
            drop(ref roll,slot,cobble?RockKind.Cobble:RockKind.Stone,at,cobble?roll.In(.36f,.95f):roll.In(.14f,.38f));
        }
    }
}
