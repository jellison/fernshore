using Godot;
using System;
using System.Linq;

public partial class Expedition {
    // Staged only on the disposable --shoot coast. Build using normal
    // grid, overlap and support checks, with timber for a two-bay lodge.
    public void HouseStudy(){
        if(!IsTesting)throw new InvalidOperationException();
        Rebuild(417);
        Stock.Exchange(48);
        Walker.Position=Surface(new(-.2f,12),.04f);
        Segment Add(Piece kind,int x,int z,bool rotated=false){
            Site site=new(new(x,z),rotated,kind);
            var result=Stock.Place(site);
            if(result==null)throw new InvalidOperationException($"{kind} {site.Xz} {Stock.Check(site)}");
            return result;
        }
        foreach(int x in new[]{-5,-3})foreach(int z in new[]{4,6,8}){
            Add(Piece.Foundation,x,z);
            Add(Piece.Floor,x,z);
        }
        foreach(int x in new[]{-5,-3})Add(Piece.Wall,x,3);
        foreach(int z in new[]{4,6})foreach(int x in new[]{-6,-2})Add(Piece.Wall,x,z,true);
        Add(Piece.Wall,-3,7);
        Stock.Toggle(Add(Piece.Door,-5,7));
        foreach(int x in new[]{-5,-3})foreach(int z in new[]{4,6})Add(Piece.Roof,x,z);
        var chest=Add(Piece.Chest,-3,8);
        chest.Items=new(){{"reed",12},{"stone",5},{"wood",3},{"timber",16},{"poppy",8},{"knife",1}};
        me.Bag=new(){{"axe",1},{"bloom",6},{"reed",1},{"wood",1}};
        field=field with {Discoveries=CoastKit.Materials.Keys.ToArray()};
        Dino.Position=Surface(new(.85f,3.55f),.05f);Dino.Rotation=new(0,-2.94f,0);
        Walker.Position=Surface(new(-.6f,13.3f),.03f);
        SetCamera(.415f,-.065f);
        ShowHud=false;
    }
    public void ChestStudy(){
        if(!IsTesting)throw new InvalidOperationException();
        ShowHud=true;
        Walker.Position=Surface(new(-3.75f,10.1f),.03f);
        Walker.Velocity=Vector3.Zero;
        SetCamera(-.34f,-.48f);
    }
}
