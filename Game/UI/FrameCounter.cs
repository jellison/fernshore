using Godot;
using System;

// Kept separate from the gameplay HUD so F1, inventories and menus don't
// obscure a measurement. Canvas coordinates are scaled, render pixels aren't.
internal partial class FrameCounter : Control
{
    Font font;
    ulong started;
    long firstFrame;
    double rate;
    internal bool HasSample => rate>0;
    internal Vector2I Pixels {get;private set;}

    public override void _Ready()
    {
        MouseFilter=MouseFilterEnum.Ignore;
        font=GD.Load<Font>("res://UI/DMSans_700Bold.ttf");
        GetViewport().SizeChanged+=Restart;
        Restart();
    }

    public override void _ExitTree()=>GetViewport().SizeChanged-=Restart;

    public void Toggle()
    {
        Visible=!Visible;
        Restart();
    }

    void Restart()
    {
        SetProcess(Visible);
        started=0;
        rate=0;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        // Godot can clamp or simulate delta. Measure the completed frames
        // against the monotonic clock, independently of the physics tick.
        ulong now=Time.GetTicksUsec();
        if(started!=0 && now-started<1_000_000)return;
        long frames=Engine.GetFramesDrawn();
        if(started!=0){
            rate=(frames-firstFrame)*1_000_000.0/(now-started);
            QueueRedraw();
        }
        firstFrame=frames;
        started=now;
    }

    public override void _Draw()
    {
        // With canvas_items stretch the 3D view fills the window. The
        // viewport texture's reported size can include the UI scale.
        Pixels=GetWindow().Size;
        bool synced=DisplayServer.WindowGetVsyncMode()!=DisplayServer.VSyncMode.Disabled;
        Color ink=new("fff6dd"), target=new(rate>=100?"92edbb":"ffca76");
        Inlay.Panel(this,new(29,2,338,22),new Color("0b2224ee"),4);
        void Text(float x,string value,Color color)=>DrawString(font,new(x,18),value,
            HorizontalAlignment.Left,-1,14,color);
        Text(39,HasSample?$"{Math.Floor(rate*10)/10:F1} FPS":"… FPS",HasSample?target:ink);
        double ms=HasSample?1000/rate:0;
        Text(125,!HasSample?"… ms":ms>=100?$"{ms:F0} ms":$"{ms:F2} ms",ink);
        Text(211,$"{Pixels.X}×{Pixels.Y}",ink);
        Text(298,synced?"VSync on":"VSync off",new Color("b4d4ca"));
    }

    // Preview only. Leave the desktop mode, game save and normal launches alone.
    public static void Prepare1440p(Window window)
    {
        var target=new Vector2I(2560,1440);
        var screen=DisplayServer.ScreenGetSize(window.CurrentScreen);
        if(screen==target || screen.X<target.X || screen.Y<target.Y)
            window.Mode=Window.ModeEnum.Fullscreen;
        else{
            window.Mode=Window.ModeEnum.Windowed;
            window.Borderless=true;
            window.Size=target;
            window.MoveToCenter();
        }
        Engine.MaxFps=0;
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
    }
}
