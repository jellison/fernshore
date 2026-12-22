using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

public partial class Expedition
{
    public async Task<int> CheckChests(){
        if(!IsTesting)throw new InvalidOperationException("Use a disposable coast");
        int passed=0;
        void Check(bool ok,string label){
            if(!ok)throw new InvalidOperationException(label+" | "+Hint+" | "+Notice);
            GD.Print("PASS  "+label);passed++;
        }
        async Task Wait(int ticks=3){
            while(ticks-->0)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
        }
        void Press(Key key,bool shift=false){
            foreach(bool down in new[]{true,false}){
                using var e=new InputEventKey{Keycode=key,PhysicalKeycode=key,Pressed=down,ShiftPressed=shift};
                Input.ParseInputEvent(e);Input.FlushBufferedEvents();
            }
        }
        void ClickButton(Rect2 rect){
            foreach(bool down in new[]{true,false}){
                using var click=new InputEventMouseButton{Position=rect.GetCenter(),ButtonIndex=MouseButton.Left,Pressed=down};
                Hud.InventoryInput(click);
            }
        }
        void PointAtItem(string key,bool chest=false){
            var cell=Hud.GridItem(key,chest);
            if(!cell.HasArea())throw new InvalidOperationException("Missing inventory tile "+key);
            using var e=new InputEventMouseMotion{Position=cell.GetCenter()};
            Hud.InventoryInput(e);
        }

        Rebuild(417);SetPause(false);await Wait(5);
        var site=Stock.Snap(new Vector2(-3,6),false,Piece.Chest);
        var start=Stock.TimberLeft;
        FixtureEquip("hammer");
        Issue(new Operation("place",X:site.Xz.X,Z:site.Xz.Y,Kind:site.Kind));
        var chest=Stock.Parts.Find(s=>s.Site.Kind==Piece.Chest);
        Check(chest!=null && Stock.TimberLeft==start-site.Cost && NearbyChestCount==1,
            "Placing a chest debits its timber once and adds it to local supplies");
        string id=chest.Id;
        field=field with {Discoveries=CoastKit.Materials.Keys.ToArray()};
        Press(Key.Q);
        me.Bag=new(){{"hammer",1},{"reed",2},{"wood",2},{"spear",1},{"timber",751}};
        Walker.Position=Surface(site.Xz+Vector2.Down*2.6f,.04f);Walker.Velocity=Vector3.Zero;
        var aim=chest.Body.Position+Vector3.Up*.42f-Walker.Position-Vector3.Up*1.65f;
        SetCamera(Face(Flat(aim)),Mathf.Atan2(aim.Y,Flat(aim).Length()));await Wait(5);
        Press(Key.F);await Wait();
        Check(Hud.PackOpen && ChestOpen && CargoId==id && CanAccessCargo && Gear==null,
            "F opens the aimed chest alongside the satchel without equipment");
        Check(Transferable("timber",true)==750 && PackCapacity(null)==3000,
            "Chest capacity allows 750 timber for a 300 kg load");
        TransferAmount("timber",true,751);
        Check(PackWeight==0 && Have("timber")==751,"Excess chest weight rejects the entire request");
        PointAtItem("timber");Press(Key.T);await Wait();
        Check(PackWeight==ChestCapacity && Have("timber")==1,
            "Quick transfer fills the available weight without losing the remainder");
        PointAtItem("timber",true);Press(Key.T);await Wait();
        Check(PackWeight==0 && Have("timber")==751,"Reverse quick transfer restores the carried stack");
        PointAtItem("reed");Press(Key.T,true);
        PointAtItem("wood");Press(Key.T,true);
        PointAtItem("spear");Press(Key.T);await Wait();
        Check(PackCount("wood")==1 && PackCount("reed")==1 && PackCount("spear")==1 &&
            CraftCount("reed")==2 && Have("spear")==0,"Shift-T splits stacks and crafting sees a stored tool");
        SelectSlot(7);
        var revision=Revision;
        Issue(new Operation("transfer",id,Item:"reed",Count:1,Expected:"chest|1|2"));
        Issue(ForPiece("remove",chest));
        Check(Revision==revision && Have("reed")==1 && Stock.Parts.Contains(chest) && PackCount("reed")==1,
            "A stale stack and dismantling a nonempty chest both leave cargo intact");
        SetTool(Tool.Explore);
        Press(Key.C);await Wait();
        Press(Key.Key2);await Wait();
        Check(Have("pipe")==1 && Have("wood")==0 && PackCount("wood")==1 &&
            CraftCount("reed")==0 && PackCount("spear")==1 && Revision==revision+1,
            "Crafting spends carried items first, draws the shortfall and leaves the stored spear");
        Craft("axe");
        Check(Have("axe")==0 && PackCount("wood")==1 && Revision==revision+1,
            "An unavailable recipe keeps all other ingredients");
        Press(Key.Tab);await Wait();
        Press(Key.E);await Wait();
        Check(Hud.PackOpen && ChestOpen && CargoId==id,"E reopens the same chest");
        var save=RecordFormat.Decode<DiskWorld>(RecordFormat.Encode(DiskImage()));
        Check(RecordFormat.Valid(save.State) && !ValidChest(new(){{"timber",751}}) &&
            !ValidChest(new(){{"wood",-1}}) && !ValidChest(new(){{"unknown",1}}),
            "Chest validation accepts the save and rejects excess weight, negative stacks and unknown items");
        Rebuild(417);LoadDisk(save);await Wait(5);
        chest=FindChest(id);
        Check(chest!=null && chest.Items["wood"]==1 && chest.Items["spear"]==1 && Have("pipe")==1 &&
            CraftCount("wood")==1,"Reload preserves chest identity, ingredients and the crafted tool");
        Press(Key.F);await Wait();
        Check(ChestOpen && CargoId==id,"Restored chest remains selectable");
        PointAtItem("wood",true);Press(Key.X);await Wait();
        Check(PackCount("wood")==0 && Danger.Caches.Any(c=>c.Loose && c.Items.ContainsKey("wood")),
            "X drops from the chest into a recoverable pouch");
        var takeSpear=new Operation("transfer",id,Item:"spear",Count:1,Expected:"chest|0|1");
        Walker.Position=Surface(site.Xz+Vector2.Down*18,.04f);Walker.Velocity=Vector3.Zero;await Wait(5);
        Issue(takeSpear);
        Check(!Hud.PackOpen && NearbyChestCount==0 && CraftCount("spear")==0 && chest.Items["spear"]==1,
            "Leaving range closes the chest and blocks distant transfers and crafting");
        Hud.CloseInventory();
        Walker.Position=Surface(site.Xz+Vector2.Down*2.6f,.04f);Walker.Velocity=Vector3.Zero;await Wait();
        Issue(takeSpear);Press(Key.Key8);
        Issue(ForPiece("remove",chest));
        Issue(ForPiece("remove",chest));
        Check(FindChest(id)==null && Have("spear")==1 && Stock.TimberLeft==start && Camp.Valid(Stock.Capture()),
            "An emptied chest refunds exactly once and preserves its recovered contents");
        // The player lies within 16 m of two chests, outside a third
        // and beyond the camp stockpile. Use the same tested lane as P3.
        Rebuild(417);await Wait();
        Walker.Position=Surface(new(-1,-10),.04f);
        field=field with {Discoveries=CoastKit.Materials.Keys.ToArray()};
        FixtureEquip("hammer");
        Segment AddChest(int x,int z){
            Issue(new Operation("place",X:x,Z:z,Kind:Piece.Chest));
            return Stock.Parts.Find(p=>p.Site.Kind==Piece.Chest && p.Site.Xz==new Vector2(x,z))
                ?? throw new InvalidOperationException($"Could not place chest at {x},{z} | {Notice}");
        }
        var first=AddChest(-1,-6);
        var second=AddChest(-5,-6);
        var third=AddChest(-1,-2);
        first.Items["reed"]=1;second.Items["reed"]=3;
        third.Items["wood"]=third.Items["stone"]=1;
        Walker.Position=Surface(new(-1,-18.1f),.04f);
        Craft("axe");
        Check(NearbyChestCount==2 && CraftCount("wood")==0 && Have("axe")==0 && third.Items["wood"]==1,
            "A chest beyond 16 m cannot supply a recipe");
        Walker.Position=Surface(new(-1,-18),.04f);
        Check(NearbyChestCount==3 && CraftCount("wood")==1,"A chest exactly 16 m away counts for crafting");
        Craft("axe");Craft("harness");
        Check(Have("axe")==1 && Have("harness")==1 && first.Items.Count==0 &&
            second.Items["reed"]==1 && third.Items.Count==0,
            "Crafting uses the closest chest first and splits the cost across stores");
        Walker.Position=Surface(new(-1,-18.1f),.04f);
        first.Items["timber"]=1;second.Items["timber"]=2;third.Items["timber"]=8;
        me.Bag["timber"]=1;
        var distant=new Site(new(-1,-15),false,Piece.Wall);
        int stack=Stock.TimberLeft;
        Check(!Camp.InRange(distant) && BuildBudget(me,distant)==4,
            "Remote construction counts two nearby chests and the satchel, excluding the third chest and camp");
        Issue(new Operation("place",X:-1,Z:-15,Kind:Piece.Wall));
        var wall=Stock.Parts.Find(p=>p.Site==distant);
        Check(wall!=null && Stock.TimberLeft==stack && first.Items.Count==0 &&
            !second.Items.ContainsKey("timber") && third.Items["timber"]==8 && Have("timber")==0,
            "A remote wall combines timber from both chests and the satchel");
        Issue(ForPiece("remove",wall));Issue(ForPiece("remove",wall));
        Check(first.Items["timber"]==4 && Stock.TimberLeft==stack && Camp.Valid(Stock.Capture()),
            "A remote refund goes to the nearest surviving chest once");
        Walker.Position=Surface(new(-1,-10),.04f);
        Stock.Exchange(1-stack);me.Bag["timber"]=4;
        Issue(new Operation("place",X:-1,Z:-9,Kind:Piece.Wall));
        Check(Stock.TimberLeft==0 && first.Items["timber"]==1 && Have("timber")==4 && Camp.Valid(Stock.Capture()),
            "Building at camp draws from the stockpile, then the nearest chest before carried timber");
        // A nearby pack must neither attract a stash nor increase the combined count.
        Dino.Position=Surface(new(1,-10),.04f);
        brackenPack.Items["timber"]=1;
        first.Items["timber"]=747;second.Items["timber"]=3;
        first.Items["spear"]=1;third.Items["bloom"]=1;
        me.Bag["stone"]=3;me.Bag["reed"]=2;me.Bag["spear"]=1;me.Bag["bloom"]=2;
        BindSlot(2,"bloom");
        Press(Key.Tab);await Wait();
        ClickButton(Hud.NearbyBox);await Wait();
        Check(NearbyOpen&&Hud.PackOpen&&PackCount("timber")==758&&PackCapacity(null)==9000,
            "Nearby chests combine three inventories without the saddle");
        ClickButton(Hud.StashBox);await Wait();
        Check(Have("timber")==0&&Have("reed")==0&&Have("stone")==3&&Have("spear")==1&&Have("bloom")==2&&
            first.Items["timber"]==747&&second.Items["timber"]==7&&second.Items["reed"]==3&&brackenPack.Items["timber"]==1,
            "Quick stash skips full stacks, unmatched materials, hotbar supplies, gear and saddle cargo");
        PointAtItem("timber",true);Press(Key.T,true);await Wait();
        Check(Have("timber")==1&&first.Items["timber"]==746,"Shift-T takes one from the nearest chest");
        var stale=new Operation("nearby",Item:"timber",Count:1,Expected:"0|762");
        Issue(stale);
        Check(Have("timber")==1&&PackCount("timber")==761,"An outdated nearby transfer cannot spend the stack again");
        PointAtItem("timber",true);Press(Key.T);await Wait();
        Check(Have("timber")==762&&PackCount("timber")==0&&brackenPack.Items["timber"]==1,
            "T retrieves a whole material stack across nearby chests");
        PointAtItem("stone");Press(Key.T);await Wait();
        Check(Have("stone")==0&&first.Items["stone"]==3,"A manual deposit can start a new stack");
        Walker.Position=Surface(new(-1,-24),.04f);await Wait();
        Check(!Hud.PackOpen&&!NearbyOpen&&NearbyChestCount==0,"Leaving chest range closes combined storage");
        Hud.CloseInventory();
        Rebuild(417);await Wait();
        return passed;
    }
}
