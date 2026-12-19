using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class Expedition {
    // Provision a tool for isolated geometry and command regression fixtures.
    public void FixtureEquip(string key,int slot=7){
        if(!IsTesting || IsGuest || Hosting || Dedicated || key is not ("hammer" or "hoe"))
            throw new InvalidOperationException("Tool fixtures are only available in offline tests");
        me.Bag.TryAdd(key,1);
        BindSlot(slot,key);
        if(me.Held!=key)SelectSlot(slot);
    }
    public async Task<int> CheckFieldTools(){
        if(!IsTesting)throw new InvalidOperationException();
        int checks=0;
        string dir=OS.GetEnvironment("FERNSHORE_TOOL_SHOTS");
        bool pictures=!string.IsNullOrEmpty(dir)&&DisplayServer.GetName()!="headless";
        void Check(bool condition,string message){
            if(!condition)throw new InvalidOperationException($"{message} | mode {Mode}, selected {ActiveSlot}, holding {HeldItem} | {Hint} | {Notice}");
            checks++;GD.Print("PASS  "+message);
        }
        async Task Shot(string name){
            if(!pictures)return;
            System.IO.Directory.CreateDirectory(dir);
            RenderingServer.RenderLoopEnabled=true;
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            using var picture=GetViewport().GetTexture().GetImage();
            if(picture.SavePng(System.IO.Path.Combine(dir,name+".png"))!=Error.Ok)throw new System.IO.IOException(name);
            RenderingServer.RenderLoopEnabled=false;
        }
        void Button(MouseButton button,bool pressed){
            using var ev=new InputEventMouseButton{ButtonIndex=button,Pressed=pressed};
            _Input(ev);
        }
        void Wheel(MouseButton button){Button(button,true);Button(button,false);}
        if(pictures)RenderingServer.RenderLoopEnabled=false;
        try{
            Rebuild(11209,true,"Aspen Vale");SetPause(false);ShowHud=true;await Step(8);
            var home=Land.Landing;
            for(int i=0;i<8;i++)Tap((Key)((int)Key.Key1+i));
            Tap(Key.B);Click(MouseButton.Right);Wheel(MouseButton.WheelDown);
            Check(Mode==Tool.Explore&&ActiveSlot<0&&System.Array.TrueForAll(me.Belt,s=>s==null)&&!Hud.BuildOpen,
                "All eight slots are blank. Empty keys, wheel, right click and B cannot build");
            await Shot("Empty");
            // Gather both raw materials in the generated clearing via the normal controls.
            foreach(string kind in new[]{"wood","stone"}){
                var patch=field.Spots.Where(p=>p.Kind==kind).MinBy(p=>Xz(p).DistanceTo(home));
                await AimAt(Surface(Xz(patch),.23f));
                Tap(Key.E);await Step(3);
            }
            Check(Have("wood")==2&&Have("stone")==2&&Known("hammer")&&Known("hoe"),
                "Starter driftwood and flint reveal both plans");
            SetCamera(.06f,-.065f);
            Tap(Key.C);await Step(3);Notice="";
            await Shot("Recipes");
            Tap(Key.Key7);Tap(Key.Key8);Tap(Key.Tab);await Step(2);
            Check(Have("hammer")==1&&Have("hoe")==1&&Have("wood")==0&&Have("stone")==0&&
                BagWeight==20&&ActiveSlot==-1&&Array.TrueForAll(me.Belt,s=>s==null),"Crafting spends one of each material per tool and leaves the hotbar alone");
            var ground=home+Vector2.Up*6;
            long before=Revision;var level=new Operation("level",X:ground.X,Z:ground.Y);
            Check(Execute(me,level,out _)!=null&&Revision==before,"A hoe in the bag cannot change terrain");
            await WieldFromBag("hoe",Key.Key2);await WieldFromBag("hammer",Key.Key1);
            Check(ActiveSlot==0&&Mode==Tool.Explore&&SlotItem(1)=="hoe","Slot one holds the hammer, slot two holds the hoe");
            Tap(Key.B);await Step(17);
            Check(!Hud.BuildOpen&&Execute(me,level,out _)!=null,"A held hammer cannot level and B stays inactive");
            Notice="";await Shot("Hammer");
            Click(MouseButton.Right);await Step(2);
            Check(Hud.BuildOpen&&Hud.BuildCell(Tool.Chest).HasArea()&&!Hud.BuildCell(Tool.Level).HasArea(),"Right click with the hammer presents pieces and salvage without leveling");
            await Shot("Build");
            Tap(Key.Key2);Check(Hud.BuildOpen&&HeldItem=="hammer","The old leveling shortcut is unavailable in the hammer palette");
            Tap(Key.Key4);await Step(2);Tap(Key.R);Tap(Key.G);await Step(3);
            Check(!Hud.BuildOpen&&Mode==Tool.Gate&&Wide&&Proposal.Turned&&Proposal.Kind==Piece.StockGate&&ActiveSlot==0,
                "Rotate and choose gate width without switching hotbar tools");
            Click(MouseButton.Right);Tap(Key.Key5);await Step(2);
            Check(Mode==Tool.Salvage&&HeldItem=="hammer","A second right click changes the active hammer action");
            Click(MouseButton.Right);Tap(Key.Q);await Step(3);
            Check(!Hud.BuildOpen&&Mode==Tool.Explore&&ActiveSlot==-1&&SlotItem(0)=="hammer"&&!Valid,"Q closes the hammer palette and stows without clearing its binding");
            Click(MouseButton.Right);Tap(Key.Key5);await Step(2);
            Check(ActiveSlot==-1&&Mode==Tool.Explore&&!Hud.BuildOpen,"An unassigned former salvage key stays empty");
            Wheel(MouseButton.WheelUp);await AimAt(Surface(ground));await Step(18);
            Check(ActiveSlot==1&&Mode==Tool.Level&&Valid&&marker.Visible,"Reverse scrolling skips empty slots and equips the hoe directly");
            Notice="";await Shot("Hoe");
            Button(MouseButton.Left,true);await Step(3);
            var start=heldHeight;
            await AimAt(Surface(ground+Vector2.Right*2));await Step(10);
            Check(start!=null&&start==heldHeight&&Revision>=before+2&&Land.CaptureEdits().Count>0,"Dragging with the hoe carries the first sampled height into later strokes");
            Tap(Key.Q);long final=Revision;await Step(15);Button(MouseButton.Left,false);
            Check(ActiveSlot<0&&Mode==Tool.Explore&&!marker.Visible&&heldHeight==null&&final==Revision,"Stowing mid-drag stops terrain edits until another deliberate click");
            Tap(Key.Key2);await Step(2);
            var saved=RecordFormat.Decode<DiskWorld>(RecordFormat.Encode(DiskImage()));
            Rebuild(11209,true,"Aspen Vale");LoadDisk(saved);await Step(4);
            Check(Mode==Tool.Level&&HeldItem=="hoe"&&SlotItem(0)=="hammer"&&SlotItem(1)=="hoe"&&Revision==final,
                "Reload restores both bindings, selected hoe and terrain edits");
            Tap(Key.Key1);Click(MouseButton.Right);Tap(Key.Key3);await Step(3);
            Check(Mode==Tool.Wall&&HeldItem=="hammer","An assigned tool retains its slot while previewing a wall");
            Tap(Key.Tab);
            using(var move=new InputEventMouseMotion{Position=Hud.GridItem("hammer").GetCenter()})Hud.InventoryInput(move);
            Tap(Key.X);Tap(Key.Tab);await Step(3);
            Check(Mode==Tool.Explore&&SlotItem(0)==null&&!Hud.BuildOpen&&HeldItem==null&&Have("hammer")==0&&ghost?.Visible!=true,
                "Dropping the selected hammer cancels construction and leaves its slot empty");
            Rebuild(417);SetPause(false);await Step(6);
            var part=ForPiece("refit",Starter);
            Check(Execute(me,part,out _)!=null&&Execute(me,ForPiece("remove",Starter),out _)!=null&&Stock.TimberLeft==44,
                "An unarmed character cannot refit or dismantle a gate");
            FixtureEquip("hoe",0);
            Check(Execute(me,part,out _)!=null&&Execute(me,new Operation("place",X:-1,Z:3,Kind:Piece.Wall),out _)!=null&&Stock.TimberLeft==44,
                "The hoe grants no construction or refit privileges");
            Tap(Key.Q);await Step(2);
            Check(!Following&&ActiveSlot<0&&SlotItem(0)=="hoe","Q has no follow side effect");
            Tap(Key.J);await Step(2);bool followed=Following;
            Tap(Key.J);await Step(2);
            Check(followed&&!Following,"J asks Bracken to follow and then wait");
            return checks;
        }finally{if(pictures)RenderingServer.RenderLoopEnabled=true;}
    }
}
