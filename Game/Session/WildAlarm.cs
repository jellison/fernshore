using Godot;
using System;
using static System.MathF;

public partial class Expedition {
    // Only the authority runs WildMotion. Alert, flee and the selected landing
    // point already travel in the regular herd snapshot, including mid-flight.
    bool WatchHunter(Beast b,float dt){
        if(baselineRun)return false;
        var delta=hunter.Position-b.Body.Position;
        float range=delta.LengthSquared();
        if(range>16*16 || Abs(delta.Y)>5 || !See(b.Body.Position))return false;
        var a=b.State;
        float breakDistance=Hunt.Mode is "chase" or "windup" or "lunge"?12f:8f;
        // A cornered animal pauses between attempts. Do not send the herd
        // running over and over while it is still collecting itself.
        bool recovering=a.Mood=="alert" && a.Timer>1.2f;
        if(range<breakDistance*breakDistance && !recovering){
            Scatter(b,Flat(hunter.Position),true);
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

    // Try a straight exit first. If blocked, prefer a long diagonal to a
    // head-on run into a fence. Never select a path back toward the threat.
    Vector2 WildExit(Beast b,Vector2 away){
        Vector2 start=b.Pos, best=start;
        float score=0;
        float side=(b.State.Pattern&1)==0?1:-1;
        for(int i=0;i<=6;i++){
            var heading=away.Rotated(((i+1)/2)*(i%2==0?-side:side)*PI/6);
            float last=Land.Height(start.X,start.Y);
            for(int step=1;step<=12;step++){
                Vector2 p=start+heading*(step*.5f);
                if(!ClearWildStep(b,p,last))break;
                last=Land.Height(p.X,p.Y);
                if(step<3)continue;
                float value=step*(.6f+.4f*heading.Dot(away));
                if(value>score){score=value;best=p;}
                if(i==0&&step==12)return best;
            }
        }
        return best;
    }
}
