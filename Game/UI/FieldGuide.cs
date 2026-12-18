using Godot;
using System;

public partial class FieldGuide : Control {
    public Expedition Game;
    public bool Clearing;
    private int nextSeed;
    private Font body,bold,title;
    private Texture2D crest;
    private readonly Color parchment=new("fff6dd"), amber=new("ffce7a"), night=new("112a29"), mint=new("adedd1");
    private static Color Shade(float alpha) => new(.035f,.098f,.096f,alpha);
    private float cx=>Size.X/2;
    private float cy=>Size.Y/2;
    private static readonly string[] tools={"Explore","Level","Wall","Gate","Salvage"};
    private static readonly string[] dirs={"N","NE","E","SE","S","SW","W","NW"};
    private static readonly (string,string)[] keys={
        ("W A S D","Move"),("Mouse","Look"),("Shift","Sprint"),("Space","Jump on foot"),("E","Ride, dismount or use gate"),("F","Call Bracken or ask to wait"),("C","Change view"),("Home","Return to camp"),
        ("1 – 5","Choose tool"),("Left click","Use tool · drag to level"),("Right click","Return to Explore"),("Q","Rotate piece"),("R","Widen or narrow gate"),("M","Toggle sound"),("F1","Toggle interface"),("F11","Toggle fullscreen")};
    public override void _Ready(){
        MouseFilter=MouseFilterEnum.Ignore;
        body=GD.Load<Font>("res://UI/DMSans_400Regular.ttf");
        bold=GD.Load<Font>("res://UI/DMSans_700Bold.ttf");
        title=GD.Load<Font>("res://UI/Lora_700Bold.ttf");
        crest=GD.Load<Texture2D>("res://UI/Crest.svg");
    }
    void Ink(string text,Font face,int size,float x,float y,Color color,bool center=false,bool shadow=true){
        var pos=new Vector2(Mathf.Round(x-(center?Width(text,face,size)/2:0)),Mathf.Round(y));
        if(shadow)DrawStringOutline(face,pos,text,HorizontalAlignment.Left,-1,size,4,Shade(.33f));
        DrawString(face,pos,text,HorizontalAlignment.Left,-1,size,color);
    }
    float Width(string text,Font face,int size)=>face.GetStringSize(text,HorizontalAlignment.Left,-1,size).X;
    void Stroke(Vector2 a,Vector2 b,Color c,float w=2)=>DrawLine(a,b,c,w,true);
    void Diamond(float x,float y,float r,Color c){
        DrawColoredPolygon(new Vector2[]{new(x,y-r),new(x+r,y),new(x,y+r),new(x-r,y)},c);
    }
    void Box(float x,float y,float w,float h,Color col,float edge=5){
        DrawColoredPolygon(new Vector2[]{new(x+edge,y),new(x+w-edge,y),new(x+w,y+edge),new(x+w,y+h-edge),
            new(x+w-edge,y+h),new(x+edge,y+h),new(x,y+h-edge),new(x,y+edge)},col);
    }
    void Backdrop(bool top,float height){
        float y=top?0:Size.Y,dy=top?height:-height;
        var a=Shade(top?.55f:.62f);var b=Shade(0);
        DrawPolygon(new Vector2[]{new(0,y),new(Size.X,y),new(Size.X,y+dy),new(0,y+dy)},new Color[]{a,a,b,b});
    }
    void Glyph(int id,float x,float y,Color color){
        var p=new Vector2(x,y);
        void L(float ax,float ay,float bx,float by,float w=2.2f)=>Stroke(p+new Vector2(ax,ay),p+new Vector2(bx,by),color,w);
        switch(id){
            case 0:
                DrawArc(p,13,0,Mathf.Tau,36,color,1.8f,true);
                DrawColoredPolygon(new Vector2[]{p+new Vector2(8,-12),p+new Vector2(-.8f,4),p+new Vector2(-4,0)},color);
                L(-4,0,-8,12,1.5f);L(-8,12,-.8f,4,1.5f);break;
            case 1:
                L(-3,4,11,-13,3);L(-9,-1,2,9,4);L(-12,2,-2,11,2);
                L(-15,11,-10,11,1.5f);L(4,11,15,11,1.5f);break;
            case 2:
                for(int i=-2;i<=2;i++){float a=i*6;float h=(i%2==0?-12:-9);L(a,12,a,h+2,4);L(a,h+2,a,h,2);}
                L(-15,-4,15,-4,1.3f);L(-15,8,15,8,1.3f);break;
            case 3:
                L(-13,-14,-13,13,3);L(13,-14,13,13,3);L(-16,-10,16,-10,3);
                L(-9,-6,9,-6);L(-9,10,9,10);L(-9,-6,9,10);L(9,-6,-9,10);break;
            case 4:
                L(-11,13,6,-7,4);L(-3,-13,13,0,6);L(-6,-12,-1,-14,3);L(10,2,15,-4,2.6f);break;
            default:
                foreach(var d in new Vector2[]{new(0,-6),new(-6,3),new(6,3)}){
                    var q=p+d;DrawArc(q,4.8f,0,Mathf.Tau,16,color,1.7f,true);DrawCircle(q,1.5f,color);
                }break;
        }
    }
    void Compass(){
        float bearing=Game.Bearing;
        for(int d=-55;d<=415;d+=5){
            float off=d-bearing;
            if(Math.Abs(off)>54)continue;
            float x=cx+off*3.7f;
            Color a=parchment; a.A=Mathf.Clamp((54-Math.Abs(off))/14,.02f,1);
            if(d%45==0)Ink(dirs[(d/45+8)%8],bold,17,x,38,a,true);
            else Stroke(new(x,36),new(x,d%15==0?26:31),a,1.6f);
        }
        Diamond(cx,49,6,Shade(.74f));Diamond(cx,49,4.4f,amber);
    }
    void Message(string txt,float baseline,Color c){
        if(string.IsNullOrEmpty(txt))return;
        float w=Width(txt,bold,18)+36;
        Box(cx-w/2,baseline-26,w,38,Shade(.88f));
        Ink(txt,bold,18,cx,baseline,c,true,false);
    }
    public override void _Draw(){
        if(Game?.Stock==null)return;
        if(Game.IsPaused){Guide();return;}
        if(!Game.ShowHud)return;
        Backdrop(true,135);Backdrop(false,178);
        float h=Size.Y,w=Size.X;
        Box(29,27,329,81,Shade(.79f),7);
        Diamond(53,54,9,amber);Diamond(53,54,5,night);
        if(Game.Finished)Diamond(53,54,3,mint);
        Ink("First crossing",title,25,75,63,parchment,false,false);
        Ink(Game.Goal,body,17,47,91,Game.Finished?mint:parchment,false,false);
        Compass();
        Box(w-205,27,176,45,Shade(.78f));
        Glyph(5,w-179,51,amber);
        Ink(Game.Stock.TimberLeft.ToString(),bold,21,w-158,57,parchment,false,false);
        Stroke(new(w-119,38),new(w-119,61),new Color(1,1,1,.34f),1);
        Ink("H",bold,17,w-105,56,amber,false,false);Ink("Guide",body,17,w-85,56,parchment,false,false);
        if(!Game.Mounted){
            var aim=new Vector2(cx,cy);
            DrawCircle(aim,4,Shade(.68f));DrawCircle(aim,2.5f,parchment);
            for(int i=0;i<4;i++){
                var dir=Vector2.FromAngle(i*Mathf.Pi*.5f);
                Stroke(aim+dir*7,aim+dir*11,Shade(.45f),3);Stroke(aim+dir*7,aim+dir*11,parchment,1.25f);
            }
            Message(Game.Hint,cy+65,Game.Mode!=Tool.Explore&&!Game.Valid?new Color("ffb098"):parchment);
            for(int i=0;i<5;i++){
                bool active=i==(int)Game.Mode;
                float x=cx+68*(i-2), y=h-67-(active?4:0);
                if(active)Box(x-32,y-32,64,64,amber,8);
                Box(x-30,y-30,60,60,Shade(active?.96f:.8f),6);
                var c=active?amber:parchment;
                Ink((i+1).ToString(),bold,13,x-23,y-11,c,false,false);
                Glyph(i,x+3,y+3,c);
            }
            Ink(tools[(int)Game.Mode],bold,16,cx,h-12,parchment,true);
        }
        Message(Game.Notice,h-134,amber);
        DrawTextureRect(crest,new Rect2(32,h-92,58,58),false);
        Ink("Bracken",title,23,105,h-67,parchment);
        string state=Game.Mounted?"Riding":(Game.Blocked?"Blocked":Game.Following?"Following":"Waiting")+"   ·   "+Mathf.RoundToInt(Game.DinoDistance)+" m";
        Ink(state,bold,16,105,h-42,Game.Blocked?amber:parchment);
        if(!Game.Mounted) {
            string call=Game.Following?"F   Wait":"F   Follow";
            Box(251,h-78,94,33,Shade(.84f));
            Ink(call,bold,16,298,h-56,amber,true,false);
        }
        if(Game.Stamina<.999f){
            DrawRect(new Rect2(34,h-23,220,5),Shade(.73f));
            DrawRect(new Rect2(34,h-23,220*Game.Stamina,5),amber);
        }
        string instructions=Game.Tip.Length==0?"WASD   Move     ·     Shift   Sprint":Game.Tip;
        Ink(instructions,bold,17,w-36-Width(instructions,bold,17),h-50,parchment);
    }

