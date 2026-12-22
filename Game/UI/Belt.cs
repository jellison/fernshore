using Godot;

public partial class FieldGuide {
    const int BeltSize=8;
    public Rect2 HotSlot(int i)=>new(cx+68*(i-3.5f)-30,Size.Y-97,60,60);
    public Rect2 DropZone=>!Crafting||PackOpen ? Local(false,Pad,InventoryHeight(false)-52,402,36):default;

    int BeltIndex(Vector2 at){
        for(int i=0;i<BeltSize;i++)if(HotSlot(i).HasPoint(at))return i;
        return -1;
    }
    int BoundSlot(string key){
        for(int i=0;i<BeltSize;i++)if(Game.SlotItem(i)==key)return i;
        return -1;
    }
    void Assign(Tile item,int slot){
        if(item.Key==null||item.Plan)return;
        if(item.Pack)Game.Tell("Transfer it to your inventory first");
        else if(!Expedition.CanBind(item.Key))
            Game.Tell(item.Key=="dart"?"Assign the reed pipe   ·   Darts load automatically":"That item is a crafting material");
        else Game.BindSlot(slot,item.Key);
    }
    void Drop(Tile item,bool one){
        if(item.Key==null||item.Plan)return;
        if(Game.Mounted){Game.Tell("Dismount to drop items");return;}
        if(item.Pack&&Game.NearbyOpen){Game.Tell("Take it into your bag before dropping it");return;}
        if(item.Pack&&!Game.CanAccessCargo){DropPack();return;}
        Game.DropItem(item.Key,!item.Pack,!one);
        RefreshContents();hoverSeconds=0;
    }
    void DrawDropZone(){
        var r=DropZone;
        if(!r.HasArea())return;
        bool dragging=Dragging&&held.Slot<0;
        bool hot=dragging&&r.HasPoint(cursor)&&!Game.Mounted;
        float x=r.Position.X,y=r.Position.Y;
        Color edge=hot?amber:dragging&&!Game.Mounted?mint:jade;
        Box(x,y,402,36,edge,5);
        Box(x+1,y+1,400,34,hot?new Color("524533"):new Color("1d3734"),4);
        var c=Game.Mounted?muted:hot?amber:parchment;
        Stroke(new(x+20,y+8),new(x+20,y+21),c);
        Stroke(new(x+14,y+15),new(x+20,y+21),c);
        Stroke(new(x+26,y+15),new(x+20,y+21),c);
        Stroke(new(x+11,y+26),new(x+29,y+26),c);
        string label=Game.Mounted?"Dismount to drop items":dragging?
            "Drop "+Cargo.Label(held.Source.Key)+"   × "+(held.One?1:held.Count):"Drop here";
        Ink(label,bold,15,x+39,y+23,c,false,false);
        if(!Game.Mounted&&!dragging)RightText("X   Drop stack     ·     Shift + X   One",bold,14,x+389,y+23,muted);
        if(!Game.Mounted&&dragging)RightText("Right-click   Cancel",body,14,x+389,y+23,muted);
    }
    void DrawBelt(){
        int next=SatchelOpen?BeltIndex(cursor):-1;
        bool canBind=Dragging&&!held.Source.Pack&&Expedition.CanBind(held.Source.Key);
        for(int i=0;i<BeltSize;i++){
            var r=HotSlot(i);
            bool active=Game.ActiveSlot==i&&!Game.Mounted;
            var center=r.GetCenter();
            float x=center.X,y=center.Y-(active&&!SatchelOpen?4:0);
            var item=Game.SlotItem(i);
            bool empty=item==null;
            bool source=Dragging&&held.Slot==i;
            Color stroke=next==i?Dragging?(canBind?mint:coral):parchment:
                active?amber:canBind?mint:new Color("779888",empty?.38f:.6f);
            int edge=next==i||active?2:1;
            Box(x-30-edge,y-30-edge,60+edge*2,60+edge*2,stroke,7);
            Box(x-30,y-30,60,60,active?night:Shade(SatchelOpen?.95f:.87f),6);
            if(active){
                Diamond(x,y-31,6,night);
                Diamond(x,y-31,4,amber);
                Stroke(new(x-17,y+27),new(x+17,y+27),new Color(amber,.65f),1.5f);
            }
            if(item!=null){
                DrawItem(item,new Vector2(x+2,y),47);
                var n=Game.Have(item=="pipe"?"dart":item);
                if(item=="pipe"||n!=1){
                    string count=n.ToString();
                    float w=Width(count,bold,14)+8;
                    Box(x+27-w,y+8,w,19,Shade(.92f),3);
                    RightText(count,bold,14,x+23,y+22,n==0?coral:parchment);
                }
            }else{
                Color tint=canBind?mint:muted;
                Stroke(new(x-6,y+1),new(x+6,y+1),tint,1.5f);
                Stroke(new(x,y-5),new(x,y+7),tint,1.5f);
            }
            if(source)Box(x-30,y-30,60,60,Shade(.64f),6);
            Ink((i+1).ToString(),bold,13,x-24,y-12,active?amber:empty?muted:parchment);
        }
        string caption;
        if(SatchelOpen){
            if(Dragging){
                caption=held.Slot>=0?"Release on another slot to swap":
                    DropZone.HasArea()&&DropZone.HasPoint(cursor)?(Game.Mounted?"Dismount to drop items":"Release to drop    ·    Right-click to cancel"):
                    held.Source.Pack?"Transfer to your inventory before assigning":
                    canBind?"Release on a slot to assign "+Cargo.Label(held.Source.Key):
                    held.Source.Key=="dart"?"Assign the reed pipe to use darts":"Use the drop area to leave items on the ground";
            }else if(next>=0){
                var key=Game.SlotItem(next);
                caption=key!=null?Cargo.Label(key)+"     ·     Drag to move     ·     Right-click to clear":
                    "Empty slot     ·     Drag an item here to assign";
            }else caption=Crafting?"Use the Inventory tab to assign items":"Drag to a slot or hover an item and press 1–8";
            float width=Width(caption,bold,15)+26;
            Box(cx-width/2,Size.Y-31,width,26,Shade(.91f));
            Ink(caption,bold,15,cx,Size.Y-13,parchment,true,false);
        }else {
            string key=Game.HeldItem;
            caption=key==null?"":Cargo.Label(key);
            if(key=="hammer"&&Game.Mode!=Tool.Explore)caption+="   ·   "+BuildHelp(Game.Mode).Item1;
            if(key=="pipe"){
                int shots=Game.Have("dart");
                caption+="   ·   "+shots+" sleep dart"+(shots==1?"":"s");
            }
            Ink(caption,bold,16,cx,Size.Y-12,parchment,true);
        }
    }
    void DrawSight(){
        var aim=new Vector2(cx,cy);
        bool pipe=Game.HeldItem=="pipe";
        bool focus=pipe&&Game.Aiming;
        var tint=pipe&&Game.ShotReady?new Color("60ffc3"):parchment;
        DrawCircle(aim,pipe?3.3f:4,Shade(.75f));
        DrawCircle(aim,pipe?1.8f:2.5f,tint);
        for(int i=0;i<4;i++){
            float a=i*Mathf.Pi*.5f;
            var dir=Vector2.FromAngle(a);
            float gap=pipe?(focus?6:11):7;
            var from=aim+dir*gap;
            var to=aim+dir*(gap+(pipe?7:4));
            Stroke(from,to,Shade(.55f),3);Stroke(from,to,tint,1.25f);
            if(!pipe)continue;
            float radius=gap+9;
            DrawArc(aim,radius,a+.27f,a+1.30f,10,Shade(.55f),3,true);
            DrawArc(aim,radius,a+.27f,a+1.30f,10,tint,1.25f,true);
        }
    }
}
