using Godot;
using System;
using static System.MathF;

public partial class Expedition {
    Stalker ChargingHunter(Vector3 at,float range=float.PositiveInfinity){
        if(baselineRun)return null;
        foreach(var s in hunters)if(s.Rushing && s.Body.Position.DistanceSquaredTo(at)<range*range)return s;
        return null;
    }

    // Only the authority runs WildMotion. Alert, flee and the selected landing
    // point already travel in the regular herd snapshot, including mid-flight.
    bool WatchHunter(Beast b,float dt){
        if(baselineRun)return false;
        // React to a charge first, then to whichever hunter is closest.
        Stalker seen=null;
        float range=16*16;
        foreach(var s in hunters){
            var apart=s.Body.Position-b.Body.Position;
            float d=apart.LengthSquared();
            if(d>16*16 || Abs(apart.Y)>5 || seen!=null && (seen.Rushing==s.Rushing?d>=range:seen.Rushing) || !See(s,b.Body.Position))continue;
            seen=s;range=d;
        }
        if(seen==null)return false;
        var delta=seen.Body.Position-b.Body.Position;
        var a=b.State;
        float breakDistance=seen.Rushing?14f:8f;
        // A cornered animal pauses between attempts. Do not send the herd
        // running over and over while it is still collecting itself.
        bool recovering=a.Mood=="alert" && a.Timer>1.2f;
        if(range<breakDistance*breakDistance && !recovering){
            Scatter(b,seen.Pos,true,seen.Rushing);
        }else{
            // Completed bites still count. An offer interrupted by wildlife
            // releases the approach before it can debit a flower or quality.
            a.Visitor=null;
            a.BackOff=false;
            a.Timer=recovering?a.Timer:1.1f;
            a.Mood="alert";
            a.Angle=Mathf.LerpAngle(a.Angle,Face(Flat(delta)),1-Exp(-4.6f*dt));
        }
        return true;
    }

    bool ClearWildStep(Beast b,Vector2 p,float lastHeight){
        if(!Land.OnMap(p.X,p.Y))return false;
        float h=Land.Height(p.X,p.Y);
        if(h<.1f || Abs(h-lastHeight)>.38f || Trees.Blocked(p.X,p.Y,DinoRadius) ||
            !Stock.Passable(p,DinoRadius))return false;
        // Actual actor positions matter here. Keep room for the animal to move
        // away if the start of its route is already crowded.
        bool Crowded(Vector2 other,float radius){
            float next=p.DistanceSquaredTo(other);
            return next<radius*radius && next<b.Pos.DistanceSquaredTo(other);
        }
        foreach(var other in herd)
            if(b!=other&&!Dead(other.State.Id)&&Crowded(other.Pos,DinoRadius*2+.18f))return false;
        if(!Survival&&!Dead(DinoId)&&Crowded(Flat(Dino.Position),DinoRadius*2+.18f))return false;
        foreach(var u in players.Values)
            if(!Riding(u)&&Crowded(Flat(u.Body.Position),DinoRadius+PlayerRadius+.35f))return false;
        return true;
    }

    // Start each leg where the animal actually stopped. Its heading, turn
    // counter and destination are in the snapshot, so reloading cannot
    // reroll a walk or steer it back toward the original clearing.
    void ChooseGrazingSpot(Beast b){
        var a=b.State;
        a.Turn=a.Turn==int.MaxValue?0:a.Turn+1;
        var rng=new System.Random(unchecked(Seed*65537 ^ a.Pattern*7919 ^ a.Turn*0x2C1B3C6D ^ a.Salt));
        float turn=(rng.NextSingle()-.5f)*3.8f;
        var ahead=new Vector2(-Sin(a.Angle),-Cos(a.Angle));
        var target=WildPath(b,ahead.Rotated(turn),rng.Next(6,14),false);
        if(target==b.Pos){a.Timer=3;return;}
        a.Destination=new Point(Surface(target));
        a.Mood="roam";
        a.Timer=8;
    }

    // Scout the entire stride, including the gaps between clear endpoints.
    // A grazer can turn around if penned in. An escape must never point
    // back toward the threat, even when a longer path is available there.
    Vector2 WildPath(Beast b,Vector2 preferred,int steps,bool escape){
        Vector2 start=b.Pos, best=start;
        float score=0;
        float side=(b.State.Pattern&1)==0?1:-1;
        int lastTurn=escape?6:11;
        // Only an animal in flight cuts across the bank of a face. One that
        // has come to rest there may still walk off it.
        bool level=!escape && !Land.OnFace(start);
        for(int i=0;i<=lastTurn;i++){
            var heading=preferred.Rotated(((i+1)/2)*(i%2==0?-side:side)*PI/6);
            float last=Land.Height(start.X,start.Y);
            var from=start;
            for(int step=1;step<=steps;step++){
                Vector2 p=start+heading*(step*.5f);
                if(!ClearWildStep(b,p,last) || level && CrossesFace(from,p))break;
                from=p;
                last=Land.Height(p.X,p.Y);
                if(step<3)continue;
                float value=step*(.6f+.4f*heading.Dot(preferred));
                if(value>score){score=value;best=p;}
                if(i==0&&step==steps)return best;
            }
        }
        return best;
    }
    // Whether a step of up to a metre ends on a face or cuts a corner of one.
    bool CrossesFace(Vector2 from,Vector2 to)=>Land.OnFace(to) ||
        from.Floor().X!=to.Floor().X && from.Floor().Y!=to.Floor().Y && (Land.OnFace(new(from.X,to.Y)) || Land.OnFace(new(to.X,from.Y)));
}
