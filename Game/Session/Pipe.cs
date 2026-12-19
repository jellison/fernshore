using Godot;
using System;
using System.Collections.Generic;
using static CoastKit;

public partial class Expedition {
    // Resolve the camera ray on the host. A client supplies input angles and
    // perspective, never a successful hit, a muzzle position or a victim.
    Beast TracePipe(Member u,Vector3 eye,Vector3 dir){
        var start=u.Body.Position+Vector3.Up*1.65f;
        float nearest=ShotMax+eye.DistanceTo(start)+2.5f;
        using var wall=PhysicsRayQueryParameters3D.Create(eye,eye+dir*nearest,7|32);
        var obstruction=GetWorld3D().DirectSpaceState.IntersectRay(wall);
        if(obstruction.Count!=0)nearest=eye.DistanceTo((Vector3)obstruction["position"]);
        Beast match=null;
        // Intersect a body, neck and head oriented along the animal's own axis.
        // The rounded walking collider alone misses the long neck and snout.
        void Animal(CharacterBody3D body,Beast beast,bool low){
            if(body.Position.DistanceSquaredTo(start)>20*20)return;
            var local=body.Basis.Transposed();
            var origin=local*(eye-body.Position);
            var forward=local*dir;
            void Test(Vector3 center,Vector3 radius){
                Vector3 o=(origin-center)/radius,d=forward/radius;
                float a=d.LengthSquared(),b=d.Dot(o),c=o.LengthSquared()-1;
                var disc=b*b-a*c;
                if(disc<0)return;
                var t=(-b-Mathf.Sqrt(disc))/a;
                if(t<=0||t>=nearest)return;
                nearest=t;match=beast;
            }
            Test(new(0,low?.93f:1.46f,.06f),new(.75f,.78f,1.58f));
            Test(new(0,low?.85f:1.63f,-1.1f),new(.49f,.69f,.76f));
            var high=beast?.State.Mood=="alert";
            Test(new(0,low?.66f:high?2.57f:1.04f,-1.77f),new(.45f,.61f,.71f));
        }
        if(!Survival&&!Dead(DinoId))Animal(Dino,null,Down(DinoId));
        foreach(var b in herd)if(!Dead(b.State.Id))Animal(b.Body,b,b.State.Mood=="resting"||Down(b.State.Id));
        if(match==null||!Sight(u,eye+dir*nearest))return null;
        return match;
    }
    static bool FreeTarget(Beast b,Member u){
        var a=b.State;
        return a.Trait==null&&a.Mood!="resting"&&a.Trust==0&&a.Visitor==null&&
            b.Pos.DistanceTo(Flat(u.Body.Position)) is >=ShotMin and <=ShotMax;
    }
    string FireDart(Member u,Operation op,out string note){
        note=null;
        if(u.Held!="pipe"||op.Slot!=u.Selected)return "Equip the reed pipe from your hotbar";
        if(u.Bag.GetValueOrDefault("dart")<1)return "Out of darts   ·   C   Craft";
        if(Seconds-u.LastShot<.72)return "Loading a dart";
        if(op.AimYaw is not float y||!float.IsFinite(y)||Mathf.Abs(y)>1e6f||
            op.AimPitch is not float p||!float.IsFinite(p)||p is < -1.33f or >1.11f)return "Aim the reed pipe";
        var start=u.Body.Position+Vector3.Up*1.65f;
        var basis=Basis.FromEuler(new(op.Shoulder?Math.Clamp(p,-1.18f,.5f):p,y,0));
        var eye=start;
        if(op.Shoulder){
            eye+=basis.Z*3.85f+basis.X*.91f;
            using var check=PhysicsRayQueryParameters3D.Create(start,eye,7);
            var hit=GetWorld3D().DirectSpaceState.IntersectRay(check);
            if(hit.Count!=0)eye=start.Lerp((Vector3)hit["position"],.89f);
            eye.Y=Mathf.Max(eye.Y,Land.Height(eye.X,eye.Z)+.26f);
        }
        var target=TracePipe(u,eye,-basis.Z);
        if(target!=null){
            var blocked=HerdAction(u,op with {Id=target.State.Id},out note);
            if(blocked!=null)return blocked;
        }else{
            u.Bag["dart"]--;
            note="Missed   ·   "+u.Bag["dart"]+" darts left";
        }
        u.LastShot=Seconds;
        Cue("pipe",start-basis.Z*.5f);
        return null;
    }
}
