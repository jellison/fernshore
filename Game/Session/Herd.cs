using System.Collections.Generic;
using System;
using System.Linq;
using Godot;
using static System.MathF;
using static CoastKit;

public partial class Expedition {
    HerdPose[] RecordHerd()=>herd.Select(b=>b.State).ToArray();
    void ReceiveHerd(SceneFrame f,bool first){
        foreach(var a in f.Herd){
            var b=herd[a.Pattern];
            if(!first && b.State.Id!=a.Id)throw new System.IO.InvalidDataException("Animal identity changed");
            b.State=a;
            if(first){
                b.Body.Position=a.Pos.Vec();b.Body.Rotation=new(0,a.Angle,0);
                b.Body.Velocity=Vector3.Zero;
                b.PrevMood=a.Mood;b.PrevTrait=a.Trait;
                b.Portal=null;
            }
        }
    }
    void BlendHerd(float alpha){
        foreach(var b in herd){
            var target=b.State.Pos.Vec();
            b.Body.Position=b.Body.Position.DistanceSquaredTo(target)>6?target:b.Body.Position.Lerp(target,alpha);
            b.Body.Rotation=new(0,Mathf.LerpAngle(b.Body.Rotation.Y,b.State.Angle,alpha),0);
        }
    }
    void SilenceHerd(){
        foreach(var b in herd)if(b.Skin!=null)b.Skin.CallsMuted=true;
    }
    void PresentMeadow(float dt){
        if(Engine.GetPhysicsFrames()%10==0)RefreshVisibility();
        foreach(var b in herd){
            var a=b.State;
            b.Skin.CallsMuted=Muted;
            if(!Muted && b.PrevMood!=a.Mood && a.Mood is "alert" or "flee")b.Skin.Contact(true);
            if(b.PrevTrait==null&&a.Trait!=null){
                if(!Muted)b.Skin.Contact();
                Tell(b.Name+" joined the herd    ·    "+a.Trait+"    ·    +"+a.Bonus.Sum()+" levels",5);
            }
            b.PrevTrait=a.Trait;b.PrevMood=a.Mood;
            b.Skin.SetGear(a.Pack?.Gear,a.Pack?.Items.GetValueOrDefault("timber")??0);
            b.Skin.Posture(a.Mood);b.Skin.Animate(dt,a.Speed);
        }
    }
    void ReleaseAbsentLeaders(){
        foreach(var b in herd){
            var a=b.State;
            if(a.Rider!=null&&!players.ContainsKey(a.Rider)){
                a.Rider=null;b.Skin?.SetRider(false);
            }
            if(a.Leader!=null&&!players.ContainsKey(a.Leader)){
                a.Mood="wait";a.Leader=null;b.Portal=null;
            }
            if(a.Visitor!=null&&!players.ContainsKey(a.Visitor)){
                a.Mood="graze";a.Timer=12;a.Visitor=null;
            }
        }
    }
    static void Deduct(HerdPose a)=>a.Quality=Math.Max(25,a.Quality-15);
    void FinishTame(Beast b,string trait){
        // Only the authority resolves this. Never recreate an animal at tame time.
        var a=b.State;
        a.Mood="wait";a.Trust=3;a.Trait=trait;a.Visitor=null;a.BackOff=false;
        a.Timer=a.Guard=0;
        var roll=new System.Random(BitConverter.ToInt32(Guid.ParseExact(a.Id,"N").ToByteArray(),0));
        for(int i=0;i<BonusCount(a.Quality);i++)a.Bonus[roll.Next(3)]++;
        autosave=29.9;
    }
    string HerdAction(Member u,Operation op,out string note){
        note=null;
        var b=herd.Find(x=>x.State.Id==op.Id);
        if(b==null)return "Choose a Parasaur";
        if(Down(op.Id))return "This animal cannot stand";
        var a=b.State;
        float d=Flat(u.Body.Position).DistanceTo(b.Pos);
        if(d>18 || Abs(u.Body.Position.Y-b.Body.Position.Y)>5 || !Sight(u,b.Body.Position+Vector3.Up*1.2f))
            return "Move into clear view";
        if(op.Op is "lead" or "stay"){
            if(a.Trait==null)return "That animal is still wild";
            if(a.Rider!=null)return b.Name+" has a rider";
            bool follow=op.Op=="lead";
            a.Leader=follow?u.Id:null;a.Mood=follow?"follow":"wait";b.Portal=null;
            note=b.Name+(follow?" is following":" will wait here");return null;
        }
        if(a.Trait!=null)return "Already tame   ·   Q   Follow or wait";
        if(op.Op=="abandon"){
            if(a.Mood=="resting")return "Give it time to wake";
            if(a.Trust==0&&a.Visitor==null)return "No feeding in progress";
            a.Trust=0;a.Visitor=null;a.BackOff=false;a.Mood="graze";a.Timer=12;
            note="Ended feeding   ·   The herd remembers any scares";return null;
        }
        if(op.Op=="dart"){
            if(a.Trust>0||a.Visitor!=null)return "Feeding in progress   ·   G   End feeding";
            if(a.Mood=="resting")return "Already asleep";
            if(d<ShotMin||d>ShotMax)return "Aim from 5–14 m away";
            if(u.Bag.GetValueOrDefault("pipe")==0 || u.Bag.GetValueOrDefault("dart")==0)return "C   Make a reed pipe and a sleep dart";
            float facing=op.AimYaw??u.Angle;
            if(!float.IsFinite(facing))return "Face the animal to aim";
            Vector2 front=new(-Sin(facing),-Cos(facing));
            if(front.Dot((b.Pos-Flat(u.Body.Position)).Normalized())<.89f)return "Face the animal to aim";
            u.Bag["dart"]--;a.Mood="resting";a.Guard=0;a.Timer=Rest;
            a.BackOff=false;
            Scatter(b,Flat(u.Body.Position),true);
            note="Dart landed   ·   Keep watch within 4 m";return null;
        }
        if(u.Bag.GetValueOrDefault("bloom")==0)return "Gather yellow Sunblooms first";
        if(a.Mood=="resting"){
            if(d>WatchDistance)return "Approach within 4 m";
            if(a.Guard<WatchSeconds)return "Stay close and keep watch";
            u.Bag["bloom"]--;
            FinishTame(b,"Resilient");return null;
        }
        if(a.Mood=="approach")return "Hold still while it approaches";
        if(a.Mood=="flee"||a.Mood=="alert")return "Wait for the head to lower";
        if(d<OfferMin||a.BackOff)return "Step back to give it space";
        if(d>OfferMax)return "Walk to within 4–6 m";
        if(Flat(u.Body.Velocity).Length()>.55f)return "Stand still to offer a Sunbloom";
        a.Mood="approach";a.Timer=7;a.Visitor=u.Id;
        a.Destination=new Point(u.Body.Position);
        note="Hold still   ·   Let "+b.Name+" come to you";
        return null;
    }
    void Scatter(Beast focus,Vector2 origin,bool dart){
        foreach(var b in herd){
            var a=b.State;
            if(a.Trait!=null||a.Mood is "resting" or "flee"||b.Pos.DistanceTo(focus.Pos)>10)continue;
            if(!dart&&(b==focus||a.Visitor!=null))Deduct(a);
            var away=(b.Pos-origin).Normalized();
            if(away.LengthSquared()<.5f)away=Vector2.Up;
            a.Mood="flee";a.Visitor=null;a.BackOff=false;
            a.Destination=new Point(Surface(b.Pos+away*Min(6,Max(0,108-b.Pos.Length()))));
            a.Timer=1.55f;
        }
    }
    Vector2 Companion(Beast b,float dt){
        var a=b.State;
        if(a.Leader==null || !players.TryGetValue(a.Leader,out var leader)){
            a.Mood="wait";a.Leader=null;
            a.Energy=Min(1,a.Energy+RestRate(a.Trait)*dt);
            a.Winded=Max(0,a.Winded-dt);
            return Vector2.Zero;
        }
        var target=AimFollow(b.Pos,Flat(leader.Body.Position),ref b.Portal,ref b.Side);
        var dir=target-b.Pos;
        float want=Math.Clamp((dir.Length()-(b.Portal==null?3.15f:.12f))*2.2f,0,b.Portal==null?8.5f:3.45f);
        a.Winded=Max(0,a.Winded-dt);
        if(want<1)a.Energy=Min(1,a.Energy+RestRate(a.Trait)*dt);
        else if(a.Winded>0)want=Min(want,3.3f);
        else if(want>5.6f){
            a.Energy=Max(0,a.Energy-dt/(6+.3f*(a.Wild[1]+a.Bonus[1])));
            if(a.Energy==0)a.Winded=FatigueTime(a.Trait);
        }
        if(a.Winded==0&&a.Energy<=0)a.Energy=.4f;
        return dir.Normalized()*want;
    }
    Vector2 WildMotion(Beast b,float dt){
        var a=b.State;
        a.Timer=Max(0,a.Timer-dt);
        if(a.Mood=="resting"){
            bool watched=players.Values.Any(p=>!Riding(p)&&Flat(p.Body.Position).DistanceTo(b.Pos)<=WatchDistance
                && Sight(p,b.Body.Position+Vector3.Up));
            if(watched)a.Guard=Min(WatchSeconds,a.Guard+dt);
            if(a.Timer<=0){
                a.Mood="alert";a.Timer=3;a.Guard=0;Deduct(a);
                if(!Dedicated&&b.Body.Position.DistanceTo(Walker.Position)<18)Tell(b.Name+" woke up   ·   Prepare a new dart");
            }
            return Vector2.Zero;
        }
        if(a.Mood=="flee"){
            var escape=Flat(a.Destination.Vec())-b.Pos;
            if(a.Timer>0&&escape.Length()>.55f)return escape.Normalized()*5.15f;
            a.Mood="alert";a.Timer=2.4f;return Vector2.Zero;
        }
        float near=1000;
        Vector2 threat=default;
        bool scare=false;
        foreach(var u in players.Values){
            Vector2 at=Flat(u.Body.Position);
            float d=b.Pos.DistanceTo(at);
            if(d<near){threat=at;near=d;}
            if(d<=7.7f && (Flat(u.Body.Velocity).Length()>5.75f || SeatId==u.Id&&angleGlide>2.2f ||
                RideHerd(u)?.State.Speed>2.2f)){
                scare=true;threat=at;break;
            }
        }
        if(scare||near<1.57f){
            Scatter(b,threat,false);return Vector2.Zero;
        }
        if(a.Mood=="approach"){
            if(a.Visitor==null||!players.TryGetValue(a.Visitor,out var u)||Riding(u)||u.Bag.GetValueOrDefault("bloom")<1){
                a.Visitor=null;a.Mood="graze";a.Timer=12;return Vector2.Zero;
            }
            Vector2 origin=Flat(u.Body.Position);
            if(origin.DistanceTo(Flat(a.Destination.Vec()))>.65f || a.Timer<=0){
                if(origin.DistanceTo(Flat(a.Destination.Vec()))>.65f)Deduct(a);
                a.Visitor=null;a.Mood="alert";a.Timer=1.7f;
                return Vector2.Zero;
            }
            var diff=origin-b.Pos;
            if(diff.Length()>2.95f)return diff.Normalized()*1.38f;
            // The offer reserves the method, never food. Debit only on contact.
            if(a.Timer<6.15f && Sight(u,b.Body.Position+Vector3.Up)){
                u.Bag["bloom"]--;a.Trust++;a.Visitor=null;
                if(a.Trust==3)FinishTame(b,"Contented");
                else {a.Mood="alert";a.BackOff=true;a.Timer=1.3f;autosave=29.85;}
            }
            return Vector2.Zero;
        }
        if(a.BackOff&&near>=OfferMin)a.BackOff=false;
        if(a.Mood=="alert" && (a.Timer>0||a.BackOff))return Vector2.Zero;
        if(a.Mood=="alert"){a.Mood="graze";a.Timer=12;}
        // A low head is the invitation. Walking into the muzzle before an offer
        // makes it look up. Staying in the comfortable band keeps it still.
        if(near<3.45f){a.Mood="alert";a.BackOff=true;a.Timer=1.1f;return Vector2.Zero;}
        if(near<8.5f || a.Trust>0) {
            a.Mood="graze";a.Timer=9;return Vector2.Zero;
        }
        if(a.Mood=="roam"){
            var diff=Flat(a.Destination.Vec())-b.Pos;
            if(a.Timer<=0||diff.Length()<.65f){
                a.Mood="graze";a.Timer=8+2*a.Pattern;return Vector2.Zero;
            }
            return diff.Normalized()*.95f;
        }
        if(a.Timer<=0){
            var home=Flat(a.Home.Vec());
            Vector2 target=home+Vector2.FromAngle(a.Pattern*1.2f+(++a.Turn)*2.37f)*2.75f;
            if(a.Turn%2==0)target=home;
            if(Dry(target)&&Stock.Passable(target,DinoRadius)&&!Trees.Blocked(target.X,target.Y,1)){
                a.Destination=new Point(Surface(target));
                a.Mood="roam";a.Timer=8;
            } else a.Timer=5;
        }
        return Vector2.Zero;
    }
    void MoveHerd(float dt){
        foreach(var b in herd){
            var a=b.State;
            if(Down(a.Id)){a.Speed=0;continue;}
            if(a.Rider!=null)continue; // Already moved once by the rider in MoveParty.
            var move=a.Trait==null?WildMotion(b,dt):Companion(b,dt);
            if(Impaired(a.Id))move=move.LimitLength(2.7f);
            Vector2 aim=move;
            if(a.Mood=="approach")aim=Flat(a.Destination.Vec())-b.Pos;
            if(aim.LengthSquared()>.01f){
                a.Angle=Mathf.LerpAngle(a.Angle,Face(aim),1-Exp(-4.6f*dt));
                // Turn before taking a full stride.
                move*=Math.Clamp(.25f+.75f*Cos(a.Angle-Face(aim)),.06f,1);
            }
            b.Body.Rotation=new(0,a.Angle,0);
            Drive(b.Body,new(move.X,0,move.Y),dt,false);
            a.Pos=new Point(b.Body.Position);a.Speed=Flat(b.Body.GetRealVelocity()).Length();
        }
    }
}
