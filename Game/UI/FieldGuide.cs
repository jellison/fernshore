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
    static readonly (string,string)[] keys=new (string,string)[]{
        ("W A S D","Move"),("Mouse","Look"),("Shift / Alt","Sprint / walk"),("Space","Jump on foot"),("E","Gather, offer, ride or use gate"),("J","One tame   ·   Follow or wait"),("Shift + J",$"Call within {Expedition.GroupRange} m / stop followers"),("V","Change view / look behind"),("G","End feeding"),
        ("1 – 8  /  Q","Equip slot / put tool away"),("Left click","Use tool / drag hoe to level"),("Right click","Hammer menu / aim reed pipe"),("R","Rotate piece / refit existing gate"),("G","Change gate width before placing"),("X / Shift X","Drop stack / one from bag"),("Ctrl","Dodge in movement direction"),("Z","Whistle to draw a predator away"),("M / F1 / F11","Sound / HUD / fullscreen")};
    public override void _Ready(){
        MouseFilter=MouseFilterEnum.Ignore;
        body=GD.Load<Font>("res://UI/DMSans_400Regular.ttf");
        bold=GD.Load<Font>("res://UI/DMSans_700Bold.ttf");
        title=GD.Load<Font>("res://UI/Lora_700Bold.ttf");
        crest=GD.Load<Texture2D>("res://UI/Crest.svg");
        BuildAddressEntry();
        LoadItemArt();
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
    void Box(float x,float y,float w,float h,Color col,float edge=5)=>
        Inlay.Panel(this,new(x,y,w,h),col,edge);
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
            case 5:
                L(-14,-3,0,-14,3);L(0,-14,14,-3,3);
                L(-10,-4,-10,12);L(10,-4,10,12);L(-13,12,13,12);
                L(-4,12,-4,1);L(4,12,4,1);L(-4,1,4,1);break;
        }
    }
    void Compass(){
        // Keep the compass in the same space as the tracker arrows in rear view.
        var forward=Expedition.Flat(-Game.Camera.GlobalBasis.Z);
        float bearing=Mathf.PosMod(Mathf.RadToDeg(Vector2.Up.AngleTo(forward)),360);
        for(int d=-55;d<=415;d+=5){
            float off=d-bearing;
            if(Math.Abs(off)>54)continue;
            float x=cx+off*3.7f;
            Color a=parchment; a.A=Mathf.Clamp((54-Math.Abs(off))/14,.02f,1);
            if(d%45==0)Ink(Expedition.CompassPoint(d/45),bold,17,x,38,a,true);
            else Stroke(new(x,36),new(x,d%15==0?26:31),a,1.6f);
        }
        Stroke(new(cx-163,48),new(cx-10,48),new Color(parchment,.35f),1);
        Stroke(new(cx+10,48),new(cx+163,48),new Color(parchment,.35f),1);
        Diamond(cx-168,48,2.7f,amber);
        Diamond(cx+168,48,2.7f,amber);
        Diamond(cx,48,7,Shade(.74f));Diamond(cx,48,5,amber);Diamond(cx,48,2,night);
    }
    void Message(string txt,float baseline,Color c){
        if(string.IsNullOrEmpty(txt))return;
        float w=Width(txt,bold,18)+36;
        Box(cx-w/2,baseline-26,w,38,Shade(.88f));
        Ink(txt,bold,18,cx,baseline,c,true,false);
    }
    void DrawGoal(bool threat){
        bool urgent=threat && Game.Danger.Hunter.Mode is "warning" or "chase" or "windup" or "lunge";
        var aid=urgent?null:Game.TrailAid();
        string id=urgent || aid!=null?null:Game.BlockedId;
        bool tamed=Game.TameCount>0;
        string heading,goal;
        Vector2? target=null;
        int load=-1;
        Color color;
        if(urgent || threat && !Game.Survival && id==null){
            heading="Danger on the trail";goal=ThreatTip();color=dangerRed;
        }else if(aid is {} help){
            (heading,goal,target)=help;color=amber;
        }else if(id!=null){
            var position=Game.AnimalPosition(id);
            heading=Game.BlockedName+" is blocked";
            string advice=Game.BlockedAdvice;
            if(!Game.Mounted && Game.Mode==Tool.Explore)advice=advice switch {
                "Open the gate"=>"E   Open the gate",
                "Widen the gate"=>Game.HeldItem=="hammer"?"R   Widen the gate":"Hammer needed to widen",
                _=>advice
            };
            goal=advice+"   ·   "+DistanceText(position);
            color=amber;
            target=Expedition.Flat(position);
        }else if(Game.Mode==Tool.Explore && Game.HeldItem!="pipe" && Game.Inspected is {Trait:null,Mood:"alert" or "flee",BackOff:false} wild){
            heading="Herd on alert";
            goal=wild.Mood=="flee"?"Check the trail for danger":"Alt   Walk quietly near the herd";
            color=amber;
        }else if(Game.Survival){
            (heading,goal,target,load)=Game.SurvivalAdvice();
            color=tamed||Game.Have("axe")>0?mint:parchment;
        }else{
            (heading,goal)=Game.FieldAdvice();
            color=tamed||Game.Have("axe")>0?mint:parchment;
        }
        Box(29,27,329,81,Shade(.82f),7);
        Diamond(53,54,9,urgent?dangerRed:amber);Diamond(53,54,5,night);
        if(tamed && id==null && !urgent)Diamond(53,54,3,mint);
        float room=296;
        if(target is {} where && where.DistanceSquaredTo(Expedition.Flat(Game.Walker.Position))>.8f){
            Pointer(new(327,66),new Vector3(where.X,0,where.Y),color);
            room=251;
        }
        if(load>=0){
            // One section per standard inland bundle. Partial transfers fill
            // only the corresponding fraction, including items taken back out.
            for(int i=0;i<4;i++){
                float portion=Mathf.Clamp(4f*load/Cargo.Haul-i,0,1);
                float x=47+74*i;
                DrawRect(new Rect2(x,100,70,3),new Color(mint,.21f));
                if(portion>0)DrawRect(new Rect2(x,100,70*portion,3),load>=Cargo.Haul?amber:mint);
            }
        }
        int nameSize=25,goalSize=17;
        while(nameSize>18 && Width(heading,title,nameSize)>room-28)nameSize--;
        while(goalSize>13 && Width(goal,body,goalSize)>room)goalSize--;
        Ink(heading,title,nameSize,75,63,parchment,false,false);
        Ink(goal,body,goalSize,47,91,color,false,false);
    }

    void DrawGroup(){
        int following=Game.FollowingCount;
        int count=following>0?following:Game.CallableCount;
        if(following==0 && count<(Game.Mounted?1:2))return;
        // This strip sits above the individual tame. A group command affects
        // the current player's followers even when one has fallen behind.
        float y=Size.Y-145;
        string summary=count+(following>0?" following":" nearby");
        Box(29,y,288,34,Shade(.84f),6);
        Diamond(46,y+17,5,following>0?mint:amber);
        Ink(summary,bold,15,59,y+22,parchment,false,false);
        Stroke(new(153,y+8),new(153,y+26),rule,1);
        Ink("Shift + J",bold,15,166,y+22,amber,false,false);
        Ink((following>0?"Stop":"Call")+(count>1?" all":""),body,15,240,y+22,parchment,false,false);
    }

    void DrawFlight(){
        var p=Game.Walker.Position;
        float height=p.Y-Math.Max(0,Game.Land.Height(p.X,p.Z));
        Backdrop(true,108);
        Compass();
        Box(28,31,245,42,Shade(.86f));
        Diamond(48,52,5,amber);
        Ink("DEBUG FLIGHT",bold,16,64,58,amber,false,false);
        Ink($"{Game.FlightSpeed:0} m/s",body,16,201,58,parchment,false,false);
        var coords=$"X  {p.X:0}     Z  {p.Z:0}     Height  {height:0} m";
        float span=Width(coords,bold,16)+34;
        Box(Size.X-span-28,31,span,42,Shade(.86f));
        Ink(coords,bold,16,Size.X-span-11,58,parchment,false,false);
        Message(Game.Notice,Size.Y-108,amber);
        string keys="WASD   Move      Space / Ctrl   Up / down      Shift   Fast      Alt   Slow";
        string back=$"{Expedition.FlightKey}   Land";
        float w=Width(keys,bold,16)+Width(back,bold,16)+82;
        Box(cx-w/2,Size.Y-75,w,46,Shade(.88f),8);
        Ink(keys,bold,16,cx-w/2+22,Size.Y-46,parchment,false,false);
        Ink(back,bold,16,cx+w/2-22-Width(back,bold,16),Size.Y-46,amber,false,false);
    }

    public override void _Draw(){
        if(Game?.Stock==null || Game.InMenu)return;
        if(Game.IsPaused){Guide();return;}
        if(Game.Flying){if(Game.ShowHud)DrawFlight();return;}
        if(BuildOpen){
            Compass();
            DrawBuild();DrawBelt();
            if(ThreatVisible())DrawThreat();
            return;
        }
        if(SatchelOpen){
            Compass();
            DrawInventory();
            bool alarm=ThreatVisible();
            if(alarm)DrawThreat();
            DrawTrackers();DrawAid();
            if(Game.Danger!=null&&(alarm||Game.Health<100))DrawVitals(alarm);
            Message(Game.Notice,Size.Y-134,amber);
            return;
        }
        if(!Game.ShowHud)return;
        Backdrop(true,135);Backdrop(false,178);
        float h=Size.Y,w=Size.X;
        bool threat=ThreatVisible();
        // Only the original coasts use the expedition route. Avoid solving
        // it at all for free play, including during a rescue.
        if(!Game.Wilderness)DrawGoal(threat);
        Compass();
        DrawObservation();
        if(threat)DrawThreat();
        DrawTrackers();
        if(Game.Danger!=null)DrawVitals(threat);
        float right=w-29,guideX=right-90;
        Box(guideX,27,90,45,Shade(.78f));
        Ink("H",bold,17,guideX+14,56,amber,false,false);
        Ink("Guide",body,17,guideX+34,56,parchment,false,false);
        if(Game.HeldItem!=null){
            float stowX=guideX-6-112;
            Box(stowX,27,112,45,Shade(.78f));
            Ink("Q",bold,17,stowX+11,56,amber,false,false);
            Ink("Put away",body,17,stowX+33,56,parchment,false,false);
        }
        if(Online || Disconnected){
            string mode=SessionState;
            float span=Width(mode,bold,15)+40,statusX=right-span;
            Box(statusX,80,span,31,Shade(.77f));
            Diamond(statusX+16,95.5f,4,Game.Connecting || Disconnected?amber:mint);
            Ink(mode,bold,15,statusX+27,101,parchment,false,false);
        }
        var transfer=Game.TrailTransferHint;
        if(!Game.Mounted){
            DrawSight();
            if(!DrawAid()){
                var hint=Game.Hint;
                if(transfer!=null)hint=string.IsNullOrEmpty(hint)?transfer:transfer+"     ·     "+hint;
                Message(hint,Game.Inspected==null?cy+65:h-193,Game.Mode!=Tool.Explore&&!Game.Valid?new Color("ffb098"):parchment);
            }
            DrawBelt();
        }
        if(Game.Mode==Tool.Explore && (string.IsNullOrEmpty(Game.Notice)||cx-Width(Game.Notice,bold,18)/2>348))
            DrawGroup();
        Message(Game.Notice,h-134,amber);
        if(Game.HasActiveTame){
            string stage=Game.Danger!=null && Game.Danger.Wounds.TryGetValue(Game.ActiveTameId,out var wound)?wound.Stage:null;
            DrawTextureRect(crest,new Rect2(32,h-92,58,58),false);
            Ink(Game.ActiveName,title,23,105,h-67,parchment);
            bool down=stage is "critical" or "stable";
            Ink(down?stage=="critical"?"Critical":"Stabilized":Game.ActiveStatus,bold,16,105,h-42,down?dangerRed:Game.ActiveBlocked?amber:parchment);
            if(Game.Mode==Tool.Explore && Game.ShowBrackenCall && !down) {
                string call=Game.Following?"J   Wait":"J   Follow";
                Box(242,h-91,94,31,Shade(.84f));
                Ink(call,bold,16,289,h-70,amber,true,false);
            }
        }
        if(Game.Stamina<.999f || Game.Exhausted){
            DrawRect(new Rect2(34,h-23,220,5),Shade(.73f));
            DrawRect(new Rect2(34,h-23,220*Game.Stamina,5),Game.Exhausted?new Color("ff946c"):amber);
            if(Game.Exhausted)Ink(Game.Stamina>=.25f?"Release Shift":"Recovering",bold,14,267,h-16,parchment);
        }
        string instructions=!Game.Wilderness && Game.Tip.Length==0?"WASD   Move   ·   Alt   Walk   ·   Shift   Sprint":Game.Tip;
        if(Game.Mounted && transfer!=null)instructions=transfer+"     ·     "+instructions;
        if(!Game.Wilderness && threat && !Game.Mounted && Game.Danger.Hunter.Mode is "warning" or "chase" && Game.Danger.Hunter.Target==Game.PlayerId)
            instructions=Searching?"Use trees and walls for cover":CanStep?"Find cover     ·     Ctrl   Dodge":"Move across its path";
        if(Game.Wilderness && threat && !Game.Mounted && Game.Danger.Hunter is {Mode:"warning" or "chase",Target:{} prey}
            && prey!=Game.PlayerId && Game.WhistleCooldown==0 && Game.Walker.Position.DistanceTo(Game.Danger.Hunter.Pos.Vec())<=24)
            instructions="Z   Whistle";
        if(instructions.Length==0)return;
        float available=Game.Mounted?w-420:cx-325;
        int size=17;
        while(size>12 && Width(instructions,bold,size)>available)size--;
        Ink(instructions,bold,size,w-36-Width(instructions,bold,size),h-50,parchment);
    }

}
