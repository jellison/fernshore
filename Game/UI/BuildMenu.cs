using Godot;
using System;

public partial class FieldGuide {
    // These are palette shortcuts only. Keep the five original tool numbers
    // even when a player has bound items over their default hotbar slots.
    static readonly Tool[] buildChoices={
        Tool.Foundation, Tool.Level, Tool.Wall, Tool.Gate, Tool.Salvage,
        Tool.Shelter, Tool.Floor, Tool.Door, Tool.Roof, Tool.Chest
    };
    public bool BuildOpen {get;private set;}
    Vector2 buildPointer;
    public Rect2 BuildCell(Tool tool){
        int i=Array.IndexOf(buildChoices,tool);
        return i<0?default:Local(false,Pad+i%2*205,68+i/2*70,197,62);
    }
    public void ToggleBuild(){
        if(BuildOpen){CloseBuild();return;}
        if(Game.Mounted){Game.Tell("Dismount to build");return;}
        CloseInventory();
        BuildOpen=true;
        Input.MouseMode=Input.MouseModeEnum.Visible;
        buildPointer=GetLocalMousePosition();
        QueueRedraw();
    }
    public void CloseBuild(){
        if(!BuildOpen)return;
        BuildOpen=false;
        Input.MouseMode=Game.IsPaused?Input.MouseModeEnum.Visible:Input.MouseModeEnum.Captured;
        QueueRedraw();
    }
    void PickBuild(Tool tool){
        CloseBuild();
        // The actual site, material sources and support checks belong to
        // placement. Players can pick a tool here and walk into range.
        Game.SetTool(tool);
    }
    public void BuildInput(InputEvent input){
        if(!BuildOpen)return;
        if(input is InputEventKey k && k.Pressed&&!k.Echo){
            var key=k.PhysicalKeycode==Key.None?k.Keycode:k.PhysicalKeycode;
            if(key is Key.Escape or Key.B)CloseBuild();
            else if(key is >=Key.Key0 and <=Key.Key9)
                PickBuild(buildChoices[key==Key.Key0?9:(int)key-(int)Key.Key1]);
            return;
        }
        if(input is not InputEventMouse mouse)return;
        buildPointer=mouse.Position;
        QueueRedraw();
        if(mouse is not InputEventMouseButton button||!button.Pressed)return;
        if(button.ButtonIndex==MouseButton.Right){CloseBuild();return;}
        if(button.ButtonIndex!=MouseButton.Left)return;
        if(CloseBox(false).HasPoint(buildPointer)){CloseBuild();return;}
        foreach(var tool in buildChoices)
            if(BuildCell(tool).HasPoint(buildPointer)){PickBuild(tool);return;}
    }

