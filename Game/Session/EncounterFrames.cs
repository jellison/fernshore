using Godot;
using System;

public partial class Expedition {
    // --shoot only. These arrange subjects for the camera, never change a save.
    public void PredatorFrame(bool close){
        if(!IsTesting)throw new InvalidOperationException();
        if(close){
            Rebuild(417);
            Stock.Refit(Starter);Stock.Toggle(Starter);
            Dino.Position=Surface(new(5.8f,-7),.03f);
            hunter.Position=Surface(new(-1.15f,2.5f),.04f);Hunt.Pos=new(hunter.Position);
            Walker.Position=Surface(new(-3.65f,7.25f),.04f);
            Hunt.Angle=1.74f;Hunt.Target=PlayerId;Hunt.Time=Windup;Hunt.Mode="windup";
            SetCamera(-.435f,-.075f);ShowHud=false;
        }else{
            Rebuild(417);
            ReadyTrial();ShowHud=true;
        }
    }
    public void ByCasualty(){
        if(!IsTesting)throw new InvalidOperationException();
        var b=herd[0];
        Collapse(hunters[0],b.State.Id,Danger.Wounds[b.State.Id]=new Wound());
        Hunt.Target=b.State.Id;Hunt.Time=12;Hunt.Mode="recover";
        hunter.Position=Surface(b.Pos+new Vector2(4.75f,-1.8f),.06f);
        Hunt.Pos=new(hunter.Position);Hunt.Angle=Face(b.Pos-Flat(hunter.Position));
        Walker.Position=Surface(b.Pos+new Vector2(3,5.3f),.05f);
        SetCamera(.15f,-.13f);Tell("",0);
    }
    public void ShelteredFrame(){
        Rebuild(417);
        Stock.Place(new Site(new(-4,5),true,Piece.Shelter));
        Walker.Position=Surface(new(-10.35f,1.45f),.04f);SetCamera(-2.02f,.012f);ShowHud=false;
    }
}
