using Godot;
using System;
using System.Collections.Generic;
using static System.MathF;

// A face on its own is one plain wall. Rocks built into it at three heights
// break its outline, and blocks that fell from it lie along the foot.
public partial class Flora
{
    const int FaceSolids=132,Scree=96;
    // What Passage leaves over once a loaded animal has its 2.01 m.
    const float Spill=.28f;
    internal static bool InFaceSlots(int slot)=>slot>=FirstFace;
    enum Course { Foot, Middle, Rim }

    // Two rocks in one face either join or leave a person room to walk between
    // them. Anything between would be a crack to fall into and never leave.
    const float Gap=.95f,Join=.05f;
    // Rocks at the foot stand closer together than an animal is wide, or leave it a
    // run along the face. A hunter would corner it in a bay in between.
    const float Shut=1.7f,Run=5.5f;
    const int FaceTries=18;

    void FaceRocks(Vector2I key,int seed,Coast.Survey land,List<Vector2> face)
    {
        var corner=(Vector2)key*Coast.Tile;
        var pits=new FacePits(land,corner);
        var built=new List<(Rock Rock,Vector3[] Circles,Vector3[] Body,Vector2[] Outline)>();
        for(int slot=FirstFace;slot<FirstFace+Math.Min(FaceSolids,face.Count);slot++)
        {
            var roll=new Roll(seed,key,slot);
            var course=(Course)((slot-FirstFace)%3);
            for(int attempt=0;attempt<FaceTries;attempt++)
                if(BuildIn(ref roll,slot,course,out var made)){built.Add(made);break;}
        }
        foreach(var (rock,circles,body,outline) in built)
        {
            var item=Raise(rock,circles);
            if(_plan)continue;
            (item.Shell,item.Heart,item.Outline)=(Hull.Triangles(body,.025f),Heart(body),outline);
        }

        // Far enough from the border for a rock of the next tile to leave a gap.
        bool Inland(float x,float z)=>x-corner.X>Gap*.5f && z-corner.Y>Gap*.5f &&
            x-corner.X<Coast.Tile-Gap*.5f && z-corner.Y<Coast.Tile-Gap*.5f;

        bool BuildIn(ref Roll roll,int slot,Course course,out (Rock,Vector3[],Vector3[],Vector2[]) made)
        {
            made=default;
            var on=face[roll.Below(face.Count)]+new Vector2(roll.In(-.5f,.5f),roll.In(-.5f,.5f));
            // Crowded in some places and bare in others, like the loose outcrops.
            if(roll.Unit()>.95f+.75f*_outcrop.Density(on.X*1.9f+40,on.Y*1.9f-70))return false;
            if(Coast.Crags && land.Height(on.X,on.Y)>315)return false; // Bare crag.
            var up=land.Rise(on);
            if(up.Length()<Coast.Climbable || land.NearPath(on.X,on.Y,.9f))return false;
            up=up.Normalized();
            var (foot,rim)=(Follow(land,on,-up),Follow(land,on,up));
            float low=land.Height(foot.X,foot.Y),rise=land.Height(rim.X,rim.Y)-low;
            // Near a way up the face runs out into a bank. Leave it bare.
            if(rise<2.4f)return false;
            // On a long mountain slope they would hang like loose slabs.
            // Blocks half way up a tall cliff look stuck on. Leave them at its foot.
            if(Coast.Mountainous && low>22 && (rise>8.5f && course!=Course.Foot || rise<1.25f*foot.DistanceTo(rim)))return false;

            bool slab=roll.Unit()<course switch{Course.Foot=>.45f,Course.Middle=>.6f,_=>.4f};
            float size=slab?roll.In(2.4f,4.4f):(course==Course.Foot?1.2f:1.6f)+1.9f*Steady.Pow(roll.Unit(),1.4f);
            var rock=Cut(ref roll,key,slot,slab?RockKind.Slab:RockKind.Boulder,on,size,
                slab?(int)course*4:0); // A different slab at each height.
            var shape=ShapeOf(rock);
            float deep=shape.Width*rock.Size*rock.Proportions.Z,tall=shape.Height*rock.Size*rock.Proportions.Y;
            // Where the lower outside edge meets the face, and how far it stands out.
            float level=course switch{
                Course.Foot=>-.12f, Course.Middle=>rise*roll.In(.24f,.70f), _=>rise-tall*roll.In(.45f,.85f)};
            float proud=course==Course.Foot?roll.In(.25f,.8f):roll.In(.3f,.95f);
            var edge=foot.Lerp(rim,course==Course.Foot?0:Along(land,foot,rim,low+level));
            var center=edge+up*(.5f*deep-proud);
            // The long side follows the face.
            float yaw=Steady.Atan2(-up.X,-up.Y)+(slab?roll.In(-.28f,.28f):roll.In(-.9f,.9f));
            // Broken beds sag and lean. Those on level ground stay upright.
            var tilt=course==Course.Foot?default:new Vector2(roll.In(-.12f,.26f),roll.In(-.26f,.26f));
            rock=rock with {Yaw=yaw,Tilt=tilt};

            // A flat underside in view looks stuck onto the wall. Set the rock back
            // into the slope until it is covered, and sink it if that isn't enough.
            // Leave out what would then hardly show, or hang there by its tip.
            var basis=rock.Basis;
            var hull=Array.ConvertAll(shape.Hull,p=>basis*p);
            float hidden=(course==Course.Foot?.12f:.2f)*shape.Height,open=0;
            float Bared(int i)=>low+level+hull[i].Y-land.Height(center.X+hull[i].X,center.Y+hull[i].Z);
            for(int step=0,last=-1;step<9;step++)
            {
                // One bare corner is enough to move on, and it is often the same one.
                open=0;
                if(step<8 && last>=0 && Bared(last)>=.05f){center+=up*.15f;continue;}
                for(int i=0;i<hull.Length;i++)
                {
                    if(shape.Hull[i].Y>=hidden)continue;
                    open=Max(open,Bared(i));
                    if(step<8 && open>=.05f){last=i;break;}
                }
                if(step==8 || open<.05f)break;
                center+=up*.15f;
            }
            float floor=low+level-open,shown=0,left=0,right=0;
            var side=up.Orthogonal();
            foreach(var p in hull)
            {
                float over=floor+p.Y-land.Height(center.X+p.X,center.Y+p.Z);
                shown=Max(shown,over);
                if(over<.1f)continue;
                float along=side.X*p.X+side.Y*p.Z;
                left=Min(left,along);right=Max(right,along);
            }
            if(shown<.45f || right-left<(course==Course.Foot?.7f:1)*shown)return false;
            // Too high to jump onto, even from a rock at the foot.
            if(course==Course.Middle && level+tall-open<2.7f)return false;
            rock=rock with {Position=center,Sunk=land.Height(center.X,center.Y)-floor};

            // The cheap tests come first. All rolls are done, so their order is free.
            foreach(var other in built)
                if((Course)((other.Rock.Slot-FirstFace)%3)==course &&
                    other.Rock.Position.DistanceTo(center)<.36f*(other.Rock.Size+rock.Size))return false;
            foreach(var p in hull)
                if(!Inland(center.X+p.X,center.Y+p.Z))return false;

            // A rock half way up blocks nobody unless it reaches past the face.
            bool Room(Vector2 p,float r)=>course switch{
                Course.Foot=>land.FaceGround(p.X,p.Y,r,-up), Course.Rim=>land.FaceGround(p.X,p.Y,r,up),
                _=>(land.OnFace(p.X-up.X*r,p.Y-up.Y*r) || land.FaceGround(p.X,p.Y,r,-up)) &&
                   (land.OnFace(p.X+up.X*r,p.Y+up.Y*r) || land.FaceGround(p.X,p.Y,r,up))};
            var circles=Footprint(rock);
            foreach(var c in circles)
            {
                var p=new Vector2(c.X,c.Y);
                // Free rocks keep farther from the border, and Passage from every
                // face. A rock that barely reaches past its face may therefore
                // come close to the next tile and still leave room to walk by.
                bool within=course==Course.Middle;
                float held=Max(0,c.Z-Spill);
                for(int i=0;i<8 && within;i++)within=land.OnFace(p.X+held*Steady.Cos(i*Tau/8),p.Y+held*Steady.Sin(i*Tau/8));
                float inset=within?0:c.Z+.9f;
                if(p.X-corner.X<inset || p.Y-corner.Y<inset || p.X-corner.X>Coast.Tile-inset || p.Y-corner.Y>Coast.Tile-inset
                    || Blocked(p.X,p.Y,c.Z+Passage)
                    // The bank beside a way can be steep enough to count as face.
                    || land.NearPath(p.X,p.Y,c.Z+.4f) || !Room(p,c.Z))return false;
            }
            var body=Backed(land,hull,new(center.X,floor,center.Y),up);
            var outline=Around(body,center);
            foreach(var p in outline)
                if(!Inland(p.X,p.Y))return false;
            bool joined=false;
            foreach(var other in built)
            {
                float gap=Apart(outline,other.Outline);
                if(gap>-Join && gap<Gap)return false;
                if(course==Course.Foot && gap>Shut && gap<Run && (other.Rock.Slot-FirstFace)%3==(int)Course.Foot)return false;
                joined|=gap<Gap;
            }
            var solid=new FacePits.Solid(body,new(center.X,floor,center.Y));
            if(joined && pits.Holds(solid))return false;
            pits.Add(solid);
            made=(rock,circles,body,outline);
            return true;
        }
    }

