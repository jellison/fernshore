using Godot;
using System;
using System.Collections.Generic;
using static System.MathF;

// A face on its own is one plain wall. Slabs built into it at three heights
// break its outline, and blocks that fell from it lie along the foot.
public partial class Flora
{
    const int FaceSolids=132,Scree=96;
    // What Passage leaves over once a loaded animal has its 2.01 m.
    const float Spill=.28f;
    internal static bool InFaceSlots(int slot)=>slot>=FirstFace;
    enum Course { Foot, Middle, Rim }

    // Rocks in one face may touch. There is nothing behind them to reach, and
    // the strip in front of each is checked by FaceGround.
    void FaceRocks(Vector2I key,int seed,Coast.Survey land,List<Vector2> face)
    {
        var corner=(Vector2)key*Coast.Tile;
        var built=new List<(Rock Rock,Vector3[] Circles)>();
        for(int slot=FirstFace;slot<FirstFace+Math.Min(FaceSolids,face.Count);slot++)
        {
            var roll=new Roll(seed,key,slot);
            var course=(Course)((slot-FirstFace)%3);
            var on=face[roll.Below(face.Count)];
            var up=land.Rise(on);
            if(up.Length()<Coast.Climbable)continue;
            up=up.Normalized();
            var (foot,rim)=(Follow(land,on,-up),Follow(land,on,up));
            float low=land.Height(foot.X,foot.Y),rise=land.Height(rim.X,rim.Y)-low;
            // Near a way up the face runs out into a bank. Leave it bare.
            if(rise<2.4f)continue;

            bool slab=roll.Unit()<course switch{Course.Foot=>.5f,Course.Middle=>.7f,_=>1};
            float size=slab?roll.In(2.6f,4.4f):1.2f+1.7f*Steady.Pow(roll.Unit(),1.4f);
            var rock=Cut(ref roll,key,slot,slab?RockKind.Slab:RockKind.Boulder,on,size,
                slab?(int)course*4:0); // A different slab at each height.
            var shape=ShapeOf(rock);
            float deep=shape.Width*rock.Size*rock.Proportions.Z,tall=shape.Height*rock.Size*rock.Proportions.Y;
            // Where the lower outside edge meets the face, and how far it stands out.
            float level=course switch{
                Course.Foot=>-.12f, Course.Middle=>rise*roll.In(.34f,.62f), _=>rise-tall*roll.In(.42f,.72f)};
            // Too high to jump onto, even from a rock at the foot.
            if(course==Course.Middle && level+tall<2.7f)continue;
            float proud=course==Course.Foot?roll.In(.25f,.8f):roll.In(.35f,.95f);
            var edge=foot.Lerp(rim,course==Course.Foot?0:Along(land,foot,rim,low+level));
            var center=edge+up*(.5f*deep-proud);
            // The long side follows the face.
            float yaw=Steady.Atan2(-up.X,-up.Y)+roll.In(-.16f,.16f);
            // Broken beds sag and lean. Those on level ground stay upright.
            var tilt=course==Course.Foot?default:new Vector2(roll.In(-.10f,.22f),roll.In(-.17f,.17f));
            rock=rock with {Position=center,Yaw=yaw,Tilt=tilt,Sunk=land.Height(center.X,center.Y)-(low+level)};

            // A flat underside in view looks stuck onto the wall. Set the rock back
            // into the slope until it is covered, and sink it if that isn't enough.
            // Leave out what would then hardly show.
            var basis=rock.Basis;
            float hidden=(course==Course.Middle?.28f:.12f)*shape.Height,open=0,shown=0;
            for(int step=0;step<9;step++)
            {
                open=0;shown=0;
                foreach(var point in shape.Hull)
                {
                    var p=basis*point;
                    float over=low+level+p.Y-land.Height(center.X+p.X,center.Y+p.Z);
                    if(point.Y<hidden)open=Max(open,over);
                    shown=Max(shown,over);
                }
                if(open<.05f || step==8)break;
                center+=up*.15f;
            }
            if(shown-open<.4f || course==Course.Middle && level+tall-open<2.7f)continue;
            rock=rock with {Position=center,Sunk=land.Height(center.X,center.Y)-(low+level)+open};

            // A ledge half way up blocks nobody unless it reaches past the face.
            bool Room(Vector2 p,float r)=>course switch{
                Course.Foot=>land.FaceGround(p.X,p.Y,r,-up), Course.Rim=>land.FaceGround(p.X,p.Y,r,up),
                _=>(land.OnFace(p.X-up.X*r,p.Y-up.Y*r) || land.FaceGround(p.X,p.Y,r,-up)) &&
                   (land.OnFace(p.X+up.X*r,p.Y+up.Y*r) || land.FaceGround(p.X,p.Y,r,up))};
            var circles=Footprint(rock);
            bool fits=true;
            foreach(var c in circles)
            {
                var p=new Vector2(c.X,c.Y);
                // Free rocks keep farther from the border, and Passage from every
                // face. A ledge that barely reaches past its face may therefore
                // cross into the next tile and still leave room to walk by.
                bool within=course==Course.Middle;
                float held=Max(0,c.Z-Spill);
                for(int i=0;i<8 && within;i++)within=land.OnFace(p.X+held*Steady.Cos(i*Tau/8),p.Y+held*Steady.Sin(i*Tau/8));
                float inset=within?0:c.Z+.9f;
                fits&=p.X-corner.X>=inset && p.Y-corner.Y>=inset && p.X-corner.X<=Coast.Tile-inset && p.Y-corner.Y<=Coast.Tile-inset
                    && !Blocked(p.X,p.Y,c.Z+Passage)
                    // The bank beside a way can be steep enough to count as face.
                    && !land.NearPath(p.X,p.Y,c.Z+.4f) && Room(p,c.Z);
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
