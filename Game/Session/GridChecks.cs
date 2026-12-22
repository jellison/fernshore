using System;
using System.Threading.Tasks;
using Godot;

public partial class FieldGuide {
    internal Vector2 TestTabCenter(bool craft)=>TabBox(craft).GetCenter();
    internal Vector2 TestPackCloseCenter=>CloseBox(true).GetCenter();
}

// A disposable coast isolates the UI from the longer, empty-handed field route.
// Drive the same logical pointer coordinates that the game receives after scaling.
public partial class Expedition {
    public async Task<int> CheckInventory(){
        if(!IsTesting)throw new InvalidOperationException("Inventory checks require a disposable coast");
        int passed=0;
        void Check(bool ok,string note){
            if(!ok)throw new InvalidOperationException(note+" | "+Notice+" | "+Hint);
            GD.Print("PASS  "+note);passed++;
        }
        async Task Wait(int ticks=2){
            while(ticks-->0)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
        }
        void Tap(Key key,bool shift=false){
            foreach(bool down in new[]{true,false}){
                using var input=new InputEventKey{Keycode=key,PhysicalKeycode=key,Pressed=down,ShiftPressed=shift};
                Input.ParseInputEvent(input);Input.FlushBufferedEvents();
            }
        }
        void Move(Vector2 point,bool dragging=false){
            using var motion=new InputEventMouseMotion{Position=point,
                ButtonMask=dragging?MouseButtonMask.Left:0};
            Hud.InventoryInput(motion);
        }
        void Button(Vector2 p,bool down,bool twice=false,bool shift=false){
            using var e=new InputEventMouseButton{Position=p,ButtonIndex=MouseButton.Left,ShiftPressed=shift,
                ButtonMask=down?MouseButtonMask.Left:0,Pressed=down,DoubleClick=twice};
            Hud.InventoryInput(e);
        }
        void ClickAt(Vector2 point){
            Move(point);Button(point,true);Button(point,false);
        }
        Vector2 Cell(string key,bool pack=false){
            var rect=Hud.GridItem(key,pack);
            if(!rect.HasArea())throw new InvalidOperationException("Missing grid cell for "+key+" in "+(pack?"pack":"inventory"));
            return rect.GetCenter();
        }
        void Drag(Vector2 from,Vector2 to,bool shift=false){
            Move(from);Button(from,true,shift:shift);
            Move(from.Lerp(to,.5f),true);Move(to,true);Button(to,false,shift:shift);
        }
        async Task Walk(string direction,int ticks){
            Input.ActionPress(direction);
            try{await Wait(ticks);}finally{Input.ActionRelease(direction);}
            await Wait(15);
        }

        Rebuild(417);await Wait(5);
        field=field with {Discoveries=new[]{"wood","stone","reed"}};
        me.Bag=new(){{"wood",3},{"stone",2},{"reed",1}};
        Tap(Key.Tab);await Wait();
        var left=Hud.GridBounds();
        Check(Hud.SatchelOpen&&!Hud.PackOpen&&!Hud.Crafting&&!IsPaused &&
              left.End.X<Hud.Size.X*.5f && left.Position.Y<Hud.Size.Y*.25f &&
              left.HasPoint(Cell("wood")),"Tab opens the live inventory in the upper left");
        double clock=Seconds;
        var start=Walker.Position;
        await Walk("walk_w",24);
        Check(Seconds>clock && Walker.Position.DistanceTo(start)>1 && Hud.SatchelOpen,
            "The player and world keep moving with inventory open");
        Move(Cell("wood"));await Wait(4);
        Check(Hud.HoverDetail==null,"Passing over an item briefly does not open a tooltip");
        await Wait(25);
        Check(Hud.HoverDetail=="wood","Lingering over a stack reveals its item details");

        Tap(Key.C);await Wait();
        Check(Hud.Crafting&&Hud.SatchelOpen&&!IsPaused&&Hud.GridItem("spear").HasArea() &&
              Hud.GridItem("axe").HasArea() && Hud.GridItem("hammer").HasArea() &&
              Hud.GridItem("hoe").HasArea() && Hud.GridItem("pipe").HasArea() && !Hud.GridItem("dart").HasArea(),
            "C switches to discovered recipes and excludes unknown plans");
        var spear=Cell("spear");
        Move(spear);await Wait(4);
        Check(Hud.HoverDetail==null,"A tab change resets the hover delay");
        await Wait(25);
        Check(Hud.HoverDetail=="spear","A stationary recipe hover reveals the requirements");
        Button(spear,true);Button(spear,false);
        Check(Have("spear")==0&&Have("wood")==3&&Have("stone")==2,"Single-clicking a recipe spends nothing");
        long before=localSeq;
        Button(spear,true,true);Button(spear,false);await Wait();
        Check(localSeq==before+1&&Have("spear")==1&&Have("reed")==0&&Have("wood")==2&&Have("stone")==1,
            "Double-clicking a recipe sends one craft and pays its cost once");
        ClickAt(Hud.TestTabCenter(false));await Wait();
        Check(!Hud.Crafting&&Hud.GridItem("wood").HasArea()&&Hud.GridItem("spear").HasArea(),
            "Clicking Inventory shows the materials and crafted spear");
        var wood=Cell("wood");var stone=Cell("stone");
        Drag(wood,stone);await Wait();
        Check(Cell("wood")==stone&&Cell("stone")==wood&&Have("wood")==2&&Have("stone")==1,
            "Dragging onto another inventory item swaps the cells without changing counts");
        ClickAt(Hud.TestTabCenter(true));await Wait();
        Check(Hud.Crafting&&Hud.GridItem("axe").HasArea()&&!Hud.GridItem("wood").HasArea(),
            "Clicking Crafting returns to the recipe grid");
        Tap(Key.Tab);await Wait();
        Check(!Hud.SatchelOpen&&!IsPaused,"Tab closes crafting without opening the pause menu");
        Tap(Key.C);await Wait();
        Check(Hud.SatchelOpen&&Hud.Crafting&&!IsPaused,"C opens crafting directly from the world");
        Tap(Key.Escape);await Wait();
        Check(!Hud.SatchelOpen&&!IsPaused,"Escape closes the overlay and leaves the game running");

        var b=herd[0];
        FinishTame(b,"Contented");b.State.Pack.Gear="saddle";
        b.Body.Position=Surface(new(-2,1.5f),.04f);b.State.Pos=new Point(b.Body.Position);
        Walker.Position=Surface(new(-2,4.5f),.04f);Walker.Velocity=Vector3.Zero;
        SetCamera(0,-.09f);await Wait(6);
        Tap(Key.F);await Wait();
        Check(Hud.PackOpen&&Hud.SatchelOpen&&!Hud.Crafting&&!IsPaused&&CargoName==b.Name &&
              Hud.GridBounds(true).Position.X>Hud.Size.X*.5f && b.State.Leader==null,
            "F opens the targeted tame on the right without issuing a follow order");
        me.Bag["harness"]=1;await Wait();
        Drag(Cell("harness"),Hud.SaddleSlot.GetCenter());await Wait();
        Check(Gear=="harness"&&Have("saddle")==1&&Have("harness")==0,
            "The single saddle slot returns the riding saddle when a harness is fitted");
        var saddleCell=Cell("saddle");
        Button(saddleCell,true,true);Button(saddleCell,false);await Wait();
        Check(Gear=="saddle"&&Have("harness")==1&&Have("saddle")==0,
            "Double-clicking a saddle swaps the same slot back");
        me.Bag.Remove("harness");await Wait();
        before=localSeq;
        foreach(bool down in new[]{true,false}){
            using var click=new InputEventMouseButton{Position=Hud.Size*.5f,Pressed=down,ButtonIndex=MouseButton.Left};
            _Input(click);
        }
        Check(localSeq==before&&!Mounted,"Clicking between the panels does not act on the world");
        var drop=Hud.GridBounds(true).GetCenter();
        Move(Cell("wood"));Button(Cell("wood"),true);Move(drop,true);
        foreach(bool down in new[]{true,false}){
            using var cancel=new InputEventMouseButton{Position=drop,ButtonIndex=MouseButton.Right,
                Pressed=down,ButtonMask=MouseButtonMask.Left|(down?MouseButtonMask.Right:0)};
            Hud.InventoryInput(cancel);
        }
        Button(drop,false);await Wait();
        Check(Hud.PackOpen&&Have("wood")==2&&PackCount("wood")==0,
            "Right-click cancels a drag even over an eligible destination");
        Drag(Cell("wood"),drop,shift:true);await Wait();
        Check(Have("wood")==1&&PackCount("wood")==1,"Shift-drag transfers one item from the stack");
        Drag(Cell("wood",true),left.GetCenter());await Wait();
        ClickAt(Hud.TestPackCloseCenter);await Wait();
        Check(Hud.SatchelOpen&&!Hud.PackOpen&&CargoId==null&&Have("wood")==2,
            "Closing the right panel releases the tame and leaves inventory open");
        Tap(Key.F);await Wait();
        Drag(Cell("wood"),Hud.GridBounds(true).GetCenter());await Wait();
        Check(Have("wood")==0&&PackCount("wood")==2,"Drag moves a stack from the player into the pack");
        Drag(Cell("wood",true),left.GetCenter());await Wait();
        Check(Have("wood")==2&&PackCount("wood")==0,"Reverse drag returns the stack to the player");
        Drag(Cell("wood"),Hud.Size*.5f);await Wait();
        Check(Have("wood")==2&&PackCount("wood")==0,"Dropping outside either grid preserves the stack");
        Move(Cell("wood"));Tap(Key.T,true);await Wait();
        Check(Have("wood")==1&&PackCount("wood")==1,"Shift and T move one item from the hovered stack");
        Move(Cell("wood"));Tap(Key.T);await Wait();
        Check(Have("wood")==0&&PackCount("wood")==2,"T merges a stack into the tame's pack");
        Move(Cell("wood",true));Tap(Key.T);await Wait();
        Check(Have("wood")==2&&PackCount("wood")==0,"T transfers the hovered pack stack back");

        var from=Cell("wood");var to=Hud.GridBounds(true).GetCenter();
        Move(from);Button(from,true);Move(Hud.Size*.5f,true);
        me.Bag["wood"]=1; // A newer server snapshot arrived during the drag.
        Move(to,true);Button(to,false);await Wait();
        Check(Have("wood")==1&&PackCount("wood")==0,"A changed stack cancels the in-flight drag");
        await Walk("walk_s",60);
        Check(!Hud.PackOpen&&b.State.Pack.Items.Count==0,"Walking out of reach closes access to the pack");
        if(Hud.SatchelOpen)Tap(Key.Tab);
        Walker.Position=Surface(new(-2,4.5f),.04f);SetCamera(0,-.09f);await Wait(6);
        Tap(Key.E);await Wait(3);
        Check(Mounted&&b.State.Rider==PlayerId,"The world accepts mount input again after closing inventory");
        Tap(Key.F);await Wait();
        Check(Hud.PackOpen&&CargoName==b.Name&&!PackBusy&&Mounted,"F accesses the current mount's inventory");
        int total=BagWeight+PackWeight;
        Move(Cell("spear"));Tap(Key.T);await Wait();
        Check(Mounted&&PackCount("spear")==1&&Have("spear")==0&&total==BagWeight+PackWeight,
            "Mounted quick transfer preserves the full riding load");
        Drag(Cell("spear",true),left.GetCenter());await Wait();
        Check(Mounted&&PackCount("spear")==0&&Have("spear")==1&&total==BagWeight+PackWeight,
            "Mounted reverse drag restores the original loadout");
        start=b.Body.Position;await Walk("walk_s",22);
        Check(Mounted&&Hud.PackOpen&&b.Body.Position.DistanceTo(start)>1,
            "The mounted player can ride with both panels open");
        Tap(Key.Escape);await Wait();
        Check(Mounted&&!Hud.SatchelOpen&&!Hud.PackOpen&&!IsPaused,"Closing inventory leaves the rider seated");
        return passed;
    }
}
