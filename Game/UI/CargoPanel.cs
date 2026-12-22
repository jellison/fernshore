using Godot;
using System;

public partial class FieldGuide {
    static readonly Color pine=new("102825f7"), jade=new("345850"), coral=new("ffa581");
    Rect2 TabBox(bool craft)=>Local(false,craft?180:Pad,6,craft?150:157,48);
    Rect2 CloseBox(bool pack)=>Local(pack,PanelWidth-50,9,36,36);
    Rect2 StoreBox(bool put)=>Local(false,put?228:326,284+ExtraGridHeight(false),92,34);
    public Rect2 SaddleSlot=>Local(true,Pad,246+ExtraGridHeight(true),294,38);
    Rect2 RemoveGear=>Local(true,318,246+ExtraGridHeight(true),100,38);
    bool ShowNearby=>!Crafting&&!Game.Mounted&&Game.NearbyChestCount>0;
    int NearbyY=>(Game.AtStockpile?325:268)+ExtraGridHeight(false);
    public Rect2 NearbyBox=>Local(false,Pad,NearbyY,202,35);
    public Rect2 StashBox=>Local(false,226,NearbyY,192,35);
    public Rect2 UnloadBox=>Local(true,Pad,325+ExtraGridHeight(true),402,36);
    void Fit(string gear){
        var why=Game.GearIssue(gear);
        if(why!=null)Game.Tell(why);
        else Game.Equip(gear);
        RefreshContents();
    }
    bool ClickControl(bool shift){
        if(CloseBox(false).HasPoint(cursor)){CloseInventory();return true;}
        foreach(bool craft in new[]{false,true})if(TabBox(craft).HasPoint(cursor)){ChooseCrafting(craft);return true;}
        if(!Crafting&&Game.AtStockpile){
            foreach(bool put in new[]{false,true})if(StoreBox(put).HasPoint(cursor)){
                if((put?Game.Have("timber"):Game.Stock.TimberLeft)>0)Game.Store(put,!shift);
                return true;
            }
        }
        if(ShowNearby){
            if(StashBox.HasPoint(cursor)){Game.QuickStash();RefreshContents();return true;}
            if(NearbyBox.HasPoint(cursor)){
                if(Game.NearbyOpen)DropPack();
                else if(Game.OpenNearby()){
                    PackOpen=ChestOpen=true;aboard=false;
                    Array.Clear(freight);CancelPointer();RefreshContents();
                }
                return true;
            }
        }
        if(!PackOpen)return false;
        if(CloseBox(true).HasPoint(cursor)){DropPack();return true;}
        if(ChestOpen)return false;
        if(RemoveGear.HasPoint(cursor)){Fit(null);return true;}
        if(SaddleSlot.HasPoint(cursor)){
            Game.Tell("Drag a harness or saddle here, or double-click it in your bag");
            return true;
        }
        if(Game.UnloadReady && UnloadBox.HasPoint(cursor)){Game.Unload();return true;}
        return false;
    }