    Rect2 ActionRect(int slot)=>new(cx-375+190*slot,cy+237,180,44);
    public override void _Input(InputEvent e){
        if(!Game.IsPaused||e is not InputEventMouseButton m||!m.Pressed||m.ButtonIndex!=MouseButton.Left)return;
        for(int i=0;i<4;i++)if(ActionRect(i).HasPoint(m.Position)){
            GetViewport().SetInputAsHandled();
            HandleKey(new Key[]{Key.Escape,Key.R,Key.N,Key.X}[i]);break;
        }
    }
    public void HandleKey(Key key) {
        if(key==Key.X)Game.RequestExit();
        if(key==Key.Escape||key==Key.Enter){Game.SetPause(false);return;}
        if(key==Key.R||key==Key.N) {
            int seed=key==Key.R?Game.Seed:(Game.Seed==417?932:417);
            if(Clearing&&seed==nextSeed){
                Game.Rebuild(seed);Game.SetPause(false);
                Game.Tell("Coast regenerated   ·   Seed "+seed);
            } else { Clearing=true;nextSeed=seed;QueueRedraw();}
        }
    }
    void Guide(){
        DrawRect(new Rect2(Vector2.Zero,Size),Shade(.57f));
        Box(cx-410,cy-314,820,628,Shade(.97f),12);
        DrawTextureRect(crest,new Rect2(cx-375,cy-278,58,58),false);
        Ink("Fernshore",title,33,cx-298,cy-237,parchment);
        Ink("FIELD GUIDE     /     P0      ·      SEED "+Game.Seed,bold,15,cx+92,cy-243,amber);
        Stroke(new(cx-375,cy-202),new(cx+375,cy-202),new Color(1,1,1,.23f),1);
        Ink("Face the gate at close range. Press R to widen it and E to open it.",body,20,cx-375,cy-165,parchment);
        Ink("Walk through, go a few paces up the trail, then press F to call Bracken.",body,20,cx-375,cy-137,parchment);
        for(int i=0;i<keys.Length;i++){
            float x=cx-375+395*(i/8),y=cy-89+34*(i%8);
            Ink(keys[i].Item1,bold,17,x,y,amber);
            Ink(keys[i].Item2,body,17,x+105,y,parchment);
        }
        Ink(Clearing?"Repeat the highlighted action to discard changes and load seed "+nextSeed+".":"This test session ends when you quit or change the seed. Nothing is saved.",body,17,cx,cy+209,Clearing?amber:mint,true);
        string[] buttons={"Esc   Resume","R   Reset","N   Other seed","X   Quit"};
        for(int i=0;i<4;i++){
            var r=ActionRect(i);
            bool active=Clearing?i==(nextSeed==Game.Seed?1:2):i==0;
            Box(r.Position.X,r.Position.Y,r.Size.X,r.Size.Y,active?amber:new Color("294745"));
            Ink(buttons[i],bold,17,r.GetCenter().X,r.Position.Y+28,active?night:parchment,true,false);
        }
    }
}