    /// <summary>
    /// What stops a player at a rock in a face: the rock, everything under it and
    /// everything between it and the slope behind. Without that a body slides into
    /// the wedge at its back and stays there. Corners are measured from the base.
    /// </summary>
    static Vector3[] Backed(Coast.Survey land,Vector3[] hull,Vector3 at,Vector2 up)
    {
        var body=new List<Vector3>(hull);
        foreach(var p in hull)
        {
            float x=at.X+p.X,z=at.Z+p.Z,y=at.Y+p.Y,over=y-land.Height(x,z);
            if(over<=0)continue;
            body.Add(p with {Y=p.Y-over-.3f});
            // Straight back to the slope, or down to the rim where it ends first.
            // Nothing solid may reach out over the level ground beyond that.
            float back=0,ground=land.Height(x,z);
            for(float s=.25f;s<3.2f && ground<y;s+=.25f)
            {
                float h=land.Height(x+up.X*s,z+up.Y*s);
                if(h-ground<.25f*Coast.Climbable)break;
                back=s;ground=h;
            }
            if(back>0)body.Add(new(p.X+up.X*back,Min(p.Y,ground-at.Y),p.Z+up.Y*back));
        }
        return body.ToArray();
    }

    // Few corners, all well inside the body.
    static Vector3[] Heart(Vector3[] body)
    {
        var corners=new List<Vector3>();
        foreach(var p in Hull.Triangles(body,.15f))if(!corners.Contains(p))corners.Add(p);
        var middle=Vector3.Zero;
        foreach(var p in corners)middle+=p/corners.Count;
        return corners.ConvertAll(p=>middle.Lerp(p,.8f)).ToArray();
    }

