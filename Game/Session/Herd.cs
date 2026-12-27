using System.Collections.Generic;
using System;
using System.Linq;
using Godot;
using static System.MathF;
using static CoastKit;

public partial class Expedition {
    // A guest gets every tame and the wildlife around their own character.
    // A save has everything, including the animals that have no body now.
    HerdPose[] RecordHerd(Member viewer=null)=>viewer==null?
        herd.Select(b=>b.State).Concat(dormantHerd).ToArray():
        herd.Where(b=>b.State.Trait!=null||Near(viewer,b.Body)).Select(b=>b.State).ToArray();
    List<HunterState> RecordHunters(Member viewer=null)=>viewer==null?
        hunters.Select(s=>s.State).Concat(dormantHunters).ToList():
        hunters.Where(s=>Near(viewer,s.Body)).Select(s=>s.State).ToList();
    // Animals wake by horizontal distance. One on a level far above or below
    // must reach the guest all the same.
    bool Near(Member u,CharacterBody3D body)=>!Land.Continental || Flat(u.Body.Position).DistanceTo(Flat(body.Position))<=SleepRange;

    Beast AddBeast(HerdPose a){
        var actor=Person(Names[a.Pattern],DinoRadius,2.38f,16,31,a.Pos.Vec());
        BrackenVisual skin=null;
        if(!Dedicated){
            skin=new BrackenVisual();
            skin.SetGear(null,0);
            actor.AddChild(skin);
            skin.SetWild(a.Pattern);
            foreach(var node in skin.FindChildren("*","MeshInstance3D",true,false))((MeshInstance3D)node).Layers=3;
        }
        actor.Rotation=new(0,a.Angle,0);
        var b=new Beast{Body=actor,Skin=skin,State=a,PrevMood=a.Mood,PrevTrait=a.Trait};
        herd.Add(b);
        ResetFollower(a.Id);
        return b;
    }
    void RemoveBeast(Beast b){
        if(subject==b)ClearSelection();
        if(b.Skin!=null)b.Skin.CallsMuted=true;
        herd.Remove(b);
        ResetFollower(b.State.Id);
        island.RemoveChild(b.Body);b.Body.QueueFree();
    }
    void ReceiveHerd(SceneFrame f,bool first){
        foreach(var b in herd.ToArray())if(first||!f.Herd.Any(a=>a.Id==b.State.Id))RemoveBeast(b);
        foreach(var a in f.Herd){
            // Wildlife in a save wakes only when a player is near.
            if(first && !IsGuest && Land.Continental && a.Trait==null){dormantHerd.Add(a);continue;}
            var b=herd.Find(b=>b.State.Id==a.Id);
            if(b==null)AddBeast(a);else b.State=a;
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
        for(int i=clippings.Count-1;i>=0;i--)
            if(!clippings[i].Advance(dt,audio))clippings.RemoveAt(i);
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
            b.Skin.Posture(a.Mood);
            b.Skin.Animate(dt,a.Speed,InjuryOf(a.Id)?.Stage??"well");
        }
    }
    void ReleaseAbsentLeaders(){
        foreach(var b in herd){
            var a=b.State;
            if(a.Rider!=null&&!players.ContainsKey(a.Rider)){
                a.Rider=null;b.Skin?.SetRider(false);
            }
            if(a.Leader!=null&&!players.ContainsKey(a.Leader)){
                a.Mood="wait";a.Leader=null;ResetFollower(a.Id);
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
        float above=Abs(u.Body.Position.Y-b.Body.Position.Y);
        if(d>18 || above>8.5f || !Sight(u,b.Body.Position+Vector3.Up*1.2f))
            return "Move into clear view";
        if(above>5)return a.Trait==null && op.Op=="offer"?b.Name+" can't get to you   ·   Meet it on its own level":"Move into clear view";
        if(op.Op is "lead" or "stay"){
            if(a.Trait==null)return "That animal is still wild";
            if(a.Rider!=null)return b.Name+" has a rider";
            bool follow=op.Op=="lead";
            a.Leader=follow?u.Id:null;a.Mood=follow?"follow":"wait";ResetFollower(a.Id);
            note=b.Name+(follow?" is following":" will wait here");return null;
        }
        if(a.Trait!=null)return "Already tame   ·   J   Follow or wait";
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
            // FireDart already traced the selected pipe to this animal.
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
        var here=Flat(u.Body.Position);
        if(FeedingWay(b,here) is not {} way)return b.Name+(Cliff(b.Pos,here)?
            " can't get to you   ·   Meet it on its own level":" can't get to you   ·   Move to open ground");
        b.Way=way;
        float length=b.Pos.DistanceTo(way.Count>0?way[^1]:here);
        for(int i=1;i<way.Count;i++)length+=way[i].DistanceTo(way[i-1]);
        // Time to walk there, turn and eat.
        a.Mood="approach";a.Timer=Max(7,3.5f+length/1.2f);a.Visitor=u.Id;
        a.Destination=new Point(u.Body.Position);
        note="Hold still   ·   Let "+b.Name+" come to you";
        return null;
    }
    // The walk to an outstretched hand, empty when nothing is in between, or
    // null when it would be a long way round. The animal stops at arm's length.
    const float LongestOffer=13,ArmsLength=2.85f;
    List<Vector2> FeedingWay(Beast b,Vector2 to){
        var from=b.Pos;
        var stop=to.MoveToward(from,ArmsLength);
        if(Meets(stop,to) && ClearStride(from,stop,null,Brush))return new();
        var found=footing.Now(new(){From=from,To=to,Room=DinoRadius,Limit=LongestOffer,Near=ArmsLength,
            Meets=p=>Meets(p,to),Leaves=p=>StepsClear(from,p,.5f)});
        return found.Found?found.Way:null;
    }
    bool Meets(Vector2 animal,Vector2 hand)=>
        Abs(Land.Height(animal.X,animal.Y)-Land.Height(hand.X,hand.Y))<1.6f && ClearStride(animal,hand,null,.2f);
    void Scatter(Beast focus,Vector2 origin,bool externalAlarm,bool rush=false){
        foreach(var b in herd){
            var a=b.State;
            if(a.Trait!=null||a.Mood is "resting" or "flee"||b.Pos.DistanceTo(focus.Pos)>10)continue;
            if(!externalAlarm&&(b==focus||a.Visitor!=null))Deduct(a);
            var away=(b.Pos-origin).Normalized();
            if(away.LengthSquared()<.5f)away=Vector2.Up;
            var exit=WildPath(b,away,rush?22:12,true);
            a.Visitor=null;a.BackOff=false;
            a.Mood=exit==b.Pos?"alert":"flee";
            a.Destination=new Point(Surface(exit));
            a.Timer=exit==b.Pos?2.4f:rush?2.5f:1.85f;
        }
    }
    // A tame that wants to go faster than Tiring uses up its energy. Trot is what
    // it can keep up, and has to stay above the 4.7 m/s of a player on foot.
    const float Tiring=5.6f,Trot=5.4f;
    Vector2 Companion(Beast b,float dt){
        var a=b.State;
        if(a.Leader==null || !players.TryGetValue(a.Leader,out var leader)){
            a.Mood="wait";a.Leader=null;
            a.Energy=Min(1,a.Energy+RestRate(a.Trait)*dt);
            a.Winded=Max(0,a.Winded-dt);
            return Vector2.Zero;
        }
        var dir=SteerFollower(a.Id,b.Body,leader,dt);
        float want=dir.Length();
        if(a.Winded>0){
            a.Winded=Max(0,a.Winded-dt);
            // The rest gives some breath back before the next run. Without it a
            // tame that has fallen behind is winded again at once, for good.
            if(a.Winded==0)a.Energy=Max(a.Energy,.4f);
        }
        if(want<1)a.Energy=Min(1,a.Energy+RestRate(a.Trait)*dt);
        else if(a.Winded>0)want=Min(want,3.3f);
        else if(want>Tiring){
            a.Energy=Max(0,a.Energy-dt/(6+.3f*(a.Wild[1]+a.Bonus[1])));
            if(a.Energy==0)a.Winded=FatigueTime(a.Trait);
        }
        return dir.Normalized()*want;
    }
    Vector2 WildMotion(Beast b,float dt){
        var a=b.State;
        a.Timer=Max(0,a.Timer-dt);
        a.Health.Recover(Seconds);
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
            if(a.Timer>0&&escape.Length()>.55f){
                var dir=escape.Normalized();
                if(ClearWildStep(b,b.Pos+dir*.5f,Land.Height(b.Pos.X,b.Pos.Y))){
                    bool chased=ChargingHunter(b.Body.Position,24)!=null;
                    return dir*Min(chased?8.3f:5.15f,escape.Length()*4);
                }
            }
            // Check for a pursuing hunter at the end of a clear run. Only a
            // cornered animal should pause while a predator is closing in.
            if(escape.Length()<=.55f && ChargingHunter(b.Body.Position)!=null){
                a.Mood="alert";a.Timer=0;
                if(WatchHunter(b,dt))return Vector2.Zero;
            }
            a.Mood="alert";a.Timer=2.4f;return Vector2.Zero;
        }
        if(WatchHunter(b,dt))return Vector2.Zero;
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
            if(a.Mood!="alert"||a.Timer<=1.2f)Scatter(b,threat,false);
            return Vector2.Zero;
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
            var way=b.Way??=FeedingWay(b,origin)??new();
            while(way.Count>0 && (b.Pos.DistanceSquaredTo(way[^1])<.16f ||
                way.Count==1 && diff.Length()<2.9f && Meets(b.Pos,origin)))way.RemoveAt(way.Count-1);
            if(way.Count>0)return (way[^1]-b.Pos).Normalized()*1.38f;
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
        // An unfinished feeding keeps its trust, even when the visitor has
        // left and the grazer resumes walking.
        if(near<8.5f) {
            a.Mood="graze";a.Timer=9;return Vector2.Zero;
        }
        if(a.Mood=="roam"){
            var diff=Flat(a.Destination.Vec())-b.Pos;
            // A new wall or parked tame can cut off the current walk.
            // Settle here and try another spot later.
            var dir=diff.Normalized();
            if(a.Timer<=0||diff.Length()<.65f||!ClearWildStep(b,b.Pos+dir*.5f,Land.Height(b.Pos.X,b.Pos.Y))){
                a.Mood="graze";a.Timer=8+2*a.Pattern;return Vector2.Zero;
            }
            return dir*.95f;
        }
        if(a.Timer<=0)ChooseGrazingSpot(b);
        return Vector2.Zero;
    }
    void MoveHerd(float dt){
        foreach(var b in herd){
            var a=b.State;
            if(Down(a.Id)){a.Speed=0;continue;}
            if(a.Rider!=null)continue; // Already moved once by the rider in MoveParty.
            if(!Settled(b.Pos)){a.Speed=0;continue;}
            var from=b.Body.Position;
            var move=a.Trait==null?WildMotion(b,dt):Companion(b,dt);
            if(Impaired(a.Id))move=move.LimitLength(2.7f);
            Vector2 aim=move;
            if(a.Mood=="approach" && !(b.Way?.Count>0))aim=Flat(a.Destination.Vec())-b.Pos;
            if(aim.LengthSquared()>.01f){
                a.Angle=Mathf.LerpAngle(a.Angle,Face(aim),1-Exp(-4.6f*dt));
                // Turn before taking a full stride.
                move*=Math.Clamp(.25f+.75f*Cos(a.Angle-Face(aim)),.06f,1);
            }
            b.Body.Rotation=new(0,a.Angle,0);
            // Most of a wild herd is grazing at any moment. An animal that has
            // settled only checks its footing now and then, in case somebody
            // digs or builds there. Collision is most of the cost of a herd.
            bool still=a.Trait==null && move==Vector2.Zero && b.Settled==from;
            if(still && ++b.Rested%20!=0){a.Speed=0;continue;}
            Drive(b.Body,new(move.X,0,move.Y),dt,false);
            b.Settled=move==Vector2.Zero && b.Body.IsOnFloor() && b.Body.Position.DistanceSquaredTo(from)<1e-6f?b.Body.Position:null;
            a.Pos=new Point(b.Body.Position);a.Speed=Flat(b.Body.GetRealVelocity()).Length();
        }
    }
}
