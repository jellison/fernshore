using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using static System.MathF;

// A body can be squeezed into a crack narrower than itself, between a boulder
// and a slope. The physics then stops every move, because each one starts inside
// something, and not even a jump gets it out. Whoever steers it is eased free.
// Only the authority moves bodies, so guests see it like any other step.
//
// This must never become a way up or through anything. It acts only on a body
// that is inside the land or a rock or held by them from all sides, after a while
// without progress. It goes no farther than it has to and never ends higher than
// a jump from where the body last stood would have taken it.
public partial class Expedition {
    sealed class Pinch {
        public Vector3 Anchor;
        public Vector3 Wish;
        public int Held,Asked,Hung;
        // Where the body is being moved to, one short step per tick.
        public Vector3? Goal;
        // Where the body last stood on anything, the lowest place it was held at
        // since open ground, and how far the last attempts went. The next one has
        // to go farther.
        public float Stood=float.PositiveInfinity,Floor=float.PositiveInfinity,Tried;
        public CharacterBody3D Body;
    }
    // Ticks without progress before anything happens, and how long a tap counts.
    const int PinchWait=24,PinchAsk=30;
    const float PinchProgress=.12f,PinchRise=.3f,PinchLeap=.9f,PinchSpeed=2.4f,PinchDepth=.05f;
    // The land and what grows or lies on it, then buildings and living bodies.
    const uint Ground=3,Barriers=4|8|16;
    static readonly float[] PinchSteps={.06f,.12f,.2f,.3f,.45f,.6f,.8f,1,1.25f,1.5f,1.8f};
    static readonly float[] PinchTilts={-.6f,-.25f,0,.3f,.7f,1.2f};
    static float PinchScale(float radius)=>radius>PlayerRadius?1.6f:1;
    internal int PinchesEased {get;private set;}

    // The body's own capsule, a little smaller or larger all round.
    static CapsuleShape3D Capsule(CharacterBody3D body,float grow){
        var own=(CapsuleShape3D)body.GetChild<CollisionShape3D>(0).Shape;
        return new(){Radius=own.Radius+grow,Height=own.Height+2*grow};
    }
    PhysicsShapeQueryParameters3D Around(CharacterBody3D body,Shape3D shape,Vector3 at,uint mask)=>new(){
        Shape=shape,CollisionMask=mask,Exclude=new(){body.GetRid()},Margin=0,
        Transform=new(Basis.Identity,at+Vector3.Up*body.GetChild<CollisionShape3D>(0).Position.Y)};
    bool Touches(CharacterBody3D body,Shape3D shape,Vector3 at,uint mask){
        using var q=Around(body,shape,at,mask);
        return GetWorld3D().DirectSpaceState.IntersectShape(q,1).Count>0;
    }

    // Moves the body on while it is being eased. Nothing else may move it then.
    bool Easing(Member u,CharacterBody3D body,float dt){
        var p=u.Pinch;
        if(p.Body!=body){u.Pinch=new(){Body=body,Anchor=body.Position};return false;}
        if(p.Goal is not {} goal)return false;
        // Somebody moved it away for another reason, such as a rescue.
        if(body.Position.DistanceTo(goal)>PinchSteps[^1]*2.1f){p.Goal=null;return false;}
        var next=body.Position.MoveToward(goal,PinchSpeed*dt);
        using var shape=Capsule(body,-PinchDepth);
        if(!Unbarred(body,shape,body.Position,next)){p.Goal=null;return false;}
        body.Position=next;body.Velocity=Vector3.Zero;
        if(next==goal){p.Goal=null;p.Anchor=goal;p.Held=0;}
        return true;
    }
    // No building and nobody alive on the way. A body deeper inside one than a
    // squeeze explains stays put, because either side of a gate could be wrong.
    bool Unbarred(CharacterBody3D body,Shape3D shape,Vector3 from,Vector3 to){
        if(Touches(body,shape,from,Barriers))return false;
        using var q=Around(body,shape,from,Barriers);
        q.Motion=to-from;
        return GetWorld3D().DirectSpaceState.CastMotion(q)[0]>=1;
    }

    // Inside something with few ways left, or held so tightly from all sides that
    // the margin the physics keeps around the body is gone and there is no way at
    // all. Leaning on a wall, a trunk or a rock is neither.
    bool Squeezed(CharacterBody3D body,bool hangs){
        bool Shut(Vector3 way)=>body.TestMove(body.GlobalTransform,way*.05f,null,body.SafeMargin);
        Vector3 Way(int i,float up)=>new(Cos(i*Tau/16),up,Sin(i*Tau/16));
        using var skin=Capsule(body,-.002f);
        if(Touches(body,skin,body.Position,Ground))return Enumerable.Range(0,16).Count(i=>!Shut(Way(i,0)))<6;
        using var margin=Capsule(body,body.SafeMargin);
        if(!Touches(body,margin,body.Position,Ground))return false;
        // At rest with nothing to stand on. It hangs in a crack and cannot jump.
        if(hangs)return true;
        return Shut(Vector3.Up) && Enumerable.Range(0,16).All(i=>Shut(Way(i,0)) && Shut(Way(i,1.2f)));
    }

