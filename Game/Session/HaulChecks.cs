using System;
using System.Linq;
using Godot;

public partial class Expedition {
    // Staged art and UI checks in --shoot only. The independent field-haul
    // route earns its own materials, tame and equipment with no grants.
    public void StagePack(){
        if(!IsTesting)throw new InvalidOperationException();
        var b=herd[0];
        FinishTame(b,"Contented");
        Stock.Refit(Starter);Stock.Toggle(Starter);
        b.Body.Position=Surface(new(-1.15f,2.5f),.06f);
        b.State.Pos=new(b.Body.Position);
        b.State.Angle=1.97f;
        Dino.Position=Surface(new(5.8f,-7),.03f);
        Walker.Position=Surface(new(-2.8f,7.22f),.04f);
        me.Bag=new(){{"timber",24},{"harness",1},{"spear",1},{"axe",1},{"bloom",7},
            {"stone",4},{"reed",8},{"wood",5},{"pipe",1},{"dart",3},{"poppy",2}};
        field=field with {Discoveries=CoastKit.Materials.Keys.ToArray()};
        SetCamera(-.345f,-.025f);
    }
    public void FramePack(){
        if(!IsTesting)throw new InvalidOperationException();
        Walker.Position=Surface(new(-3.65f,7.25f),.04f);
        SetCamera(-.36f,-.016f);
        ShowHud=false;
    }
    public void FrameTrail(){
        if(!IsTesting)throw new InvalidOperationException();
        var patch=field.Spots.First(s=>s.Kind=="timber");
        Walker.Position=Surface(new((patch.X+Land.Trail(patch.Z))*.5f,patch.Z+1.85f),.04f);
        var aim=Surface(Xz(patch),.23f)-Walker.Position-Vector3.Up*1.65f;
        SetCamera(Face(Flat(aim)),Mathf.Atan2(aim.Y,Flat(aim).Length()));
        ShowHud=true;Notice="";
    }
}
