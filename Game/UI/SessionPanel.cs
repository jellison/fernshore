using Godot;
using System;
using System.Collections.Generic;

// The field guide uses a native text control for host addresses so clipboard
// commands and editing work on both macOS and Windows.
public partial class FieldGuide
{
    private bool sessionPage, notesPage, wasOnline;
    private ulong disconnectedUntil;
    private LineEdit address;
    private string entryHint="";
    private ulong hintExpires;
    private string beforeEdit="";
    private bool Online => Game.Hosting || Game.IsGuest || Game.Connecting;
    private bool Disconnected => !Online && Time.GetTicksMsec()<disconnectedUntil;
    private string SessionState => Game.Connecting?"Connecting…":Game.Hosting?"Host · "+Players:
        Game.IsGuest?"Guest · "+Players:Disconnected?"Disconnected":"Paused";
    private bool CanType => Game.IsPaused && !Game.InMenu && sessionPage && !Online;
    public bool Typing => address?.HasFocus()==true;
    private string Players => Game.PlayerCount==1?"1 player":Game.PlayerCount+" players";
    private float Left => cx-432;
    private float Top => cy-329;
    private static readonly Color panelButton=new("294745"), hoverButton=new("365d58"),
        muted=new("a5bfb9"), rule=new("36514e");
    private readonly List<(Rect2 bounds,Action handler)> targets=new(9);

