using Godot;
using System;

// Wild populations are persistent. A defeated animal escapes and recovers
// instead of disappearing from the world's fixed roster.
public sealed class WildHealth {
    public int Hp {get;set;}=100;
    public double LastHit {get;set;}=-30;
    public bool Valid()=>Hp is >=0 and <=100 && double.IsFinite(LastHit);
    public void Recover(double now){
        if(now-LastHit>=10)Hp=100;
    }
    public bool Hit(double now){
        Recover(now);
        if(Hp==0)return false;
        Hp=Math.Max(0,Hp-25);
        LastHit=now;
        return true;
    }
}

public partial class Expedition {
    const double JabDuration=.6, JabImpact=.24;
    const float JabReach=2.3f;
    float JabPhase(Member u)=>(float)Math.Clamp((Seconds-u.JabStart)/JabDuration,0,1);

    string StartJab(Member u,Operation op){
        if(u.Held!="spear"||op.Slot!=u.Selected)return "Equip the flint spear";
        if(Seconds-u.JabStart<JabDuration||u.StepEnd>Seconds)return "Finish your move first";
        if(op.AimYaw is not float y||!float.IsFinite(y)||Mathf.Abs(y)>1e6f||
           op.AimPitch is not float p||!float.IsFinite(p)||p is < -1.33f or >1.11f)return "Aim the spear";
        u.JabStart=Seconds;
        u.PendingJab=op;
        u.JabShoulder=op.Shoulder;
        if(Hosting)Broadcast(new Packet("jab",Player:u.Id,Action:new Operation("jab",Shoulder:op.Shoulder)));
        return null;
    }

    // The host tests the original aim from the current position at full extension.
    void ResolveJab(Member u){
        if(u.PendingJab is not {} op)return;
        if(u.Held!="spear"||op.Slot!=u.Selected||Riding(u)||u.StepEnd>Seconds){
            u.PendingJab=null;return;
        }
        if(Seconds-u.JabStart<JabImpact)return;
        u.PendingJab=null;
        var (start,eye,basis)=AimRay(u,op.Shoulder,op.AimYaw.Value,op.AimPitch.Value);
        var grazer=TraceAnimal(u,eye,-basis.Z,true,out var raptor);
        if(raptor==null && (grazer==null||grazer.State.Trait!=null||grazer.State.Mood=="resting"))return;
        var health=raptor!=null?raptor.State.Health:grazer.State.Health;
        if(!health.Hit(Seconds))return;
        if(raptor!=null){
            var h=raptor.State;
            if(health.Hp==0){
                State(raptor,"distracted",10);
                h.Angle=Face(raptor.Pos-Flat(start));
            }else{
                h.Target=u.Id;
                h.Struck=false;
                State(raptor,"recover",.36f);
            }
        }else Scatter(grazer,Flat(start),true,true);
        autosave=Math.Max(autosave,29);
        string note=(raptor!=null?"Utahraptor":grazer.Name)+(health.Hp==0?" driven off":"   ·   −25 HP");
        if(u==me)ChopFeedback(note,true);
        else foreach(var (peer,id) in peerUsers)
            if(id==u.Id)Send(peer,new Packet("impact",Note:note));
    }
}