    // The convex outline of a body seen from above, in order.
    static Vector2[] Around(Vector3[] body,Vector2 at)
    {
        var points=Array.ConvertAll(body,p=>new Vector2(at.X+p.X,at.Y+p.Z));
        Array.Sort(points,(p,q)=>p.X!=q.X?p.X.CompareTo(q.X):p.Y.CompareTo(q.Y));
        var edge=new Vector2[2*points.Length];
        int n=0;
        for(int pass=0,start=0;pass<2;pass++)
        {
            foreach(var p in points)
            {
                while(n>=start+2 && (edge[n-1]-edge[n-2]).Cross(p-edge[n-2])<=0)n--;
                edge[n++]=p;
            }
            start=--n;
            Array.Reverse(points);
        }
        return edge[..n];
    }
    static bool Within(Vector2[] outline,Vector2 p)
    {
        for(int i=0;i<outline.Length;i++)
            if((outline[(i+1)%outline.Length]-outline[i]).Cross(p-outline[i])<0)return false;
        return true;
    }
    // The widest straight lane between two outlines. Negative where they overlap.
    static float Apart(Vector2[] a,Vector2[] b)
    {
        float widest=float.NegativeInfinity;
        for(int turn=0;turn<2;turn++,(a,b)=(b,a))
        for(int i=0;i<a.Length;i++)
        {
            var side=a[(i+1)%a.Length]-a[i];
            float length=side.Length();
            if(length<1e-4f)continue;
            var away=new Vector2(side.Y,-side.X)/length;
            float near=float.PositiveInfinity;
            foreach(var p in b)near=Min(near,away.Dot(p-a[i]));
            widest=Max(widest,near);
        }
        return widest;
    }

    // Walk straight up or down to where the ground turns gentle.
    static Vector2 Follow(Coast.Survey land,Vector2 p,Vector2 way)
    {
        float h=land.Height(p.X,p.Y);
        for(int i=0;i<(Coast.Mountainous?56:24);i++)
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

    // Grass on the banks that Survey.Turf keeps green. It grows upward more than
    // it leans out, and thins toward the stone.
    const int Bank=5120,BankTufts=7;
    void BankPlants(Vector2I key,int seed,Coast.Survey land)
    {
        var roll=new Roll(seed,key,Bank);
        foreach(var cell in land.FaceCells())
        for(int i=0;i<BankTufts;i++)
        {
            var p=cell+new Vector2(roll.In(-.5f,.5f),roll.In(-.5f,.5f));
            float chance=roll.Unit(),kind=roll.Unit(),size=roll.In(.75f,1.35f),turn=roll.In(0,Tau);
            float hold=land.TurfAt(p.X,p.Y);
            if(Coast.Mountainous && !Coast.Grassy && _height(p.X,p.Y)>Coast.SnowLine-24)continue;
            if(hold<.5f+.12f*chance || Blocked(p.X,p.Y,-.15f))continue;
            var form=kind<.70f?Form.Grass:kind<.84f?Form.Straw:kind<.95f?Form.Fern:Form.Daisy;
            var rise=land.Rise(p);
            var lean=new Vector3(-rise.X,1.6f*(1+rise.Length()),-rise.Y).Normalized();
            var pose=new Transform3D((new Basis(new Quaternion(Up,lean))*new Basis(Up,turn)).Scaled(Vector3.One*size),
                new(p.X,land.Height(p.X,p.Y)-.04f,p.Y));
            Stand(form,pose);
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
