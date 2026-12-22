using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class Expedition {
    // Exercise the live pointer handlers. Camera and supplies are staged only
    // here. FieldProbe earns the same equipment from a fresh character.
    void StagePipe(){
        if(!IsTesting)throw new InvalidOperationException();
        Rebuild(417);SetPause(false);
        var b=herd[0];
        me.Bag=new(){{"pipe",1},{"dart",3},{"bloom",4},{"axe",1},{"spear",1},{"stone",5},{"reed",2},{"wood",3}};
        field=field with {Discoveries=CoastKit.Materials.Keys.ToArray()};
        Walker.Position=Surface(b.Pos+new Vector2(.65f,8.6f),.035f);
        Walker.Velocity=Vector3.Zero;
        var dir=b.Body.Position+Vector3.Up*1.39f-Walker.Position-Vector3.Up*1.65f;
        SetCamera(Face(Flat(dir)),Mathf.Atan2(dir.Y,Flat(dir).Length()));
    }
    public void PipeFrame(bool inventory){
        StagePipe();
        BindSlot(6,"pipe");BindSlot(7,"axe");SelectSlot(6);Notice="";
        if(inventory){Hud.ToggleInventory(Key.Tab);return;}
        aimHeld=true;
    }
    public async Task<int> CheckBelt(){
        int checks=0;
        async Task Wait(int ticks=2){while(ticks-->0)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}
        void Check(bool ok,string msg){
            if(!ok)throw new InvalidOperationException(msg+" | "+Hint+" | "+Notice);
            checks++;GD.Print("PASS  "+msg);
        }
        void Keypress(Key k,bool shift=false){
            using var press=new InputEventKey{PhysicalKeycode=k,Keycode=k,ShiftPressed=shift,Pressed=true};
            _Input(press);
        }
        void Point(Vector2 p){
            using var ev=new InputEventMouseMotion{Position=p};Hud.InventoryInput(ev);
        }
        void Mouse(Vector2 p,bool down,bool right=false){
            using var ev=new InputEventMouseButton{Position=p,ButtonIndex=right?MouseButton.Right:MouseButton.Left,Pressed=down};
            _Input(ev);
        }
        void Drag(Vector2 a,Vector2 b){
            Point(a);Mouse(a,true);Point(a.Lerp(b,.6f));Point(b);Mouse(b,false);
        }
        void Fire(){Mouse(default,true);Mouse(default,false);}
        Vector2 Cell(string key)=>Hud.GridItem(key).GetCenter();
        Vector2 Slot(int index)=>Hud.HotSlot(index).GetCenter();
        StagePipe();await Wait(6);
        var a=herd[0].State;
        Keypress(Key.T);
        Issue(new Operation("dart",a.Id,AimYaw:yaw,AimPitch:pitch));
        Check(Have("dart")==3&&a.Mood!="resting","T and a direct unequipped request cannot fire a carried pipe");
        Keypress(Key.Tab);await Wait();
        int weight=BagWeight;
        Drag(Cell("pipe"),Slot(6));
        Check(SlotItem(6)=="pipe"&&HeldItem==null&&Have("pipe")==1&&BagWeight==weight,
            "Dragging onto slot 7 binds the pipe without activating or moving it");
        Point(Cell("axe"));Keypress(Key.Key8);
        Drag(Slot(7),Slot(6));
        Check(SlotItem(6)=="axe"&&SlotItem(7)=="pipe","Hover plus number assigns gear and slot dragging swaps tools");
        Drag(Slot(7),Slot(6));Drag(Cell("axe"),Slot(2));Mouse(Slot(2),true,true);
        Check(SlotItem(2)==null&&SlotItem(7)==null&&Have("axe")==1,"Right-click clears a slot without discarding the tool");
        Point(Cell("wood"));Keypress(Key.Key7);
        Check(SlotItem(6)=="pipe","A material cannot replace a usable item");
        Keypress(Key.Tab);Keypress(Key.Key3);
        Check(Mode==Tool.Explore && ActiveSlot==-1 && HeldItem==null && !Hud.BuildOpen,"A cleared slot stays empty and cannot start a wall");
        Keypress(Key.Key7);await Wait(3);Keypress(Key.T);
        Check(HeldItem=="pipe"&&ActiveSlot==6&&ShotReady&&Have("dart")==3,
            "Selecting the pipe readies a clear shot and T still does nothing");
        Mouse(default,true,true);await Wait(12);
        Check(Aiming&&Camera.Fov<53,"Holding right mouse focuses the pipe");
        var back=RecordFormat.Decode<DiskWorld>(RecordFormat.Encode(DiskImage()));
        Check(RecordFormat.Valid(back.State)&&back.State.Frame.Users[0].Belt[6]=="pipe"&&back.State.Frame.Users[0].Selected==6,
            "World snapshot keeps bindings, equipment and quantities");
        var f=back.State.Frame;
        Check(!RecordFormat.Valid(f with {Users=new[]{f.Users[0] with {Selected=19}}}),"A corrupt slot index cannot load");
        Mouse(default,false,true);
        var original=yaw;var level=pitch;
        SetCamera(yaw,.95f);await Wait(2);
        Check(!ShotReady&&!Aiming,"Looking over the animal loses the shot");
        Fire();Fire();
        Check(Have("dart")==2&&a.Mood!="resting","Aimed miss spends one dart, rapid repeat is blocked");
        await Wait(46);SetCamera(original,level);await Wait();Fire();await Wait();
        Check(Have("dart")==1&&a.Mood=="resting","Aimed left click sedates the target once");
        Keypress(Key.Tab);await Wait();Point(Cell("wood"));Keypress(Key.X,true);
        Check(Have("wood")==2&&Danger.Caches.Single().Items["wood"]==1,"Shift-X drops one hovered item");
        Drag(Cell("stone"),Hud.DropZone.GetCenter());
        Check(Have("stone")==0&&Danger.Caches.Any(c=>c.Items.ContainsKey("stone")),"Drag to the drop area places the entire stack on the ground");
        Point(Cell("pipe"));Keypress(Key.X);await Wait(2);
        Check(HeldItem==null&&SlotItem(6)==null&&Have("pipe")==0&&Have("dart")==1,
            "Dropping an equipped pipe clears the slot and keeps remaining ammunition");
        Keypress(Key.Tab);await Wait(45);Keypress(Key.Key7);
        Issue(new Operation("dart",a.Id,AimYaw:yaw,AimPitch:pitch,Slot:6));
        Check(Have("dart")==1&&RecordFormat.Valid(CaptureFrame()),"A dropped pipe cannot fire and the remaining save is valid");
        StagePipe();await Wait(5);
        var b=herd[0];BindSlot(6,"pipe");SelectSlot(6);Keypress(Key.V);
        // Offset the shoulder camera to bring the centered point of aim
        // back onto the animal, independent of the original first-person ray.
        float y=yaw+Mathf.Asin(.91f/Flat(b.Body.Position-Walker.Position).Length());
        SetCamera(y,pitch);await Wait(6);
        Check(shoulder&&ShotReady&&traveler.Visible&&!handGear.Visible,"Third person aims over the shoulder with the first-person model hidden");
        Fire();await Wait(3);
        Check(b.State.Mood=="resting"&&Have("dart")==2,"The authority traces the shoulder ray to the same animal");
        var saved=DiskImage();
        Rebuild(417);LoadDisk(saved);await Wait(4);
        Check(HeldItem=="pipe"&&me.Selected==6&&Have("dart")==2,"Reload restores the equipped pipe and two remaining darts");
        Keypress(Key.Key7);
        Check(HeldItem==null&&SlotItem(6)=="pipe","Pressing an item key twice holsters it while keeping its slot");
        return checks;
    }
}