    void BuildGlyph(Tool tool,float x,float y,Color color){
        void L(float ax,float ay,float bx,float by,float w=2)=>
            Stroke(new(x+ax,y+ay),new(x+bx,y+by),color,w);
        switch(tool){
            case Tool.Foundation:
            case Tool.Floor:
                L(-16,-2,0,-10);L(0,-10,16,-2);L(16,-2,0,6);L(0,6,-16,-2);
                if(tool==Tool.Foundation){
                    L(-16,-2,-16,6);L(0,6,0,14);L(16,-2,16,6);
                    L(-16,6,0,14);L(0,14,16,6);
                    L(-8,2,-8,10,1.4f);L(8,2,8,10,1.4f);
                }else{
                    L(-16,1,0,9);L(0,9,16,1);
                    for(int d=-1;d<=1;d++)L(-8+4*d,-6-2*d,8+4*d,2-2*d,1.5f);
                }
                break;
            case Tool.Door:
                L(-12,14,-12,-13,3);L(-14,-13,14,-13,3);L(12,-13,12,14,3);
                L(-8,13,-8,-9);L(-8,-9,8,-9);L(8,-9,8,13);L(-8,13,8,13);
                L(-7,-5,7,-5,1.6f);L(-7,9,7,9,1.6f);L(-7,9,6,-5,1.6f);
                DrawCircle(new(x+4,y+4),1.9f,color);
                break;
            case Tool.Roof:
                L(-17,4,-6,-8,2.7f);L(-6,-8,5,7,2.7f);L(-6,-8,6,-11);
                L(6,-11,17,4);L(17,4,5,7);L(-16,5,5,8,1.6f);
                L(-2,-3,10,-6,1.5f);L(2,2,14,-1,1.5f);L(-6,-4,-6,6,1.5f);
                break;
            case Tool.Chest:ChestGlyph(x,y,color);break;
            default:Glyph((int)tool,x,y,color);break;
        }
    }
    Piece? BuildPiece(Tool tool)=>tool switch {
        Tool.Foundation=>Piece.Foundation, Tool.Floor=>Piece.Floor,
        Tool.Wall=>Piece.Wall, Tool.Door=>Piece.Door, Tool.Roof=>Piece.Roof,
        Tool.Gate=>Game.Wide?Piece.StockGate:Piece.FootGate,
        Tool.Shelter=>Piece.Shelter, Tool.Chest=>Piece.Chest, _=>null
    };
    (string,string) BuildHelp(Tool tool)=>tool switch {
        Tool.Foundation=>("Foundation","Set a 2 × 2 m base on level ground."),
        Tool.Level=>("Level","Hold the left mouse button and drag to flatten land."),
        Tool.Wall=>("Wall","Line up a 2 m wall with the edge of a floor tile."),
        Tool.Gate=>(Game.Wide?"Wide gate":"Narrow gate","Press R to change width. A Parasaur needs the wide gate."),
        Tool.Salvage=>("Salvage","Click a piece to recover all its timber. Empty chests first."),
        Tool.Shelter=>("Shelter","Build a complete 4 × 4 m hut in one step."),
        Tool.Floor=>("Floor","Lay 2 × 2 m boards on flat ground or a foundation."),
        Tool.Door=>("Door","Fits one wall opening. Press E to open or close it."),
        Tool.Roof=>("Roof","Snap to a wall, door or supported roof."),
        Tool.Chest=>("Chest","Store up to 300 kg. Press F to open and T to transfer."),
        _=>("Choose a tool","Click a piece or press its number. Right-click to close.")
    };
    public void DrawBuild(){
        if(!BuildOpen)return;
        float x=Margin,y=Margin,left=x+Pad,right=x+PanelWidth-Pad;
        int timber=Game.MenuTimber, near=Game.NearbyChestCount;
        Plate(x,y,PanelWidth,527,new Color("709486"));
        Box(left,y+17,24,23,amber,4);
        Ink("B",bold,14,left+12,y+33,night,true,false);
        Ink("Build",title,24,left+34,y+36,parchment,false,false);
        string available=timber+" timber here";
        DrawItem("timber",new(right-60-Width(available,bold,16),y+28),35);
        RightText(available,bold,16,right-40,y+34,mint);
        var close=CloseBox(false);
        foreach(int d in new[]{-1,1}){
            var line=new Vector2(6,6*d);
            Stroke(close.GetCenter()-line,close.GetCenter()+line,close.HasPoint(buildPointer)?amber:muted);
        }
        Stroke(new(left,y+54),new(right,y+54),rule,1);
        var focus=Game.Mode;
        for(int i=0;i<buildChoices.Length;i++){
            var tool=buildChoices[i];
            var r=BuildCell(tool);
            var p=r.Position;
            bool hot=r.HasPoint(buildPointer),current=Game.Mode==tool;
            if(hot)focus=tool;
            var accent=hot?amber:current?mint:parchment;
            Box(p.X,p.Y,r.Size.X,r.Size.Y,hot||current?accent:jade,5);
            int edge=hot||current?2:1;
            Box(p.X+edge,p.Y+edge,r.Size.X-2*edge,r.Size.Y-2*edge,
                hot?new Color("425448"):current?hoverButton:new Color("203c39"),4);
            BuildGlyph(tool,p.X+28,p.Y+31,hot||current?accent:mint);
            Ink(BuildHelp(tool).Item1,bold,16,p.X+54,p.Y+27,accent,false,false);
            var piece=BuildPiece(tool);
            int cost=piece.HasValue?new Site(default,false,piece.Value).Cost:0;
            string price=cost>0?cost+" timber":tool==Tool.Salvage?"Full refund":"Free";
            Ink(price,body,15,p.X+54,p.Y+47,cost>timber?coral:muted,false,false);
            Box(r.End.X-32,p.Y+9,22,22,hot||current?accent:night,3);
            Ink(((i+1)%10).ToString(),bold,14,r.End.X-21,p.Y+25,hot||current?night:parchment,true,false);
        }
        var (name,hint)=BuildHelp(focus);
        Ink(name,bold,16,left,y+439,amber,false,false);
        RightText("B   Close",bold,14,right,y+439,muted);
        Ink(hint,body,Width(hint,body,15)>right-left?14:15,left,y+463,parchment,false,false);
        Stroke(new(left,y+480),new(right,y+480),rule,1);
        ChestGlyph(left+17,y+503,mint);
        string source=near==1?"1 chest nearby":near+" chests nearby";
        Ink(source,bold,15,left+44,y+509,mint,false,false);
        RightText("Supply radius   "+Game.StorageReach+" m",body,15,right,y+509,muted);
    }
}
