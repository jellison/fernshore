using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

public partial class Expedition {
    public async Task<int> CheckHouse(){
        if(!IsTesting)throw new InvalidOperationException("Use a disposable coast");
        int count=0;
        void Check(bool ok,string label){
            if(!ok)throw new InvalidOperationException($"{label} | {Hint} | {Notice} | {Walker.Position}");
            GD.Print("PASS  "+label);count++;
        }
        async Task Wait(int ticks=3){
            while(ticks-->0)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
        }
        void Press(Key key){
            foreach(bool down in new[]{true,false}){
                using var input=new InputEventKey {Keycode=key, PhysicalKeycode=key, Pressed=down};
                Input.ParseInputEvent(input);Input.FlushBufferedEvents();
            }
        }
        void Pointer(Vector2 p,MouseButton button=MouseButton.Left){
            foreach(bool down in new[]{true,false}){
                using var input=new InputEventMouseButton{Position=p,ButtonIndex=button,Pressed=down};
                _Input(input);
            }
        }
        void Palette()=>Pointer(default,MouseButton.Right);
        void AimAt(Vector2 p,float height=0){
            var v=Surface(p,height)-(Walker.Position+Vector3.Up*1.65f);
            SetCamera(Face(Flat(v)),Mathf.Atan2(v.Y,Flat(v).Length()));
        }
        Rebuild(417);SetPause(false);
        Walker.Position=Surface(new(-3,10.25f),.04f);await Wait(10);
        me.Bag=new(){{"axe",1},{"spear",1}};
        BindSlot(6,"axe");BindSlot(7,"spear");FixtureEquip("hammer",0);
        Palette();await Wait();
        Check(Hud.BuildOpen&&!Hud.SatchelOpen&&!IsPaused&&MenuTimber==44,"Right-click with a hammer opens a live building palette with reachable timber");
        Press(Key.Tab);await Wait();
        Check(!Hud.BuildOpen&&Hud.SatchelOpen&&!Hud.Crafting,"Tab replaces the build palette with inventory");
        Press(Key.Tab);Palette();await Wait();
        Pointer(Hud.BuildCell(Tool.Foundation).GetCenter());
        var center=new Vector2(-3,6);
        AimAt(center);await Wait();
        Check(!Hud.BuildOpen&&Mode==Tool.Foundation&&Valid&&Proposal.Xz==center&&snapGuide.Visible,
            "Mouse selection shows a snapped foundation with both slots 7 and 8 bound");
        Pointer(default);await Wait();
        Check(Stock.TimberLeft==41&&!Valid&&Stock.Parts.Count==5,"A placement click consumes three timber and rejects an overlapping base");
        Palette();Press(Key.Key7);Press(Key.R);await Wait();
        Check(Mode==Tool.Floor&&Valid&&Proposal.Turned&&Proposal.Xz==center&&SlotItem(6)=="axe",
              "Palette shortcut rotates boards on their original cell without changing the hotbar");
        Pointer(default);await Wait();
        var foundation=Stock.Parts.Single(p=>p.Site.Kind==Piece.Foundation);
        var floor=Stock.Parts.Single(p=>p.Site.Kind==Piece.Floor);
        Check(Stock.CanRemove(foundation)!=null&&floor.Y==foundation.Y&&Stock.TimberLeft==39,
              "Floor inherits its base height and protects the foundation underneath");
        Palette();Press(Key.Key9);await Wait();
        Check(!Valid&&Mode==Tool.Roof&&!Stock.Sheltered(center),"An unsupported roof cannot be placed");
        Palette();Press(Key.Key8);Press(Key.R);AimAt(center+Vector2.Down);await Wait();
        Check(Mode==Tool.Door&&Valid&&Proposal.Kind==Piece.Door&&Proposal.Xz==center+Vector2.Down,
            "Door centers on the same grid edge as the floor");
        Pointer(default);await Wait();
        var door=Stock.Parts.Single(p=>p.Site.Kind==Piece.Door);
        Palette();Press(Key.Key9);AimAt(center);await Wait();
        Check(Valid&&Proposal.Xz==center&&Proposal.Kind==Piece.Roof,"The door supports its adjoining roof tile");
        Pointer(default);await Wait();
        var roof=Stock.Parts.Single(p=>p.Site.Kind==Piece.Roof);
        var extension=Stock.Place(new Site(center+Vector2.Up*2,false,Piece.Roof));
        Check(extension!=null&&Stock.Sheltered(center)&&Stock.Sheltered(center+Vector2.Up*2)&&!Stock.Sheltered(center+Vector2.Right*2),
            "Connected roof tiles extend shelter only over covered cells");
        var save=Stock.Capture();
        Check(Camp.Valid(save)&&!Camp.Valid(save with {Parts=save.Parts.Where(p=>p.Id!=door.Id).ToArray(),TimberLeft=save.TimberLeft+4}),
            "Snapshot validation rejects an unsupported roof even with balanced materials");
        Issue(ForPiece("remove",door));Issue(ForPiece("remove",roof));
        Check(Stock.Parts.Contains(door)&&Stock.Parts.Contains(roof)&&Stock.TimberLeft==save.TimberLeft,
              "Removing the only wall support or splitting off a floating roof never pays a refund");
        Press(Key.Escape);AimAt(door.Site.Xz,1);await Wait();
        Check(Focus==door&&!door.Open&&!Stock.Passable(door.Site.Xz,PlayerRadius),"A closed door blocks the walker");
        Press(Key.E);await Wait();
        Check(door.Open&&Stock.Passable(door.Site.Xz,PlayerRadius)&&!Stock.Passable(door.Site.Xz,DinoRadius),
            "E opens a human doorway that remains too narrow for Bracken");
        Input.ActionPress("walk_w");
        try{await Wait(53);}finally{Input.ActionRelease("walk_w");}
        await Wait(10);
        Check(Walker.Position.Z<6.8f&&Walker.IsOnFloor()&&Walker.Position.Y>=floor.Y+.04f,
            "The player walks onto the deck and through the open door without jumping");
        Walker.Position=Surface(door.Site.Xz,.12f);
        Issue(ForPiece("gate",door));
        Check(door.Open,"A door cannot close through a player");
        Walker.Position=Surface(new(-3,10),.04f);await Wait();
        Press(Key.Key1);
        foreach(var p in new[]{extension,roof,door,floor,foundation})Issue(ForPiece("remove",p));
        Check(Stock.Parts.Count==4&&Stock.TimberLeft==44&&Camp.Valid(Stock.Capture())&&!Stock.Sheltered(center),
            "Top-down removal releases all timber and clears shelter");
        Palette();Press(Key.Key0);AimAt(center);await Wait();
        Check(Mode==Tool.Chest&&Valid&&Proposal.Kind==Piece.Chest,"Hammer palette key 0 selects a chest on bare ground");
        Pointer(default);Press(Key.Escape);AimAt(center,.4f);await Wait();Press(Key.F);await Wait();
        Check(Hud.ChestOpen&&Hud.PackOpen&&Hud.GridItem("axe").HasArea(),"A newly built chest opens from the crosshair");
        void Move(Vector2 p,bool held=false){
            using var input=new InputEventMouseMotion{Position=p,ButtonMask=held?MouseButtonMask.Left:0};
            Hud.InventoryInput(input);
        }
        void Drag(Vector2 a,Vector2 b){
            using var down=new InputEventMouseButton{Position=a,Pressed=true,ButtonIndex=MouseButton.Left};
            using var up=new InputEventMouseButton{Position=b,ButtonIndex=MouseButton.Left};
            Move(a);Hud.InventoryInput(down);Move(a.Lerp(b,.5f),true);Move(b,true);Hud.InventoryInput(up);
        }
        Drag(Hud.GridItem("axe").GetCenter(),Hud.GridBounds(true).GetCenter());await Wait();
        Check(Have("axe")==0&&PackCount("axe")==1&&SlotItem(6)==null,"Dragging the last axe to a chest clears its local hotbar binding");
        Drag(Hud.GridItem("axe",true).GetCenter(),Hud.GridBounds().GetCenter());await Wait();
        Check(Have("axe")==1&&PackCount("axe")==0,"Dragging back takes exactly one axe");
        Hud.CloseInventory();Rebuild(417);await Wait();
        return count;
    }
}