    private void BuildAddressEntry(){
        address=new LineEdit{
            Visible=false, PlaceholderText="Host name or IP address",
            ClearButtonEnabled=true, MaxLength=255, CaretBlink=true,
            Size=new Vector2(581,48), ContextMenuEnabled=true,
            FocusMode=FocusModeEnum.Click
        };
        address.AddThemeFontOverride("font",body);
        address.AddThemeFontSizeOverride("font_size",18);
        address.AddThemeColorOverride("font_color",parchment);
        address.AddThemeColorOverride("font_placeholder_color",muted);
        address.AddThemeColorOverride("caret_color",amber);
        address.AddThemeColorOverride("selection_color",new Color("33746f"));
        StyleBoxFlat Frame(Color line,int w) => new(){
            BgColor=new Color("102321"),BorderColor=line,
            CornerRadiusTopLeft=5,CornerRadiusTopRight=5,
            CornerRadiusBottomLeft=5,CornerRadiusBottomRight=5,
            BorderWidthTop=w,BorderWidthBottom=w,BorderWidthLeft=w,BorderWidthRight=w,
            ContentMarginLeft=14,ContentMarginRight=14
        };
        address.AddThemeStyleboxOverride("normal",Frame(new Color("40615e"),1));
        address.AddThemeStyleboxOverride("focus",Frame(amber,2));
        address.FocusEntered+=()=>{beforeEdit=address.Text;Clearing=false;entryHint="";};
        AddChild(address);
    }
    public void ResetPage(){
        if(Typing)address.ReleaseFocus();
        if(address!=null)address.Visible=false;
        sessionPage=notesPage=Clearing=false;
        entryHint="";
        targets.Clear();
        QueueRedraw();
    }
    public void OpenWorldPanel()=>Page(true);
    private void Page(bool world,bool notes=false){
        sessionPage=world;
        notesPage=notes;
        Clearing=false;
        entryHint="";
        if(Typing)address.ReleaseFocus();
        QueueRedraw();
    }
    public override void _Process(double delta){
        if(Game==null || address==null)return;
        if(SatchelOpen)InventoryTick(delta);
        if(wasOnline && !Online){
            disconnectedUntil=Time.GetTicksMsec()+6000;
            entryHint="";
        }
        wasOnline=Online;
        if(address.Visible!=CanType){
            if(!CanType && Typing)address.ReleaseFocus();
            address.Visible=CanType;
        }
        if(Game.IsPaused) {
            if(Online)Clearing=false;
            if(CanType)address.Position=new Vector2(Left+34,Top+376);
            QueueRedraw();
        }
    }
    private void Feedback(string message){
        entryHint=message;
        hintExpires=Time.GetTicksMsec()+3000;
    }
    private void Join(){
        if(!CanType)return;
        var host=address.Text.Trim();
        const string suffix=":27417";
        if(host.EndsWith(suffix,StringComparison.Ordinal)) host=host[..^suffix.Length].Trim();
        if(host.Length==0 || host.Contains(':') || Uri.CheckHostName(host)==UriHostNameType.Unknown){
            address.GrabFocus();
            Feedback("Enter a host name or IPv4 address, for example 192.168.1.42.");
            return;
        }
        address.ReleaseFocus();
        address.Text=host;
        entryHint="";
        Game.JoinHost(host);
    }
    private void CopyAddress(){
        var host=Game.Hosting?Game.LocalAddress:Game.HostAddress;
        if(string.IsNullOrWhiteSpace(host))return;
        DisplayServer.ClipboardSet(host);
        Feedback("Address copied.");
    }
    public override void _Input(InputEvent e){
        if(Game==null || Game.InMenu || !Game.IsPaused)return;
        if(Typing && e is InputEventKey k && k.Pressed){
            var key=k.PhysicalKeycode==Key.None?k.Keycode:k.PhysicalKeycode;
            if(key is Key.Escape or Key.Tab or Key.Enter or Key.KpEnter){
                GetViewport().SetInputAsHandled();
                if(k.Echo)return;
                if(key is Key.Enter or Key.KpEnter) Join();
                else {
                    if(key==Key.Escape)address.Text=beforeEdit;
                    address.ReleaseFocus();
                    entryHint="";
                }
            }
            return;
        }
        if(e is not InputEventMouseButton m || !m.Pressed || m.ButtonIndex!=MouseButton.Left)return;
        if(address.Visible && address.GetRect().HasPoint(m.Position))return;
        if(Typing)address.ReleaseFocus();
        foreach(var (bounds,handler) in targets)if(bounds.HasPoint(m.Position)){
            GetViewport().SetInputAsHandled();
            handler();
            return;
        }
    }
    public void HandleKey(Key key) {
        if(Typing)return;
        if(key==Key.L&&!Game.Wilderness&&!Online&&!Game.Training){Clearing=false;Game.SwitchMode();return;}
        if(key==Key.P&&!Game.Wilderness&&!Online){Game.Practice();return;}
        if(key==Key.Tab&&!Game.Training){Page(!sessionPage);return;}
        if(key==Key.J){Page(false,!notesPage);return;}
        if(key is Key.Escape or Key.Enter or Key.KpEnter){Game.SetPause(false);return;}
        if(!Game.Wilderness && !Online && !Game.Training && (key is Key.R or Key.N)){
            int seed=key==Key.R?Game.Seed:(Game.Seed==417?932:417);
            if(Clearing && seed==nextSeed){
                Clearing=false;
                Game.ChangeCoast(seed,key==Key.R);
            }else{
                nextSeed=seed;
                Clearing=true;
                QueueRedraw();
            }
        }
    }
    private void Button(float x,float y,float w,string label,Action handler,
                        bool primary=false,bool enabled=true,bool danger=false){
        Rect2 r=new(Left+x,Top+y,w,46);
        bool hover=enabled && r.HasPoint(GetLocalMousePosition());
        if(enabled)targets.Add((r,handler));
        Color fill=primary?(danger?new Color("ffa688"):amber):panelButton;
        if(hover)fill=primary?fill.Lightened(.13f):hoverButton;
        Box(r.Position.X,r.Position.Y,w,46,enabled?fill:Shade(.65f));
        Ink(label,bold,17,r.GetCenter().X,r.Position.Y+29,!enabled?new Color("819b93"):primary?night:parchment,true,false);
    }
    private void TextRow(string text,float localY,float maxWidth,Color color,float localX=34,int size=17){
        if(string.IsNullOrWhiteSpace(text))return;
        DrawString(body,new Vector2(Left+localX,Top+localY),text,HorizontalAlignment.Left,maxWidth,size,color);
    }
    private void Separator(float y){
        Stroke(new(Left+34,Top+y),new(Left+830,Top+y),rule,1);
    }
    private void Guide(){
        targets.Clear();
        DrawRect(new Rect2(Vector2.Zero,Size),Shade(.56f));
        Box(Left,Top,864,658,Shade(.97f),13);
        DrawTextureRect(crest,new Rect2(Left+34,Top+25,57,57),false);
        Ink("Fernshore",title,31,Left+106,Top+53,parchment,false,false);
        Ink(Expedition.GameVersion+"    ·    "+(Game.Training?"PRACTICE":Game.Wilderness?"WILD":Game.Survival?"SURVIVAL":"SANDBOX")+"    ·    "+Game.Seed,bold,14,Left+107,Top+77,muted,false,false);
        var stateColor=Game.Connecting || Disconnected?amber:Online?mint:muted;
        Diamond(Left+278,Top+54,4,stateColor);
        Ink(SessionState,bold,15,Left+291,Top+60,stateColor,false,false);
        Button(424,31,123,"Field guide",()=>Page(false),!sessionPage&&!notesPage);
        Button(556,31,150,"World & co-op",()=>Page(true),sessionPage,!Game.Training);
        Button(715,31,115,"J   Notes",()=>Page(false,true),notesPage);
        Separator(104);
        if(notesPage){
            FieldNotes();Separator(564);Button(34,579,190,"Esc   Resume",()=>Game.SetPause(false),true);
            if(Game.Survival)DepartureKit();
            return;
        }
        if(sessionPage&&!Game.Training)WorldPanel();else ControlPanel();
        Separator(510);
        Footer();
    }
    private void ControlPanel(){
        Ink(Game.Wilderness?"Tab   Inventory     C   Crafting     F   Pack or chest     T   Transfer timber     J   Notes":Game.Survival?"Tab   Bag     C   Craft     F   Pack     T   Load / unload timber     N   Camp / trail     J   Notes":
            "Tab   Inventory      C   Crafting      F   Tame inventory      J   Field notes",body,Game.Survival?18:20,Left+34,Top+148,parchment);
        Ink("Z   Divert    ·    Ctrl   Dodge    ·    E   Treat with 1 Fiber + 1 Sunbloom or recover gear",body,18,Left+34,Top+177,parchment);
        for(int i=0;i<keys.Length;i++){
            float x=Left+34+413*(i/9), y=Top+216+33*(i%9);
            Ink(keys[i].Item1,bold,17,x,y,amber,false,false);
            Ink(keys[i].Item2,body,17,x+103,y,parchment,false,false);
        }
    }
    private void WorldPanel(){
        bool local=!Game.IsGuest && !Game.Connecting;
        Ink(Game.Wilderness?"Woodland   ·   Seed "+Game.Seed:(Game.Survival?"Survival":"Sandbox")+"   ·   Coast "+Game.Seed,title,25,Left+34,Top+148,parchment,false,false);
        TextRow(Game.IsGuest?"The host saves this world.":Game.SaveStatus,178,575,muted);
        Button(635,131,195,"F5   Save now",()=>{Clearing=false;Game.SaveNow();},false,local);
        Separator(206);
        Ink("LAN co-op",title,25,Left+34,Top+249,parchment,false,false);
        const string port="TCP 27417";
        Ink(port,bold,16,Left+830-Width(port,bold,16),Top+247,mint,false,false);
        if(!Online){
            TextRow("Play with friends on the same trusted network. The host keeps the world save.",281,796,muted);
            Button(34,305,195,"Host this world",()=>{Clearing=false;entryHint="";Game.StartHosting();},true);
            TextRow("Your address     "+Game.LocalAddress,334,565,parchment,252);
            Button(635,377,195,"Join a host",Join);
        }else {
            bool host=Game.Hosting;
            TextRow(Game.Connecting?"Looking for the host…":host?"Give friends this address to join your world.":"You are playing in a friend's world.",281,796,muted);
            Box(Left+34,Top+306,581,46,new Color("102321"));
            TextRow(host?Game.LocalAddress:Game.HostAddress,336,552,parchment,48,19);
            Button(635,306,195,"Copy address",CopyAddress,false,!Game.Connecting);
            TextRow(host?"Stopping the host disconnects all guests.":Game.Connecting?"You can cancel and stay in your world.":"Disconnect to leave this session.",404,570,muted);
            Button(635,377,195,host?"Stop hosting":Game.Connecting?"Cancel":"Disconnect",()=>{
                entryHint="";Game.DisconnectSession();
            });
        }
        string status=entryHint.Length>0 && Time.GetTicksMsec()<hintExpires ? entryHint:Game.NetStatus;
        if(!string.IsNullOrWhiteSpace(status)){
            Diamond(Left+41,Top+465,5,mint);
            TextRow(status,471,770,mint,58);
        }
    }
    private void Footer(){
        if(Game.Wilderness){
            Ink(Online?"The world stays live during co-op.":Game.DisplayName+"    ·    Autosave every 30 seconds",body,17,cx,Top+551,muted,true,false);
            Button(34,579,240,"Esc   Resume",()=>Game.SetPause(false),true);
            Button(293,579,256,"World & co-op",()=>Page(true));
            Button(568,579,262,"Game menu",()=>Game.PauseMenu());
            return;
        }
        bool reset=Clearing && nextSeed==Game.Seed;
        string status=Game.Training?"Temporary coast    ·    Your home save is safe    ·    P   Leave practice":Clearing?
            (reset?"Press R again to erase all progress on coast "+Game.Seed+" and restart.":"Press N again to open coast "+nextSeed+". Both coasts keep their progress."):
            Game.Connecting?"Connecting to the host. You can cancel in World & co-op.":
            Online?"Co-op stays live while the guide is open. "+(Game.Hosting?"Stop hosting":"Disconnect")+" to change coasts.":
            sessionPage?"Each mode and seed has its own save. Reset erases only this coast.":
            Game.Survival?"Sandbox has Bracken and your earlier saves. Switching saves this coast.":"Survival starts on foot with an empty bag. Switching saves this coast.";
        Ink(status,body,17,cx,Top+551,Clearing?amber:mint,true,false);
        Button(34,579,150,"Esc   Resume",()=>HandleKey(Key.Escape),!Clearing);
        if(Game.Training){
            Button(195,579,474,"P   Return to your coast",Game.Practice);
        }else{
            if(!Online&&!sessionPage&&!Clearing){
                Button(195,579,312,"P   Practice a rescue",Game.Practice);
            }else{
                Button(195,579,150,"R   Reset coast",()=>HandleKey(Key.R),reset,!Online,reset);
                Button(356,579,151,"N   Other coast",()=>HandleKey(Key.N),Clearing&&!reset,!Online);
            }
            Button(518,579,151,Game.Survival?"L   Sandbox":"L   Survival",()=>HandleKey(Key.L),false,!Online);
        }
        Button(680,579,150,"Quit game",()=>Game.RequestExit());
    }
}
