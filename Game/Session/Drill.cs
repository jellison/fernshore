using Godot;
using System;

public partial class Expedition {
    // The field trial uses its own transient scene and never writes into a
    // player's world. The same saved state is restored at the end of a trial.
    DiskWorld drillOrigin;
    public bool Training=>drillOrigin!=null;
    public void Practice(){
        if(IsGuest||Connecting||Hosting||Dedicated)return;
        if(Training){
            var original=drillOrigin;drillOrigin=null;
            Rebuild(original.State.Seed,original.State.Camp.Survival,original.State.WorldName);LoadDisk(original);
            SetPause(false);Tell("Back on your coast");return;
        }
        if(!SaveWorld())return;
        drillOrigin=DiskImage();
        Rebuild(417,true);
        ReadyTrial();
        SetPause(false);Tell("Field practice   ·   Z to divert   ·   H then P to leave",5);
    }
    void ReadyTrial(){
        var b=herd[0];
        FinishTame(b,"Contented");b.State.Pack.Gear="harness";
        b.State.Pack.Items["timber"]=24;
        if(Starter!=null){Stock.Refit(Starter);Stock.Toggle(Starter);}
        Vector2 Trail(float z,float offset=0)=>new(Land.Trail(z)+offset,z);
        b.Body.Position=Surface(Trail(-43,-1.25f),.05f);
        b.State.Pos=new(b.Body.Position);b.State.Angle=-.85f;b.Body.Rotation=new(0,b.State.Angle,0);
        b.PrevTrait=b.State.Trait;b.PrevMood=b.State.Mood;
        Walker.Position=Surface(Trail(-38.2f,2.8f),.08f);Walker.Velocity=Vector3.Zero;
        hunter.Position=Surface(Trail(-51,2.7f),.04f);hunter.Velocity=Vector3.Zero;
        Hunt.Pos=new(hunter.Position);Hunt.Angle=Face(b.Pos-Flat(hunter.Position));
        hunter.Rotation=new(0,Hunt.Angle,0);
        me.Bag=new(){{"bloom",3},{"reed",3},{"saddle",1}};
        SetCamera(Face(Flat(b.Body.Position-Walker.Position).Normalized()+Flat(hunter.Position-Walker.Position).Normalized()),-.05f);
    }
}
