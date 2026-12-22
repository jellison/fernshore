using System;
using System.Linq;
using System.Collections.Generic;
using Godot;

// Only presentation order lives in the overlay. Every quantity, payment and
// transfer is read from the world and goes through the normal command path.
public partial class FieldGuide {
    public bool SatchelOpen {get;private set;}
    public bool Crafting {get;private set;}
    public bool PackOpen {get;private set;}
    // A chest shares the cargo grid and drag logic. Capture its kind along
    // with the selected cargo ID, so loss of reach closes the right panel.
    public bool ChestOpen {get;private set;}
    public string HoverDetail=>hoverSeconds>=.32 && held==null ? hover.Key:null;

    static readonly string[] inventoryOrder={"timber","wood","stone","reed","bloom","poppy","spear","axe","hammer","hoe","pipe","dart","harness","saddle"};
    static readonly string[] shortcuts={"spear","pipe","dart","harness","saddle","axe","hammer","hoe"};
    const int Cols=6,Step=68,CellSize=62,PanelWidth=434,Pad=16,Margin=24;
    static readonly int gridSize=Cols*((inventoryOrder.Length+Cols-1)/Cols);
    readonly string[] bag=new string[gridSize], freight=new string[gridSize];
    readonly List<string> discovered=new();
    readonly Dictionary<string,Texture2D> artItems=new();
    readonly record struct Tile(string Key,bool Pack,bool Plan);
    record Grab(Tile Source,int Count,int Destination,string CargoId,string Gear,Vector2 Origin,bool One,int Slot=-1);
    Grab held;
    Tile hover;
    double hoverSeconds;
    Vector2 cursor;
    bool aboard;
    bool Dragging=>held!=null && cursor.DistanceSquaredTo(held.Origin)>16;
    float Start(bool pack)=>pack ? Size.X-Margin-PanelWidth:Margin;
    Rect2 Local(bool pack,int x,int y,int w,int h)=>new(Start(pack)+x,Margin+y,w,h);
    Rect2 Cell(bool pack,int slot)=>Local(pack,Pad+slot%Cols*Step,102+slot/Cols*Step,CellSize,CellSize);
    // Preserve placement after dragging a stack into the last row. Recipes
    // stay compact until enough plans have been discovered to need a row.
    int GridRows(bool pack){
        if(!pack && Crafting)return Math.Max(1,(discovered.Count+Cols-1)/Cols);
        int last=Array.FindLastIndex(pack?freight:bag,key=>key!=null);
        return Math.Max(2,1+last/Cols);
    }
    int ExtraGridHeight(bool pack)=>Step*(GridRows(pack)-(!pack&&Crafting?1:2));
    public Rect2 GridBounds(bool pack=false)=>Local(pack,Pad,102,Cols*Step-6,Step*GridRows(pack)-6);
    public Rect2 GridItem(string key,bool pack=false){
        if(!SatchelOpen || pack&&!PackOpen)return default;
        int index=!pack&&Crafting ? discovered.IndexOf(key):Array.IndexOf(pack?freight:bag,key);
        return index<0?default:Cell(pack,index);
    }
    int Amount(string key,bool pack)=>pack?Game.PackCount(key):Game.Have(key);
    void LoadItemArt(){
        LoadBuildArt();
        foreach(var key in inventoryOrder)artItems[key]=GD.Load<Texture2D>("res://UI/Items/"+key+".svg");
    }
    void Arrange(string[] slots,bool pack){
        for(int i=0;i<slots.Length;i++)
            if(slots[i]!=null && Amount(slots[i],pack)==0)slots[i]=null;
        foreach(var key in inventoryOrder)
            if(Amount(key,pack)>0 && !slots.Contains(key))slots[Array.IndexOf(slots,null)]=key;
    }
    void RefreshContents(){
        Arrange(bag,false);
        if(PackOpen)Arrange(freight,true);
        discovered.Clear();
        foreach(string key in shortcuts)if(Game.Known(key))discovered.Add(key);
    }
    void CancelPointer(){hover=default;hoverSeconds=0;held=null;}
    void ChooseCrafting(bool craft){
        Crafting=craft;
        CancelPointer();
        RefreshContents();
        QueueRedraw();
    }
    void DropPack(){
        Game.ClearCargo();PackOpen=ChestOpen=false;Array.Clear(freight);CancelPointer();
    }
    public void CloseInventory(){
        if(!SatchelOpen)return;
        SatchelOpen=Crafting=false;
        DropPack();
        Input.MouseMode=Game.IsPaused?Input.MouseModeEnum.Visible:Input.MouseModeEnum.Captured;
        QueueRedraw();
    }
    public void ToggleInventory(Key key){
        if(key==Key.Tab && SatchelOpen || key==Key.F && PackOpen ||
           (key==Key.C) && Crafting){
            CloseInventory();return;
        }
        if(key==Key.F){
            if(!Game.SelectCargo()){Game.Tell("Face a nearby chest or tame to open it");return;}
            PackOpen=true;ChestOpen=Game.ChestOpen;aboard=Game.Mounted;
            Array.Clear(freight);
        }
        if(!SatchelOpen){
            SatchelOpen=true;
            Array.Clear(bag);
            Input.MouseMode=Input.MouseModeEnum.Visible;
            cursor=GetLocalMousePosition();
        }
        ChooseCrafting(key==Key.C);
    }
    Tile UnderPointer(){
        if(!SatchelOpen)return default;
        bool pack=PackOpen && GridBounds(true).HasPoint(cursor);
        if(!GridBounds(pack).HasPoint(cursor))return default;
        bool recipe=Crafting && !pack;
        int count=recipe?discovered.Count:bag.Length;
        for(int i=0;i<count;i++){
            if(!Cell(pack,i).HasPoint(cursor))continue;
            var item=recipe?discovered[i]:(pack?freight:bag)[i];
            if(item!=null)return new Tile(item,pack,recipe);
        }
        return default;
    }
    void UpdateHover(double delta){
        var next=UnderPointer();
        if(hover!=next){hoverSeconds=0;hover=next;}
        if(held==null && hover.Key!=null)hoverSeconds+=delta;
    }
    void InventoryTick(double delta){
        if(PackOpen && (aboard!=Game.Mounted || !Game.CanAccessCargo)){
            var label=ChestOpen?"Chest":"Pack";
            DropPack();
            Game.Tell(label+" closed   ·   Out of reach",1.8f);
        }
        RefreshContents();UpdateHover(delta);QueueRedraw();
    }
    public string CraftIssue(string key){
        if(Game.PlanFor(key) is not {} plan)return "Unknown recipe";
        if(Game.Mounted)return "Dismount to craft";
        if(!Game.Known(key))return "Find the materials first";
        if(plan.Product!="dart"&&Game.Have(key)>0)return "Already in your inventory";
        if(Game.Have(key)>=Cargo.MaxStack)return "Stack full";
        foreach(var (item,n) in plan.Cost){
            int available=Game.CraftCount(item);
            if(available<n)return "Missing "+(n-available)+" "+Cargo.Label(item);
        }
        return null;
    }
    void Make(string key){
        if(!Crafting || !discovered.Contains(key))return;
        var problem=CraftIssue(key);
        if(problem==null)Game.Craft(key);else Game.Tell(problem);
        RefreshContents();
    }
    string TransferIssue(bool fromCargo){
        if(ChestOpen)return fromCargo?"Inventory stack full":"No room in this chest";
        return Game.PackBusy?"Wait for the rider to dismount":Game.Gear==null?"Fit a harness or saddle first":"No room for that item";
    }
    void MoveItem(Tile source,bool one){
        if(!PackOpen||source.Plan||source.Key==null)return;
        if(!Game.CanAccessCargo){DropPack();return;}
        int n=Game.Transferable(source.Key,!source.Pack);
        if(n==0){
            Game.Tell(TransferIssue(source.Pack));
            return;
        }
        Game.TransferAmount(source.Key,!source.Pack,one?1:n);
        RefreshContents();hoverSeconds=0;
    }
    void FinishDrag(){
        if(held==null)return;
        var start=held;bool moving=Dragging;held=null;
        if(!moving)return;
        var item=start.Source;
        if(Amount(item.Key,item.Pack)!=start.Count || start.CargoId!=Game.CargoId || start.Gear!=Game.Gear ||
            PackOpen&&Amount(item.Key,!item.Pack)!=start.Destination){
            Game.Tell("Stack changed   ·   Try again");return;
        }
        int slot=BeltIndex(cursor);
        if(start.Slot>=0){
            if(slot>=0&&slot!=start.Slot&&Game.SlotItem(start.Slot)==item.Key)Game.SwapSlots(start.Slot,slot);
            return;
        }
        if(slot>=0){Assign(item,slot);return;}
        if(DropZone.HasArea()&&DropZone.HasPoint(cursor)){Drop(item,start.One);return;}
        if((item.Pack||!Crafting)&&GridBounds(item.Pack).HasPoint(cursor)){
            // Reordering has no effect on capacity or the network inventory.
            var own=item.Pack?freight:bag;
            int from=Array.IndexOf(own,item.Key);
            for(int j=0;from>=0&&j<own.Length;j++)if(Cell(item.Pack,j).HasPoint(cursor)){
                (own[from],own[j])=(own[j],own[from]);break;
            }
            return;
        }
        if(!PackOpen)return;
        if(!ChestOpen && !item.Pack && item.Key is "harness" or "saddle" && SaddleSlot.HasPoint(cursor)){
            Fit(item.Key);return;
        }
        if(item.Pack&&Crafting){Game.Tell("Switch to Inventory to drop items here");return;}
        if(GridBounds(!item.Pack).Grow(5).HasPoint(cursor)){
            MoveItem(item,start.One);
            var target=item.Pack?bag:freight;
            int from=Array.IndexOf(target,item.Key);
            for(int j=0;from>=0&&j<target.Length;j++)if(Cell(!item.Pack,j).HasPoint(cursor)&&target[j]==null){
                (target[from],target[j])=(target[j],target[from]);break;
            }
        }
    }
    public void InventoryInput(InputEvent input){
        if(!SatchelOpen)return;
        if(input is InputEventKey k && k.Pressed&&!k.Echo){
            var key=k.PhysicalKeycode==Key.None?k.Keycode:k.PhysicalKeycode;
            if(held!=null)return;
            if(key==Key.T&&PackOpen)MoveItem(UnderPointer(),k.ShiftPressed);
            else if(key==Key.X)Drop(UnderPointer(),k.ShiftPressed);
            else if(key is >=Key.Key1 and <=Key.Key8){
                int index=(int)key-(int)Key.Key1;
                if(!Crafting)Assign(UnderPointer(),index);
                else if(index<shortcuts.Length)Make(shortcuts[index]);
            }
            return;
        }
        if(input is not InputEventMouse mouse)return;
        cursor=mouse.Position;
        UpdateHover(0);
        if(mouse is not InputEventMouseButton btn)return;
        int slot=BeltIndex(cursor);
        if(btn.ButtonIndex==MouseButton.Right&&btn.Pressed){
            if(held==null&&slot>=0&&Game.SlotItem(slot)!=null)Game.BindSlot(slot,null);
            CancelPointer();return;
        }
        if(btn.ButtonIndex!=MouseButton.Left)return;
        if(!btn.Pressed){FinishDrag();return;}
        held=null;
        if(slot>=0){
            var item=Game.SlotItem(slot);
            if(item!=null)held=new Grab(new Tile(item,false,false),Game.Have(item),PackOpen?Game.PackCount(item):0,
                Game.CargoId,Game.Gear,cursor,false,slot);
            return;
        }
        if(ClickControl(btn.ShiftPressed))return;
        if(hover.Key==null)return;
        if(hover.Plan){
            if(btn.DoubleClick)Make(hover.Key);
            return;
        }
        if(btn.DoubleClick&&PackOpen&&!ChestOpen&&!hover.Pack&&hover.Key is "saddle" or "harness"){
            Fit(hover.Key);return;
        }
        held=new Grab(hover,Amount(hover.Key,hover.Pack),PackOpen?Amount(hover.Key,!hover.Pack):0,
            Game.CargoId,Game.Gear,cursor,btn.ShiftPressed);
        hoverSeconds=0;
    }
}