    // Called after the body has been driven with this wish.
    void WatchPinch(Member u,CharacterBody3D body,Vector3 wish,bool leap=false){
        var p=u.Pinch;
        bool wants=leap || wish.LengthSquared()>.0025f;
        if(wants)p.Wish=wish.LimitLength(1);
        var at=body.Position;
        if(body.IsOnFloor() || at.DistanceTo(p.Anchor)>3)p.Stood=at.Y;
        // The top of a jump is over in a few ticks.
        p.Hung=!body.IsOnFloor() && Abs(body.GetRealVelocity().Y)<.2f?p.Hung+1:0;
        p.Asked=wants?PinchAsk:Math.Max(0,p.Asked-1);
        // A jump on the spot is no progress.
        if(Flat(at).DistanceTo(Flat(p.Anchor))>PinchProgress || at.Y<p.Anchor.Y-.5f){
            p.Anchor=at;p.Held=0;
            // Only real ground with room around it ends the episode.
            if(p.Floor<float.PositiveInfinity && body.IsOnFloor() && at.Y-Land.Height(at.X,at.Z)<.2f && !Land.Steep(Flat(at),.5f)){
                using var wide=Capsule(body,.15f);
                if(!Touches(body,wide,at+Vector3.Up*.15f,2)){p.Tried=0;p.Floor=float.PositiveInfinity;}
            }
            return;
        }
        if(p.Asked==0){p.Held=0;return;}
        if(++p.Held<PinchWait || p.Held%6!=0)return;
        if(!Squeezed(body,p.Hung>=8))return;
        p.Floor=Min(p.Floor,at.Y);
        if(FindRoom(body,p) is not {} room){
            // Try again in a second, from the shortest step on. Somebody may have been
            // in the way. Looking everywhere in vain is too slow to do more often.
            p.Tried=0;p.Held=PinchWait-60;return;
        }
        p.Goal=room;p.Tried=at.DistanceTo(room);
        PinchesEased++;
    }

    // The nearest place that holds the body, preferring down and outward.
    Vector3? FindRoom(CharacterBody3D body,Pinch p){
        var from=body.Position;
        var own=(CapsuleShape3D)body.GetChild<CollisionShape3D>(0).Shape;
        using var core=Capsule(body,-PinchDepth);
        using var fit=Capsule(body,.004f);
        using var room=Around(body,fit,from,Ground|Barriers);
        var middle=room.Transform.Origin-from;
        var space=GetWorld3D().DirectSpaceState;
        // Nearest first. Farther rings are only looked at when no closer place is
        // cheaper than anything they could hold.
        var spots=new List<(Vector3 At,float Cost)>();
        float scale=PinchScale(own.Radius);
        for(int k=0;k<PinchSteps.Length;k++){
            // A mount is wider than its rider and has farther to go.
            float step=PinchSteps[k]*scale;
            if(step<=p.Tried+.01f)continue;
            int ways=PinchSteps[k]<1?16:32;
            for(int i=0;i<ways;i++){
                var way=new Vector3(Cos(i*Tau/ways),0,Sin(i*Tau/ways));
                foreach(float tilt in PinchTilts)Add(from+(way*Cos(tilt)+Vector3.Up*Sin(tilt))*step,step);
                // And standing on the ground there, whatever its slope.
                var on=Flat(from+way*step);
                foreach(float lift in new[]{.02f,.08f})Add(Surface(on,lift),step);
            }
            Add(from+Vector3.Up*step,step);
            float next=k+1<PinchSteps.Length?PinchSteps[k+1]*scale*.87f:float.PositiveInfinity;
            spots.Sort((a,b)=>a.Cost.CompareTo(b.Cost));
            int seen=0;
            for(;seen<spots.Count && spots[seen].Cost<=next;seen++)if(Fits(spots[seen].At))return spots[seen].At;
            spots.RemoveRange(0,seen);
        }
        return null;

        void Add(Vector3 at,float step){
            float ground=Land.Height(at.X,at.Z),up=at.Y-from.Y;
            if(at.Y<ground || at.Y>Min(p.Floor+PinchRise,p.Stood+PinchLeap) || at.DistanceTo(from)>1.3f*step || !Dry(Flat(at)))return;
            // Ground that slides the body back into the crack is worth less, and
            // of two ways out the one somebody is heading for is better.
            spots.Add((at,step+Max(0,up)*1.5f+(Land.Steep(Flat(at),.34f,1)?.25f:0)
                -.1f*p.Wish.Dot(at-from)));
        }
        bool Fits(Vector3 at){
            room.Transform=new(Basis.Identity,at+middle);
            if(space.IntersectShape(room,1).Count>0 || !Unbarred(body,core,from,at))return false;
            // The middle of the body may not pass through rock either.
            foreach(float h in new[]{own.Radius,own.Height*.5f,own.Height-own.Radius}){
                using var ray=PhysicsRayQueryParameters3D.Create(from+Vector3.Up*h,at+Vector3.Up*h,Ground|Barriers);
                ray.Exclude=new(){body.GetRid()};
                if(space.IntersectRay(ray).Count>0)return false;
            }
            return true;
        }
    }
}