    void RightText(string text,Font face,int size,float x,float y,Color c)=>
        Ink(text,face,size,x-Width(text,face,size),y,c,false,false);
    void Plate(float x,float y,float w,float h,Color outline){
        Box(x-2,y+4,w+4,h+2,Shade(.29f),10);
        Box(x,y,w,h,outline,9);
        Inlay.Panel(this,new(x+1,y+1,w-2,h-2),pine,8,true);
    }
    void DrawItem(string key,Vector2 center,float size){
        Vector2 side=Vector2.One*size;
        var tex=artItems[key];
        var pos=(center-side*.5f).Round();
        DrawTextureRect(tex,new Rect2(pos+new Vector2(0,2),side),false,new Color(0,0,0,.33f));
        DrawTextureRect(tex,new Rect2(pos,side),false);
    }
    void ActionChip(Rect2 r,string text,bool enabled,bool active=false,string icon=null){
        var p=r.Position;
        bool hot=r.HasPoint(cursor);
        Color fill=active?jade:enabled?(hot?hoverButton:panelButton):new("192f2d");
        Box(p.X,p.Y,r.Size.X,r.Size.Y,active?mint:hot?amber:enabled?jade:rule,4);
        Box(p.X+1,p.Y+1,r.Size.X-2,r.Size.Y-2,fill,3);
        if(icon!=null)DrawItem(icon,new(p.X+21,r.GetCenter().Y),31);
        Ink(text,bold,15,r.GetCenter().X+(icon!=null?15:0),r.GetCenter().Y+5,
            active?mint:enabled?hot?amber:parchment:muted,true,false);
    }
    bool ShowUnload=>Game.Survival?Game.PackCount("timber")>0 && !Game.PackBusy:Game.UnloadReady;
    int InventoryHeight(bool pack){
        int extra=ExtraGridHeight(pack);
        if(pack)return extra+(ChestOpen?299:ShowUnload?377:325);
        if(Crafting)return extra+(PackOpen?253:209)+(Game.NearbyChestCount>0?27:0);
        return extra+(Game.AtStockpile?377:320)+(ShowNearby?43:0);
    }
    void ChestGlyph(float x,float y,Color accent){
        // Raised lid, twin bindings, brass catch.
        Box(x-16,y-12,32,24,accent,4);
        Box(x-14,y-10,28,20,night,3);
        Stroke(new(x-15,y-3),new(x+15,y-3),accent);
        foreach(int d in new[]{-1,1})Stroke(new(x+9*d,y-11),new(x+9*d,y+11),accent);
        Box(x-4,y-5,8,9,accent,1);
        DrawCircle(new(x,y-1),1.5f,night);
    }
    void PanelHeader(bool pack){
        int height=InventoryHeight(pack);
        float x=Start(pack),y=Margin;
        Plate(x,y,PanelWidth,height,new Color("709486"));
        Stroke(new(x+Pad,y+54),new(x+PanelWidth-Pad,y+54),rule,1);
        if(pack&&ChestOpen){
            ChestGlyph(x+34,y+28,amber);
            Ink(Game.CargoName??"Timber chest",title,24,x+64,y+36,parchment,false,false);
            RightText("SHARED",bold,13,x+PanelWidth-60,y+33,mint);
        }else if(pack){
            DrawTextureRect(crest,new Rect2(x+16,y+9,37,37),false);
            Ink(Game.CargoName??"Pack",title,24,x+64,y+36,parchment,false,false);
            RightText(Game.Mounted?"RIDING":Game.PackBusy?"IN USE":Game.Gear?.ToUpperInvariant()??"NO GEAR",
                bold,13,x+PanelWidth-60,y+33,amber);
        }else{
            foreach(bool craft in new[]{false,true}){
                var r=TabBox(craft);
                bool active=craft==Crafting;
                Color accent=active?amber:r.HasPoint(cursor)?parchment:muted;
                float xx=r.Position.X;
                float keyWidth=craft?24:39;
                Box(xx,y+17,keyWidth,23,active?amber:panelButton,4);
                Ink(craft?"C":"Tab",bold,14,xx+keyWidth/2,y+33,active?night:accent,true,false);
                Ink(craft?"Crafting":"Inventory",title,20,xx+keyWidth+9,y+36,accent,false,false);
                if(active)DrawRect(new Rect2(xx,y+53,r.Size.X-9,3),amber);
            }
        }
        var close=CloseBox(pack);
        var center=close.GetCenter();
        foreach(int d in new[]{-1,1}){
            var edge=new Vector2(6,6*d);
            Stroke(center-edge,center+edge,close.HasPoint(cursor)?amber:muted);
        }
    }
    void Capacity(bool pack){
        int mass=pack?Game.PackWeight:Game.BagWeight;
        int limit=pack?Game.PackCapacity(Game.Gear):Cargo.Limit;
        int load=mass+(pack&&Game.Mounted?Game.BagWeight:0);
        var c=load>limit?coral:mint;
        float x=Start(pack)+Pad,y=Margin;
        var heading=pack?(ChestOpen?"Stored weight":Game.Mounted?"Riding load":"Pack weight"):mass>limit?"Overloaded":"Carry weight";
        Ink(heading,bold,15,x,y+79,muted,false,false);
        RightText(limit>0?Cargo.Kg(load)+"  /  "+Cargo.Kg(limit):"Fit equipment to carry supplies",bold,15,x+402,y+79,c);
        DrawRect(new Rect2(x,y+88,402,4),jade);
        if(load>0&&limit>0)DrawRect(new Rect2(x,y+88,402*Math.Min(1f,(float)load/limit),4),c);
    }
    void Grid(bool pack){
        bool plan=Crafting&&!pack;
        var order=pack?freight:bag;
        bool drop=Dragging&&held.Slot<0&&!plan&&PackOpen&&held.Source.Pack!=pack&&GridBounds(pack).Grow(5).HasPoint(cursor);
        if(drop)DrawRect(GridBounds(pack).Grow(4),Game.Transferable(held.Source.Key,pack)>0?mint:coral,false,2);
        int cells=Cols*GridRows(pack);
        for(int i=0;i<cells;i++){
            string key=plan?(i<discovered.Count?discovered[i]:null):order[i];
            var r=Cell(pack,i);var p=r.Position;
            bool over=r.HasPoint(cursor)&&(key!=null||Dragging);
            bool source=Dragging&&held.Slot<0&&key!=null&&held.Source==new Tile(key,pack,plan);
            bool ready=key!=null&&plan&&CraftIssue(key)==null;
            Color line=over?amber:ready?mint:key!=null?new("50736a"):rule;
            DrawRect(r,line);
            DrawRect(r.Grow(over?-2:-1),over?new Color("425448"):key!=null?new Color("223f3c"):new Color("142e2b"));
            if(key==null)continue;
            DrawItem(key,r.GetCenter()+new Vector2(0,plan?0:-3),51);
            if(plan){
                int n=Array.IndexOf(shortcuts,key)+1;
                Box(p.X+2,p.Y+2,17,18,Shade(.9f),3);
                Ink(n.ToString(),bold,13,p.X+10,p.Y+16,parchment,true,false);
                if(ready)Diamond(r.End.X-9,r.End.Y-9,5,mint);
                else if(!over)DrawRect(r.Grow(-1),Shade(.35f));
            }else{
                int slot=pack?-1:BoundSlot(key);
                if(slot>=0){
                    Box(p.X+2,p.Y+2,17,18,amber,3);
                    Ink((slot+1).ToString(),bold,13,p.X+10,p.Y+16,night,true,false);
                }
                string count=Amount(key,pack).ToString();
                float width=Width(count,bold,15)+9;
                Box(r.End.X-width-3,r.End.Y-21,width,18,Shade(.86f),3);
                RightText(count,bold,15,r.End.X-7,r.End.Y-7,parchment);
            }
            if(source)DrawRect(r.Grow(-1),Shade(.64f));
        }
    }
    void DrawSatchel(){
        bool camp=!Crafting&&Game.AtStockpile;
        float x=Start(false)+Pad,y=Margin;
        PanelHeader(false);
        if(Crafting){
            int ready=0;
            foreach(var key in discovered)if(CraftIssue(key)==null)ready++;
            int nearby=Game.NearbyChestCount;
            Ink("Known recipes",bold,15,x,y+82,muted,false,false);
            RightText(Game.Mounted?"Dismount to craft":ready+" ready  /  "+discovered.Count+" known",bold,15,x+402,y+82,mint);
            Grid(false);
            y+=ExtraGridHeight(false);
            Ink(discovered.Count==0?"Gather materials to discover your first recipe.":"Double-click to craft    ·    Hover for requirements",
                body,16,x,y+191,parchment,false,false);
            if(nearby>0){
                string source=nearby==1?"1 chest":nearby+" chests";
                Ink("Supplies from your bag and "+source+" within "+Game.StorageReach+" m",bold,15,x,y+218,mint,false,false);
            }
            return;
        }
        Capacity(false);Grid(false);
        y+=ExtraGridHeight(false);
        bool stock=camp&&(StoreBox(true).HasPoint(cursor)||StoreBox(false).HasPoint(cursor));
        string tip=stock?"Click for all timber    ·    Shift-click for one":
            PackOpen?"Drag or T to transfer    ·    Shift + T for one":
            Game.BagWeight==0?"Gather supplies with E to fill your inventory.":
            "Drag gear to the hotbar    ·    F   Chest or tame";
        if(ShowNearby){
            ActionChip(NearbyBox,"Nearby chests  ·  "+Game.NearbyChestCount,true,Game.NearbyOpen);
            ActionChip(StashBox,"Quick stash",true);
            if(StashBox.HasPoint(cursor))tip="Matching materials only   ·   Keeps hotbar items";
            if(NearbyBox.HasPoint(cursor))tip="Browse shared chests within "+Game.StorageReach+" m of you";
        }
        Ink(tip,body,16,x,y+259,parchment,false,false);
        if(!camp)return;
        Stroke(new(x,y+270),new(x+402,y+270),rule,1);
        DrawItem("timber",new(x+16,y+301),34);
        Ink("Camp stockpile",bold,15,x+42,y+298,parchment,false,false);
        Ink(Game.Stock.TimberLeft+" timber",body,14,x+42,y+315,mint,false,false);
        ActionChip(StoreBox(true),"Store",Game.Have("timber")>0);
        ActionChip(StoreBox(false),"Take",Game.Stock.TimberLeft>0);
    }
    void DrawPack(){
        PanelHeader(true);
        Capacity(true);Grid(true);
        int y=Margin+ExtraGridHeight(true);
        if(ChestOpen){
            float x=Start(true)+Pad;
            Ink(Game.NearbyOpen?"Shared storage":"Crafting and building",bold,16,x,y+258,mint,false,false);
            RightText("Within "+Game.StorageReach+" m",bold,15,x+402,y+258,mint);
            Ink(Game.NearbyOpen?"T moves a stack   ·   Shift + T moves one item":Game.PackWeight>0?"Empty this chest before dismantling it.":"Drag supplies here or press T over a stack.",
                body,15,x,y+282,parchment,false,false);
            return;
        }
        string gear=Game.Gear;
        int mass=Game.BagWeight+Game.PackWeight,limit=Game.PackCapacity("saddle");
        string tip=Game.PackBusy?"Another player is riding this tame.":
            Game.Mounted?"Riding load includes your inventory.":
            gear==null?"Fit a harness for cargo or a saddle to ride.":
            gear=="harness"?"Harness fitted    ·    Lead with J":
            "Riding load with gear    "+Cargo.Kg(mass)+" / "+Cargo.Kg(limit);
        string label=gear==null?"Saddle slot   ·   Empty":"Saddle slot   ·   "+Cargo.Label(gear);
        ActionChip(SaddleSlot,label,true,gear!=null,gear);
        ActionChip(RemoveGear,"Remove",Game.GearIssue(null)==null);
        if(SaddleSlot.HasPoint(cursor)||Dragging||gear==null)
            tip="Drag gear here or double-click it in your bag.";
        if(RemoveGear.HasPoint(cursor))tip=Game.GearIssue(null)??"Return gear to inventory";
        Ink(tip,body,16,Start(true)+Pad,y+309,!Game.Mounted&&gear=="saddle"&&mass>limit?coral:parchment,false,false);
        if(ShowUnload){
            string problem=Game.UnloadHint;
            string destination=Game.Survival?" to nearby storage":" to camp";
            ActionChip(UnloadBox,problem??"Unload "+Game.PackCount("timber")+" timber"+destination,problem==null);
        }
    }
    void DrawInventory(){
        DrawSatchel();
        if(PackOpen)DrawPack();
        DrawDropZone();
        DrawBelt();
        if(Dragging)DrawDrag();
        else if(HoverDetail!=null)DrawDetails(hover);
    }
}
