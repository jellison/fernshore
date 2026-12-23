using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// Independent of FieldGuide. No live world or HUD is required on startup.
public partial class WorldMenu : Control {
    public Expedition Game;
    enum Page { Home, New, Load, Join, Pause }
    Page page;
    const int PerPage=5;
    int first;
    string notice,hover,work;
    bool error;
    List<WorldEntry> worlds=new();
    readonly List<(Rect2 bounds,string id,Action run)> targets=new();
    Font regular,bold,serif;
    Texture2D glade, crest;
    internal LineEdit NameEntry,SeedEntry,HostEntry;
    readonly Color paper=new("fff6e0"),gold=new("ffcc7b"),ink=new("102725"),sage=new("c0d6c8");
    float x,y;
    public override void _Ready(){
        MouseFilter=MouseFilterEnum.Ignore;
        regular=GD.Load<Font>("res://UI/DMSans_400Regular.ttf");
        bold=GD.Load<Font>("res://UI/DMSans_700Bold.ttf");
        serif=GD.Load<Font>("res://UI/Lora_700Bold.ttf");
        crest=GD.Load<Texture2D>("res://UI/Crest.svg");
        glade=GD.Load<Texture2D>("res://UI/Glade.jpg");
        NameEntry=Entry(28,"World name");
        SeedEntry=Entry(11,"Random");
        HostEntry=Entry(255,"Host name or IPv4 address");
    }
    LineEdit Entry(int n,string placeholder){
        var edit=new LineEdit{Visible=false,PlaceholderText=placeholder,MaxLength=n,
            CaretBlink=true,ClearButtonEnabled=true,SelectAllOnFocus=true};
        edit.AddThemeFontOverride("font",regular);
        edit.AddThemeFontSizeOverride("font_size",21);
        edit.AddThemeColorOverride("font_color",paper);
        edit.AddThemeColorOverride("caret_color",gold);
        edit.AddThemeColorOverride("font_placeholder_color",sage);
        edit.AddThemeColorOverride("selection_color",new Color("376b62"));
        foreach(bool focus in new[]{true,false}){
            var box=new StyleBoxFlat{BgColor=new Color("0c2222dc"),BorderColor=focus?gold:new Color("78948a"),
                ContentMarginLeft=16,ContentMarginRight=16};
            box.SetCornerRadiusAll(6);box.SetBorderWidthAll(focus?2:1);
            edit.AddThemeStyleboxOverride(focus?"focus":"normal",box);
        }
        edit.TextChanged+=_=>Feedback(null);
        AddChild(edit);return edit;
    }
    void Feedback(string text,bool failed=false){notice=text;error=failed;QueueRedraw();}
    public void Title(string message=null){Open(Page.Home);if(message!=null)Feedback(message,true);}
    public void Pause()=>Open(Page.Pause);
    public void Close(){
        foreach(var field in new[]{NameEntry,SeedEntry,HostEntry}){
            if(field.HasFocus())field.ReleaseFocus();
            field.Hide();
        }
        targets.Clear();hover=null;work=null;Hide();
    }
    void Open(Page next){
        Close();page=next;Show();Feedback(null);
        if(next is Page.Home or Page.New or Page.Load){
            worlds=Game.Catalog(out var issue);first=0;
            if(issue!=null)Feedback(issue,true);
            else if(Game.MissingEntries>0)Feedback("Some saves could not be read. Their files are intact.",true);
            else if(next==Page.Home && Newest==null && worlds.Count>0)Feedback("Earlier worlds no longer open. Load world lists them.");
        }
        if(next==Page.New){
            string stem="Fern Hollow",initial=stem;int i=1;
            while(Taken(initial))initial=stem+" "+(++i);
            NameEntry.Text=initial;SeedEntry.Text=Expedition.RollSeed().ToString();
            NameEntry.Show();SeedEntry.Show();NameEntry.GrabFocus();NameEntry.SelectAll();
        }else if(next==Page.Join){
            HostEntry.Show();HostEntry.GrabFocus();
        }
    }
    // A name is free again once the world that held it is retired.
    WorldEntry Newest=>worlds.Find(w=>!w.Retired);
    bool Taken(string name)=>worlds.Any(w=>!w.Retired && string.Equals(w.Name,name,StringComparison.OrdinalIgnoreCase));
    void Back(){
        if(Game.Connecting){Game.DisconnectSession();return;}
        if(page==Page.Pause)Game.ResumeSession();
        else if(page!=Page.Home)Open(Game.AtTitle?Page.Home:Page.Pause);
    }
    async void Start(string message,Func<string> action){
        if(work!=null)return;
        work=message;Feedback(null);
        // Present the loading state before starting synchronous terrain work.
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        if(work==null||!Visible)return;
        var issue=action();
        work=null;
        if(issue!=null)Feedback(issue,true);
        else QueueRedraw();
    }
    void Create(){
        string name=NameEntry.Text.Trim();
        if(!RecordFormat.ValidName(name)){Feedback("Enter a world name of up to 28 characters.",true);return;}
        if(Taken(name)){Feedback("That name is in use. Choose another world name.",true);return;}
        string text=SeedEntry.Text.Trim();
        int seed=Expedition.RollSeed();
        if(text!=""&&!int.TryParse(text,out seed)){
            Feedback("Use a whole number from −2147483648 to 2147483647.",true);return;
        }
        Start("Growing the forest…",()=>Game.NewSession(name,seed));
    }
    void Join(){
        string address=HostEntry.Text.Trim();
        if(address.EndsWith(":27417",StringComparison.Ordinal))address=address[..^6].Trim();
        if(address.Contains(':')||Uri.CheckHostName(address)==UriHostNameType.Unknown){
            Feedback("Enter a host name or IPv4 address.",true);return;
        }
        HostEntry.Hide();Game.JoinHost(address);
        if(Game.Connecting)Feedback("Connecting…");
        else if(page==Page.Join){HostEntry.Show();Feedback(Game.NetStatus,true);}
    }
    void Save(){
        var issue=Game.ManualSave();
        Feedback(issue??Game.SaveStatus,issue!=null);
    }
    void Quit(){
        if(!Game.AtTitle&&!Game.IsGuest&&!Game.Connecting){
            var issue=Game.ManualSave();
            if(issue!=null){Feedback(issue,true);return;}
        }
        Game.RequestExit();
    }
    void Load(WorldEntry world){
        if(world.Retired)Feedback(RetiredWorldException.Reason,true);
        else Start("Opening world…",()=>Game.LoadSession(world));
    }
    void Turn(int count){
        if(first+count<0||first+count>=worlds.Count)return;
        first+=count;targets.Clear();hover=null;QueueRedraw();
    }
    internal Rect2 Bounds(string id)=>targets.First(t=>t.id==id).bounds;
    public void Handle(InputEvent input){
        if(work!=null){GetViewport().SetInputAsHandled();return;}
        if(input is InputEventMouseMotion m){
            string id=targets.Find(t=>t.bounds.HasPoint(m.Position)).id;
            if(id!=hover){hover=id;QueueRedraw();}
        }else if(input is InputEventMouseButton{Pressed:true} b){
            if(page==Page.Load && b.ButtonIndex is MouseButton.WheelDown or MouseButton.WheelUp)
                Turn(b.ButtonIndex==MouseButton.WheelDown?PerPage:-PerPage);
            if(b.ButtonIndex!=MouseButton.Left)return;
            var hit=targets.Find(t=>t.bounds.HasPoint(b.Position));
            if(hit.run==null)return;
            GetViewport().SetInputAsHandled();hit.run();
        }else if(input is InputEventKey{Pressed:true,Echo:false} k){
            var key=k.Keycode==Key.None?k.PhysicalKeycode:k.Keycode;
            if(key==Key.Escape){GetViewport().SetInputAsHandled();Back();return;}
            if(Game.Connecting)return;
            if(page==Page.Pause&&key==Key.F5){Save();return;}
            if((key is Key.Up or Key.Down || key is Key.Enter or Key.KpEnter) && k.AltPressed)return;
            if(key is Key.Enter or Key.KpEnter){
                GetViewport().SetInputAsHandled();
                if(page==Page.New)Create();
                else if(page==Page.Join)Join();
                else (targets.Find(t=>t.id==hover).run??targets.FirstOrDefault().run)?.Invoke();
            }else if(page!=Page.New&&page!=Page.Join && key is Key.Down or Key.Up && targets.Count>0){
                int current=targets.FindIndex(t=>t.id==hover);
                hover=targets[current<0?0:(current+(key==Key.Up?-1:1)+targets.Count)%targets.Count].id;
                QueueRedraw();
            }
        }
    }
    void Label(string title,float left,float top,int size,Color color,Font face=null,float limit=-1){
        var font=face??regular;
        if(limit>0 && font.GetStringSize(title,HorizontalAlignment.Left,-1,size).X>limit){
            while(title.Length>1&&font.GetStringSize(title+"…",HorizontalAlignment.Left,-1,size).X>limit)
                title=title[..^1];
            title+="…";
        }
        DrawString(font,new(x+left,y+top),title,HorizontalAlignment.Left,-1,size,color);
    }
    void Fill(Rect2 rect,Color color)=>Inlay.Panel(this,rect,color,8);
    void Arrow(float a,float b,Color c){
        DrawLine(new(a-17,b),new(a,b),c,2,true);
        DrawPolyline(new Vector2[]{new(a-7,b-7),new(a,b),new(a-7,b+7)},c,2,true);
    }
    void Button(string id,string text,float top,Action action,bool primary=false,string sub=null,
                float width=374,float left=0,bool small=false,string hint=null,bool faded=false){
        bool hot=hover==id;
        float h=small?52:sub!=null?78:56;
        var r=new Rect2(x+left,y+top,width,h);
        targets.Add((r,id,action));
        var fg=primary?ink:faded?new Color(sage,.75f):hot?gold:paper;
        if(primary)Fill(r,hot?new Color("ffda9a"):gold);
        else if(small||hot||sub!=null) Fill(r,hot?new Color("37534fe8"):new Color("274743c9"));
        float inset=primary||small||sub!=null?20:5;
        float mid=top+h/2;
        Label(text,left+inset,mid+(sub==null?7:-2),small?18:22,fg,bold,width-inset-(hint==null?42:145));
        if(sub!=null)Label(sub,left+inset,mid+23,16,primary?new Color("34504b"):sage,regular,width-inset-41);
        if(hint!=null)Label(hint,left+width-(sub==null?47:134),mid+(sub==null?6:-3),15,sage,regular,129);
        else if(!small&&!faded&&(primary||hot||sub!=null))Arrow(r.End.X-23,r.GetCenter().Y,fg);
    }
    void Backdrop(){
        if(Game.AtTitle){
            var src=glade.GetSize();
            var crop=Size/Mathf.Max(Size.X/src.X,Size.Y/src.Y);
            DrawTextureRectRegion(glade,new(Vector2.Zero,Size),new((src-crop)*.5f,crop));
        }else DrawRect(new(Vector2.Zero,Size),new Color("06181365"));
        float edge=x+(page==Page.Load?555:page is Page.New or Page.Join?440:344);
        float end=Math.Min(Size.X,edge+555);
        Color shade=new("071e1d");
        void Wash(float l,float r,float a,float b){
            Color ca=new(shade,a),cb=new(shade,b);
            DrawPolygon(new Vector2[]{new(l,0),new(r,0),new(r,Size.Y),new(l,Size.Y)},new Color[]{ca,cb,cb,ca});
        }
        Wash(0,edge,.97f,.83f); Wash(edge,end,.83f,0);
    }
    void Masthead(string text){
        DrawTextureRect(crest,new Rect2(x-1,y+23,50,50),false);
        Label(text,62,54,16,gold,bold);
    }
    void Heading(string text){Masthead("F E R N S H O R E");Label(text,-2,130,55,paper,serif);}
    void Home(){
        Masthead("W I L D E R N E S S");
        Label("Fernshore",-5,164,86,paper,serif);
        DrawLine(new(x,y+198),new(x+378,y+198),new Color(gold,.50f),1,true);
        DrawColoredPolygon(new Vector2[]{new(x+382,y+198),new(x+391,y+194),new(x+400,y+198),new(x+391,y+202)},gold);
        float row=236;
        if(Newest is {} last){
            Button("continue","Continue",row,()=>Load(last),true,last.Name+"   ·   Seed "+last.Seed,400);
            row+=101;
        }
        Button("new","New world",row,()=>Open(Page.New),Newest==null,width:400);row+=64;
        Button("load","Load world",row,()=>Open(Page.Load),width:400);row+=64;
        Button("join","Join LAN game",row,()=>Open(Page.Join),width:400);row+=74;
        DrawLine(new(x,y+row),new(x+400,y+row),new Color(sage,.26f));
        Button("quit","Quit game",row+14,Quit,width:400);
    }
    void PausePage(){
        Heading(Game.CanSwitch?"Game paused":"Co-op session");
        Label(Game.DisplayName+"    ·    Seed "+Game.Seed,0,171,20,sage,regular,512);
        float row=220;
        Button("resume","Resume",row,Game.ResumeSession,true);row+=72;
        if(!Game.IsGuest&&!Game.Connecting){Button("save","Save game",row,Save,hint:"F5");row+=57;}
        if(Game.CanSwitch){
            Button("load","Load world",row,()=>Open(Page.Load));row+=57;
            Button("new","New world",row,()=>Open(Page.New));row+=57;
        }
        Button("guide","Controls",row,()=>Game.GuidePage(false));row+=57;
        Button("coop","World & co-op",row,()=>Game.GuidePage(true));row+=57;
        Button("title",Game.IsGuest||Game.Connecting?"Leave session":"Save & main menu",row,()=>Start("Leaving world…",Game.BackToTitle));row+=57;
        Button("quit","Quit game",row,Quit);
        if(notice==null)Label(Game.CanSwitch?"Autosave every 30 seconds":"The world stays live during co-op.",0,707,17,sage);
    }
    void Edit(LineEdit edit,float top,float width){
        edit.Position=new(x,y+top);edit.Size=new(width,52);
    }
    void NewPage(){
        Heading("New world");
        Label("Woodland continents    /    Survival",0,178,20,sage);
        Label("World name",0,255,18,paper,bold); Edit(NameEntry,270,470);
        Label("Seed",0,371,18,paper,bold);Edit(SeedEntry,386,323);
        Button("random","Random",386,()=>{SeedEntry.Text=Expedition.RollSeed().ToString();Feedback(null);},width:135,left:335,small:true);
        Label("Reuse a seed to start fresh on the same terrain.",0,476,18,sage);
        Label("Each world has its own save.",0,503,18,sage);
        Button("create","Start game",551,Create,true,width:470);
        Button("back","Back",621,Back);
    }
    void JoinPage(){
        Heading("Join LAN game");
        Label("Play in a friend's world on your local network.",0,186,19,sage);
        if(!Game.Connecting){
            Label("Host address",0,269,19,paper,bold);Edit(HostEntry,285,470);
            Label("The host can find this under World & co-op.",0,380,18,sage);
            Button("connect","Join game",432,Join,true,width:470);
        }
        Button("back",Game.Connecting?"Cancel":"Back",507,Back);
    }
    void LoadPage(){
        Heading("Load world");
        Label("Select a world to play    /    Most recent first",0,176,18,sage);
        if(worlds.Count==0){
            Label("No saved worlds yet.",0,283,22,paper,bold);
            Button("new","New world",333,()=>Open(Page.New),true);
        }
        for(int i=first;i<Math.Min(first+PerPage,worlds.Count);i++){
            var w=worlds[i];
            string kind=w.Continental?"Continent":"Classic coast";
            string details=$"{kind}   ·   Seed {w.Seed}   ·   {w.Tames} tame{(w.Tames==1?"":"s")}   ·   {w.Pieces} piece{(w.Pieces==1?"":"s")}";
            if(w.Retired)details="Made before the land changed   ·   Can't be opened   ·   File kept";
            Button("slot"+(i-first),w.Name,211+(i-first)*86,()=>Load(w),false,details,567,
                hint:w.SavedUtc.ToLocalTime().ToString("MMM d, HH:mm"),faded:w.Retired);
        }
        Button("back","Back",645,Back,width:180);
        if(first>0) Button("prev","Previous",645,()=>Turn(-PerPage),width:129,left:300,small:true);
        if(first+PerPage<worlds.Count) Button("next","Next",645,()=>Turn(PerPage),width:125,left:442,small:true);
    }
    public override void _Draw(){
        targets.Clear();x=Mathf.Round(Size.X*.076f);y=Mathf.Round((Size.Y-740)*.5f);
        Backdrop();
        switch(page){
            case Page.Home:Home();break;
            case Page.Pause:PausePage();break;
            case Page.New:NewPage();break;
            case Page.Join:JoinPage();break;
            case Page.Load:LoadPage();break;
        }
        if(work!=null||notice!=null)Label(work??notice,0,page==Page.Home?696:721,17,error?new Color("ffb597"):gold,bold,580);
        if(page==Page.Home)Label(Expedition.GameVersion+"   ·   Continents playtest"+(Game.FlightEnabled?$"   ·   {Expedition.FlightKey} Player flight":""),0,Size.Y-y-36,16,sage,bold);
    }
}
