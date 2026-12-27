using System.Collections.Generic;
using Godot;
using System;
using System.Linq;
using static System.MathF;

public enum Tool { Explore, Level, Wall, Gate, Salvage, Shelter, Foundation, Floor, Roof, Door, Chest }

public partial class Expedition : Node3D
{
    public static string GameVersion => ProjectSettings.GetSetting("application/config/version").AsString();
    public int Seed {get; private set;}=417;
    // The selected bag item controls the action. Only the hammer has
    // a secondary selection, and it cannot grant abilities on its own.
    Tool hammerChoice;
    public Tool Mode=>HeldItem switch {
        "hoe"=>Tool.Level, "hammer"=>hammerChoice, _=>Tool.Explore
    };
    public Camp Stock {get; private set;}
    public bool IsPaused {get; private set;}
    public bool ShowHud=true;
    public bool Finished {get; private set;}
    public bool Blocked {get; private set;}
    public string Hint {get; private set;}="";
    public string Notice {get; private set;}="";
    public string Goal {get; private set;}="";
    public string Tip {get; private set;}="";
    public int MenuTimber=>BuildBudget(me,new Site(Flat(Walker.Position),false,Piece.Wall));
    public bool Placing=>Mode is not (Tool.Explore or Tool.Level or Tool.Salvage);
    public bool Valid {get; private set;}
    public bool Wide {get; private set;}
    public float DinoDistance=>Dino==null?float.PositiveInfinity:Walker.GlobalPosition.DistanceTo(Dino.GlobalPosition);
    public float Bearing=>Mathf.PosMod(-Mathf.RadToDeg(yaw),360f);
    public bool Muted=>audio.Muted;
    public Vector3 Facing=>new(-Sin(yaw),0,-Cos(yaw));
    public static Vector2 Flat(Vector3 v)=>new(v.X,v.Z);
    public const float DinoRadius=.935f, PlayerRadius=.34f, BrushRadius=2.75f;
    public Coast Land {get;private set;}
    public Flora Trees {get;private set;}
    public CharacterBody3D Walker {get;private set;}
    public CharacterBody3D Dino {get;private set;}
    public Camera3D Camera {get;private set;}
    public FieldGuide Hud {get;private set;}
    FrameCounter frameCounter;
    public Segment Focus {get;private set;}
    public Segment Starter {get;private set;}
    public Site Proposal {get;private set;}
    public Vector2 Aim {get;private set;}
    BrackenVisual art;
    WalkerVisual traveler;
    CoastAudio audio;
    Node3D island,ghost;
    Marker marker;
    Piece? ghostKind;
    bool ghostOkay, ghostSiding, rotate,press,canRide,jump,shoulder,lookBack;
    bool seenPass;
    float passedFrom;
    float pitch,yaw,noticeLife,strokeDelay,angleGlide;
    float? heldHeight;
    public bool IsTesting {get;private set;}
    public override void _Ready()
    {
        GetTree().AutoAcceptQuit=false;
        Day.Create(this);
        // A little soft light from the shore keeps hide, eyes and straps
        // readable against the brighter sky without washing out the trail.
        var bounce=new DirectionalLight3D {Name="ShoreBounce",LightColor=new Color("efdfd0"),
            LightEnergy=.145f, LightCullMask=2, LightSpecular=.34f};
        AddChild(bounce);
        bounce.LookAt(new Vector3(.18f,-.40f,-.88f),Vector3.Up);
        AddChild(audio=new CoastAudio());
        var layer=new CanvasLayer();AddChild(layer);
        layer.AddChild(Hud=new FieldGuide {Game=this});
        Hud.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        DiscoverInputs();
        var args=OS.GetCmdlineUserArgs();
        bool rideTake=args.Contains("--ride-take")||args.Contains("--ride-test");
        bool trailTake=args.Contains("--trail-take")||args.Contains("--trail-test");
        IsTesting=trailTake||rideTake||args.Contains("--verify")||args.Contains("--shoot");
        FlightEnabled=FlightForEveryone || OS.IsDebugBuild() || OS.HasFeature("debug_flight") || args.Contains("--debug-flight") || IsTesting;
        // Interpolate live actors only. Keep the simulation, test fixtures,
        // procedural coast and independent art review on their own timelines.
        if (!IsTesting && !args.Contains("--dedicated") && DisplayServer.GetName()!="headless")
        {
            PhysicsInterpolationMode=PhysicsInterpolationModeEnum.Off;
            GetTree().PhysicsInterpolation=true;
        }
        layer.AddChild(menu=new WorldMenu{Game=this,Visible=false});
        menu.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        if(!args.Contains("--dedicated") && DisplayServer.GetName()!="headless"){
            bool benchmark=args.Contains("--fps-1440p");
            if(benchmark)FrameCounter.Prepare1440p(GetWindow());
            layer.AddChild(frameCounter=new FrameCounter{Visible=benchmark||args.Contains("--fps")});
        }
        StartSession(args);
        if(!IsTesting&&!Dedicated&&!InMenu)Input.MouseMode=Input.MouseModeEnum.Captured;
        if(trailTake)TrailTake(args);
        else if(rideTake)RideTake(args);
        else if(IsTesting)AddChild(new FieldCheck {Game=this});
    }

    static void DiscoverInputs()
    {
        void Bind(string name,Key key) {
            if(!InputMap.HasAction(name))InputMap.AddAction(name);
            InputMap.ActionAddEvent(name,new InputEventKey{PhysicalKeycode=key});
        }
        Bind("walk_w",Key.W);Bind("walk_s",Key.S);Bind("walk_a",Key.A);Bind("walk_d",Key.D);
        Bind("run",Key.Shift);Bind("bridle",Key.Alt);
        Bind("flight_up",Key.Space);Bind("flight_down",Key.Ctrl);
    }
    public Vector3 Surface(Vector2 p,float h=0)=>new(p.X, Land.Height(p.X,p.Y)+h,p.Y);
    public bool Survival {get;private set;}
    public string WorldName {get; private set;}
    public bool Wilderness=>WorldName!=null;
    float LandingYaw=>Land.Continental?Face(Land.Seaward):.065f;
    public void Rebuild(int seed,bool survival=false,string worldName=null,bool valley=false,Dictionary<Coast.Biome,int> weights=null)
        =>BuildWorld(seed,survival,worldName,valley,false,weights);
    // The weights belong to the ground as much as the seed does. Without them a
    // world would quietly be built from the table of the day.
    void Rebuild(CoastState state)
    {
        if(state.WorldName!=null && !Biomes.Valid(state.Biomes))throw new System.IO.InvalidDataException("World without biome weights");
        BuildWorld(state.Seed,state.Camp.Survival,state.WorldName,false,true,state.Biomes);
    }
    void BuildWorld(int seed,bool survival,string worldName,bool valley,bool restoring,Dictionary<Coast.Biome,int> weights)
    {
        // Nobody plays yet, so every processor may help.
        using var rush=Crew.Rush();
        StopFlight();
        Hud.CloseBuild();Hud.CloseInventory();
        if(island!=null){SilenceHerd();RemoveChild(island);island.QueueFree();}
        Seed=seed;Survival=survival;WorldName=worldName;
        audio.SetForest(Wilderness);
        Dino=null;art=null;Starter=null;
        herd.Clear();patchArt.Clear();ClearSelection();
        island=new Node3D{Name="Island"};AddChild(island);
        island.AddChild(Land=new Coast {Name="Coast"});
        Land.Generate(Seed,!Wilderness?Coast.Layout.Trail:valley?Coast.Layout.Valley:Coast.Layout.Continent,weights);
        // Another land may be in view from the landing.
        Land.Await(new[]{Land.Landing},LandInView);
        island.AddChild(Trees=new Flora {Name="Flora"});
        if(Land.Continental)Trees.StartWoodland(Seed);
        else Trees.Populate(Seed,Land.Height,Land.Clear,Land.TrailDistance,Wilderness);
        island.AddChild(marker=new Marker {Visible=false});
        Finished=Blocked=seenPass=canRide=rotate=press=jump=shoulder=lookBack=false;
        trailChestId=lastTrailLoad=null;trailLoadedAt=0;
        ResetRoutes(); ghost=null;ghostKind=null;Focus=null;
        noticeLife=strokeDelay=angleGlide=0;
        Notice=Hint=Tip=""; hammerChoice=Tool.Explore;lastSwing=-10;Wide=false; heldHeight=null;
        Walker=Person("Walker",PlayerRadius,1.79f,8,23,Surface(Land.Landing,.04f));
        Walker.AddChild(traveler=new WalkerVisual{Visible=false});
        if(!Survival){
            Dino=Person("Bracken",DinoRadius,2.38f,16,15,Surface(new(2.25f,1.6f),.04f));
            Dino.Rotation=new(0,1.94f,0);
            Dino.AddChild(art=new BrackenVisual());
            foreach(var node in art.FindChildren("*","MeshInstance3D",true,false))
                ((MeshInstance3D)node).Layers=3;
        }
        foreach(var node in traveler.FindChildren("*","MeshInstance3D",true,false))
            ((MeshInstance3D)node).Layers=3;
        island.AddChild(Camera=new Camera3D{Name="View",Near=.07f,Far=700,Fov=66,Current=true});
        pitch=-.075f; yaw=LandingYaw;aimHeld=false;lastSwing=-10;handGear=null;
        if(!Dedicated)LiveLens.Attach(this,Camera).AddChild(handGear=new HandGear{Visible=false});
        ResetMembers();
        Stock=new Camp(island,Land,Trees,Occupied,Survival);
        footing=new Footing(Land,Trees,Stock);
        if(!Survival){
            Starter=Stock.Place(new Site(new(-2,-3),false,Piece.FootGate));
            foreach(int x in new[]{-5,-7,1})Stock.Place(new Site(new(x,-3),false,Piece.Wall));
            if(Starter==null)GD.PushError("Starter gate could not be placed");
            if(!Dedicated){
                var depot=HaulArt.Stockpile();
                island.AddChild(depot);
                depot.Position=Surface(Camp.Depot);
            }
        }
        field=null;
        ClearPopulation();
        StartDanger();
        StartStreaming(restoring);
        OpenMeadow(restoring);
        if(!restoring){
            if(Land.Continental)StreamWorld(true);
            else if(!Wilderness)StageHunter();
        }
        previousFoot=Survival?default:Flat(Dino.Position);passedGate=null;SetView(false);UpdateObjective();Hud.QueueRedraw();
        // Opening a world leaves a lot behind. Clear it away before anybody plays.
        GC.Collect();
        GD.Print($"COAST seed={Seed}  timber={Stock.TimberLeft}  structures={Stock.Parts.Count}");
    }

    private CharacterBody3D Person(string name,float radius,float height,uint layer,uint mask,Vector3 p)
    {
        var actor=new CharacterBody3D {Name=name,CollisionLayer=layer,CollisionMask=mask,
            FloorMaxAngle=.82f, FloorSnapLength=.56f, FloorConstantSpeed=true, FloorStopOnSlope=true,SafeMargin=.008f};
        island.AddChild(actor);
        actor.AddChild(new CollisionShape3D{Shape=new CapsuleShape3D {Radius=radius,Height=height},Position=new(0,height*.5f,0)});
        actor.Position=p;return actor;
    }
    public bool Occupied(Vector2 p,float r) {
        if(HerdAt(p,r)||!Survival&&!Dead(DinoId)&&Flat(Dino.Position).DistanceTo(p)<r+DinoRadius||HunterOccupies(p,r))return true;
        foreach(var u in players.Values)
            if(!Riding(u) && Flat(u.Body.Position).DistanceTo(p)<r+PlayerRadius)return true;
        return false;
    }
    public void Tell(string msg,float life=2.3f) {Notice=msg;noticeLife=life;}
    public void SetPause(bool pause) {
        Hud.CloseBuild();Hud.CloseInventory();
        IsPaused=pause; aimHeld=false;press=false;heldHeight=null;jump=false;Hud.ResetPage();
        Input.MouseMode=pause?Input.MouseModeEnum.Visible:Input.MouseModeEnum.Captured;
        Hud.QueueRedraw();
    }
    private bool shuttingDown;
    public async void RequestExit(int status=0) {
        if(shuttingDown)return;
        shuttingDown=true;IsPaused=true;
        SaveAndClose();
        SilenceHerd();
        audio.StopAll();
        // Allow the sound mixer to release any active samples before unloading.
        ulong until=Time.GetTicksMsec()+150;
        do { await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame); }
        while(Time.GetTicksMsec()<until);
        Quit(GetTree(),status);
    }
    // A value handed to the engine, such as a texture for SetShaderParameter,
    // keeps a native reference until its finalizer runs. Godot's own cleanup
    // skips objects a collection has already claimed, then removes the renderer
    // without waiting for them. Finish that work while the engine is still up.
    // The second pass takes wrappers that the first one released.
    internal static void Quit(SceneTree tree,int status=0) {
        for(int i=0;i<2;i++){GC.Collect();GC.WaitForPendingFinalizers();}
        tree.Quit(status);
    }
    public override void _Notification(int what) {
        if(what==NotificationWMCloseRequest && IsNodeReady()) RequestExit();
        if(what==NotificationApplicationFocusOut && !IsTesting && !Dedicated && !InMenu && IsNodeReady()) SetPause(true);
    }
    public void SetTool(Tool tool) {
        if(Mounted && tool!=Tool.Explore){Tell("Dismount to build");return;}
        if(tool==Tool.Explore){
            Hud.CloseBuild();
            if(me?.Selected>=0||IsGuest)Issue(new Operation("select"));
        }else if(tool==Tool.Level?HeldItem!="hoe":HeldItem!="hammer"){
            Tell(tool==Tool.Level?"Equip a hoe to level the ground":"Equip a hammer to build");
            return;
        }
        ResetTool(tool);
    }
    void ResetTool(Tool tool) {
        aimHeld=false;
        HideSnap();ClearSelection();
        hammerChoice=tool==Tool.Level?Tool.Explore:tool;
        heldHeight=null;press=Valid=false; if(ghost!=null)ghost.Visible=false;
        marker.Visible=false;
    }
    public void SetCamera(float y,float p) {yaw=y;pitch=p;SetView(true);}
    public override void _Input(InputEvent input)
    {
        if(shuttingDown||Dedicated||Hud.Typing)return;
        if(frameCounter!=null && input is InputEventKey{Pressed:true,Echo:false} toggle &&
           (toggle.PhysicalKeycode==Key.None?toggle.Keycode:toggle.PhysicalKeycode)==Key.F2){
            frameCounter.Toggle();
            GetViewport().SetInputAsHandled();
            return;
        }
        if(InMenu){menu.Handle(input);return;}
        if(FlightInput(input)){GetViewport().SetInputAsHandled();return;}
        if(!IsPaused && !Connecting && input is InputEventKey{Pressed:true,Echo:false} command &&
           (command.PhysicalKeycode==Key.None?command.Keycode:command.PhysicalKeycode)==Key.Q){
            SetTool(Tool.Explore);
            GetViewport().SetInputAsHandled();
            return;
        }
        if(Hud.BuildOpen){
            if(input is InputEventKey pressed && pressed.Pressed && !pressed.Echo &&
               (pressed.PhysicalKeycode==Key.None?pressed.Keycode:pressed.PhysicalKeycode) is Key.Tab or Key.F or Key.C or Key.H or Key.F5)
                Hud.CloseBuild();
            else {
                Hud.BuildInput(input);
                GetViewport().SetInputAsHandled();
                return;
            }
        }
        if(input is InputEventKey k && k.Pressed && !k.Echo) {
            var key=k.PhysicalKeycode==Key.None?k.Keycode:k.PhysicalKeycode;
            if(key==Key.F5){SaveNow();return;}
            if(key==Key.Escape && Hud.SatchelOpen){Hud.CloseInventory();return;}
            if(key==Key.H || key==Key.Escape){
                if(!IsPaused && (Mode!=Tool.Explore||HeldItem!=null) && key==Key.Escape)SetTool(Tool.Explore);
                else if(key==Key.Escape && !IsPaused && !IsTesting && !Training)PauseMenu();
                else SetPause(!IsPaused);
                return;
            }
            if(IsPaused){Hud.HandleKey(key);return;}
            if(key==Key.F11) DisplayServer.WindowSetMode(DisplayServer.WindowGetMode()==DisplayServer.WindowMode.Fullscreen?DisplayServer.WindowMode.Windowed:DisplayServer.WindowMode.Fullscreen);
            if(!Connecting && (key is Key.Tab or Key.F or Key.C)){
                aimHeld=false;press=false;heldHeight=null;
                if(ghost!=null)ghost.Visible=false;
                marker.Visible=false;
                Hud.ToggleInventory(key);
                GetViewport().SetInputAsHandled();
                return;
            }
            if(Hud.SatchelOpen){
                if(key==Key.Space)jump=true;
                else Hud.InventoryInput(k);
                return;
            }
            if(!Connecting && Survival && Mode==Tool.Explore){
                if(key==Key.T){TrailTransfer();return;}
                if(key==Key.N&&!Wilderness){ToggleBearing();return;}
            }
            if(key==Key.Ctrl)DodgeKey();
            if(key==Key.Z)Issue(new Operation("lure"));
            if(key==Key.F1){ShowHud=!ShowHud;Hud.QueueRedraw();}
            if(key==Key.M){audio.Muted=!audio.Muted;Tell(audio.Muted?"Sound off":"Sound on");}
            if(key==Key.J){
                if(k.ShiftPressed || Input.IsActionPressed("run"))OrderGroup();else Order();
            }
            if(key==Key.G){
                if(Mode==Tool.Gate){Wide=!Wide;Valid=false;}
                else CancelFeeding();
            }
            if(key==Key.E)Use();
            if(key==Key.R) {
                if(Placing){rotate=!rotate;Valid=false;}
                else if(HeldItem=="hammer" && Focus!=null&&Focus.Site.IsGate)Widen(Focus);
                else if(Focus?.Site.IsGate==true)Tell("Equip a hammer to refit this gate");
                else if(HeldItem=="hammer")Tell("Face a gate to refit it");
            }
            if(key==Key.V) {if(Mounted)lookBack=!lookBack;else {shoulder=!shoulder; traveler.Rotation=new(0,yaw,0);}}
            if(key==Key.Space)jump=true;
            if(key>=Key.Key1 && key<=Key.Key8)SelectSlot((int)key-(int)Key.Key1);
            if(key==Key.Home)Issue(new Operation("home"));
        }
        if(IsPaused)return;
        if(Hud.SatchelOpen){
            if(input is InputEventMouse){
                Hud.InventoryInput(input);
                GetViewport().SetInputAsHandled();
            }
            return;
        }
        if(input is InputEventMouseMotion motion && Input.MouseMode==Input.MouseModeEnum.Captured){
            float sensitivity=Aiming?.00165f:.0024f;
            yaw-=motion.ScreenRelative.X*sensitivity;
            pitch=Math.Clamp(pitch-motion.ScreenRelative.Y*sensitivity,Flying?-1.56f:-1.32f,Flying?1.56f:1.10f);
        }
        if(input is InputEventMouseButton b){
            if(b.ButtonIndex==MouseButton.Left) {
                press=b.Pressed && (Mode==Tool.Level || HeldItem=="axe");
                if(b.Pressed)Act(); else heldHeight=null;
            }
            if(b.ButtonIndex==MouseButton.Right){
                if(HeldItem=="pipe")aimHeld=b.Pressed;
                else if(b.Pressed && HeldItem=="hammer"){
                    press=false;Valid=false;heldHeight=null;
                    if(ghost!=null)ghost.Visible=false;
                    HideSnap();Hud.ToggleBuild();
                    GetViewport().SetInputAsHandled();
                }else if(b.Pressed)SetTool(Tool.Explore);
            }
            if(b.Pressed&&!Mounted && (b.ButtonIndex==MouseButton.WheelDown||b.ButtonIndex==MouseButton.WheelUp))
                CycleSlot(b.ButtonIndex==MouseButton.WheelDown?1:-1);
        }
    }
    public bool Dry(Vector2 p) => Land.OnMap(p.X,p.Y)&&Land.Height(p.X,p.Y)>-.50f;
    void Drive(CharacterBody3D actor,Vector3 target,float dt,bool leap) {
        // Nothing moves on ground that is not ready. A player does not have to wait for
        // a land that is only near, as an animal looking for its way has to.
        if(!Settled(Flat(actor.Position)) && !Land.Ready(Flat(actor.Position),16))return;
        var velocity=actor.Velocity;
        var planar=new Vector3(velocity.X,0,velocity.Z).MoveToward(target,27*dt);
        var next=Flat(actor.Position+planar*dt);
        if(!Dry(next)) {
            planar=Vector3.Zero;
            if(actor==Walker||actor==RideBody(me))Tell(Land.Continental?"Water too deep":Wilderness?"Edge of the valley":"Edge of the coastal trail",.55f);
        }
        float y=leap&&actor.IsOnFloor()?5.9f:actor.IsOnFloor()&&velocity.Y<=0?-.45f:velocity.Y-18*dt;
        actor.Velocity=new Vector3(planar.X,y,planar.Z);
        actor.MoveAndSlide();
        if(actor.Position.Y < -2.8f) { actor.Position=Surface(Flat(actor.Position),.15f);actor.Velocity=Vector3.Zero; }
    }
    internal (Node3D Actor, Vector3 Eye, int View) CameraAnchor() {
        var actor=RideBody(me)??Walker;
        Vector3 eye=actor.Position+Vector3.Up*(Mounted?2.68f:1.65f);
        return (actor,eye,Mounted?(lookBack?3:2):(shoulder?1:0));
    }
    internal Vector3 CameraLook(int view) => new(
        view!=0?Math.Clamp(pitch,-1.18f,.5f):pitch, yaw+(view==3?Mathf.Pi:0),0);
    // Share of the shoulder offset in use, and how far the camera is lifted.
    static readonly Vector2[] Shoulders={new(1,0),new(.45f,0),new(-.45f,0),new(-1,0),new(-1.5f,0),new(1,.9f),new(-1,.9f)};
    Vector2 shoulderNow=Shoulders[0],shoulderGoal=Shoulders[0];
    Vector3 lastEye;
    int lastShoulder;
    // The chase camera sits behind one shoulder. A boulder or a trunk just there
    // would bring it up against the player's back, so it slides over to where the
    // view is open. It never turns, because the player aims with it.
    Vector3 ClearView(Vector3 eye,int view,float back,float side) {
        var space=GetWorld3D().DirectSpaceState;
        // Free share of a line, past anything solid.
        float Free(Vector3 from,Vector3 to) {
            using var q=PhysicsRayQueryParameters3D.Create(from,to,7);
            var hit=space.IntersectRay(q);
            return hit.Count==0?1:from.DistanceTo((Vector3)hit["position"])/from.DistanceTo(to);
        }
        Vector3 End(Vector2 way)=>eye+Camera.Basis.Z*back+Camera.Basis.X*side*way.X+Vector3.Up*way.Y;
        Vector3 Place(Vector2 way) {
            var end=End(way);
            float free=Free(eye,end);
            return free<1?eye.Lerp(end,free*.89f):end;
        }
        // Another place has to show the whole player, and leave the middle of the
        // screen open for whatever the player points at.
        float Worth(Vector2 way) {
            var end=End(way);
            var beside=Camera.Basis.X*.34f;
            float free=Min(Free(eye,end),Min(Free(eye+beside,end+beside),Free(eye-beside,end-beside)));
            var at=eye.Lerp(end,free*.89f);
            if(Free(at,at-Camera.Basis.Z*(back*free+.6f))<1)free*=.5f;
            return free-.07f*Shoulders[0].DistanceTo(way);
        }
        // Keep the usual place while it is open. Then change only for a clear gain.
        var first=End(Shoulders[0]);
        if(Free(eye,first)>.8f && Free(first,first-Camera.Basis.Z*back)>=1)shoulderGoal=Shoulders[0];
        else {
            float best=Worth(shoulderGoal)+.12f;
            foreach(var way in Shoulders) {
                float worth=Worth(way);
                if(worth>best){best=worth;shoulderGoal=way;}
            }
        }
        // On foot, in the saddle and looking back are different views.
        bool cut=view!=lastShoulder || eye.DistanceTo(lastEye)>1.5f;
        lastEye=eye;lastShoulder=view;
        shoulderNow=cut?shoulderGoal:shoulderNow.MoveToward(shoulderGoal,5f/Engine.PhysicsTicksPerSecond);
        return Place(shoulderNow);
    }
    private void SetView(bool check) {
        var (actor,eye,view)=CameraAnchor();
        bool chase=view!=0;
        Camera.Rotation=CameraLook(view);
        Vector3 desired=eye;
        if(chase){
            // Parasaurs carry their tails high at speed. Give the rider a view
            // past the crest without tying camera height to the stride.
            float side=Mounted?(!lookBack?1.62f:.68f):.91f,back=Mounted?7.85f:3.85f;
            if(check)desired=ClearView(eye,view,back,side);
            else desired+=Camera.Basis.Z*back+Camera.Basis.X*side;
            desired.Y=Max(desired.Y,Land.Height(desired.X,desired.Z)+.26f);
        }
        Camera.Position=desired;
        traveler.Visible=shoulder && !Mounted && eye.DistanceTo(desired)>1.05f;
        bool visible=eye.DistanceTo(desired)>1.55f;
        if(!Survival)art.Visible=actor!=Dino||visible;
        foreach(var b in herd)if(b.Skin!=null)b.Skin.Visible=actor!=b.Body||visible;
    }
    public override void _PhysicsProcess(double delta) {
        if(shuttingDown)return;
        if(quitSignal || (stopPath!=null && Engine.GetPhysicsFrames()%10==0 && System.IO.File.Exists(stopPath))){
            RequestExit();return;
        }
        PollNetwork();
        if(AtTitle || Connecting || (IsPaused&&!Hosting&&!IsGuest) || (Dedicated&&players.Count==0))return;
        if(Land.Continental)StreamWorld();
        float dt=(float)delta;
        noticeLife-=dt;if(noticeLife<=0)Notice="";
        var move=IsPaused||Dedicated?Vector2.Zero:Input.GetVector("walk_a","walk_d","walk_w","walk_s");
        var wish=Facing*(-move.Y)+Facing.Cross(Vector3.Up)*move.X;
        // A measured pace for close quarters. Use the same analog input
        // the host already accepts. Sprint overrides the walk modifier.
        if(!Flying && Input.IsActionPressed("bridle") && !Input.IsActionPressed("run"))
            wish*=Mounted?1.30f/5.7f:Overloaded(me)?1f:1.35f/4.7f;
        var input=new InputState(wish.X,wish.Z,!IsPaused && Input.IsActionPressed("run"),jump,yaw,pitch,Aiming);
        jump=false;
        if(IsGuest){
            SendControl(input,dt);
            Interpolate(dt);
        } else {
            Seconds+=delta;
            me.Control=input;me.LastInput=Seconds;
            footing.Tick();
            MoveParty(dt);
            MoveHerd(dt);
            RiskTick(dt);
            foreach(var u in players.Values){u.PruneBelt();ResolveChop(u);ResolveJab(u);}
            if(Hosting){
                frameTime+=dt;
                if(frameTime>=.05f){frameTime=0;SendFrames();}
            }
            autosave+=delta;
            if(autosave>=30 && !IsTesting && !saveBlocked)SaveWorld();
        }
        if(Dedicated)return;
        PresentMeadow(dt);
        if(!Survival){
            art.SetGear(brackenPack.Gear,brackenPack.Items.GetValueOrDefault("timber"));
            art.Animate(delta,angleGlide,InjuryOf(DinoId)?.Stage??"well");
        }
        PresentDanger(dt);
        if(!Flying && !Mounted && (IsGuest || Walker.IsOnFloor()) && me.Skin.Footfall)audio.Step(false);
        if(RideHerd(me) is {} mount){
            if(mount.Skin.Footfall)audio.Step(true);
        }else if(!Survival && art.Footfall && (Mounted||DinoDistance<14))audio.Step(true);
        SetView(true);
        if(Flying){Hud.QueueRedraw();return;}
        if(HeldItem!="hammer" && (hammerChoice!=Tool.Explore||Hud.BuildOpen)){
            Hud.CloseBuild();ResetTool(Tool.Explore);
        }
        if(HeldItem!="hoe")heldHeight=null;
        ShowGear(dt);
        if(!IsPaused){
            Target();
            HandHint();
            if(Hud.SatchelOpen || Hud.BuildOpen){
                if(Hud.BuildOpen)Hud.QueueRedraw();
                marker.Visible=false;
                if(ghost!=null)ghost.Visible=false;
                return;
            }
            strokeDelay-=dt;
            if(press){
                if(Mode==Tool.Level){if(strokeDelay<=0)Act();}
                else if(Mode==Tool.Explore && HeldItem=="axe")Act();
                else press=false;
            }
        }
        Hud.QueueRedraw();
    }
    void UpdateObjective() {
        if(Survival)return;
        if(!IsGuest)foreach(var part in Stock.Parts)if(part.Site.Kind==Piece.StockGate&&part.Open) {
            var offset=part.Site.Local(Flat(Dino.Position));
            var before=part.Site.Local(previousFoot);
            if(Abs(offset.X)<.96f && before.Y*offset.Y<=0 && before.Y!=offset.Y && !seenPass){
                seenPass=true;passedGate=part;passedFrom=Sign(before.Y!=0?before.Y:-offset.Y);
            }
            if(seenPass&&passedGate==part&&!Finished){
                if(offset.Y*passedFrom < -1.3f) {
                    Finished=true;audio.Call();Tell("Crossing complete",3.2f);
                } else if(Abs(offset.X)>1.1f || offset.Y*passedFrom>.2f) seenPass=false;
            }
        }
        if(seenPass && (!Stock.Parts.Contains(passedGate)||!passedGate.Open||passedGate.Site.Kind!=Piece.StockGate))seenPass=false;
        previousFoot=Flat(Dino.Position);
        Goal= Finished ? "Explore the headland" :
            Stock.Parts.Any(p=>p.Site.Kind==Piece.StockGate&&p.Open) ? "Bring Bracken through the gate" :
            Stock.Parts.Any(p=>p.Site.Kind==Piece.StockGate) ? "Open the wide gate" :
            "Widen the gate for Bracken";
    }
    Segment passedGate;
    Vector2 previousFoot;
    static float EdgeDistance(Site site,Vector2 position) {
        return site.DistanceTo(position);
    }
    void Target() {
        HideSnap();ClearSelection();
        Focus=null;canRide=false;Hint="";Tip="";Valid=false;
        marker.Visible=false;
        if(ghost!=null)ghost.Visible=false;
        if(Hud.BuildOpen||Hud.SatchelOpen && Mode!=Tool.Explore)return;
        if(Mounted) {
            Tip="Alt   Walk     ·     Shift   Sprint     ·     E   Dismount     ·     F   Pack     ·     V   Rear view";
            return;
        }
        var origin=Camera.Position;
        var dir=-Camera.Basis.Z;
        var from=Flat(Walker.Position);
        bool building=Placing||Mode==Tool.Level;
        using var query=PhysicsRayQueryParameters3D.Create(origin,origin+dir*17,building?1u:23u);
        var hit=GetWorld3D().DirectSpaceState.IntersectRay(query);
        var at=hit.Count>0?(Vector3)hit["position"]:origin+dir*17;
        float reach=origin.DistanceTo(at)+.05f;
        if(building) {
            Aim=Flat(at);
            var relative=Aim-from;
            if(relative.Length()>9.6f||hit.Count==0) {
                Aim=from+Flat(dir).Normalized()*9.6f;
            }
            if(Mode==Tool.Level) {
                string issue=Stock.CanLevel(Aim,BrushRadius);
                Valid=issue==null;
                marker.ShowAt(Land,Aim,BrushRadius,Valid?new Color("96ffd3"):new Color("ff9c77"));
                Hint=issue??"Drag to level";
                Tip="Hold left click and drag to level";
                return;
            }
            var kind=Mode switch {
                Tool.Shelter=>Piece.Shelter,Tool.Wall=>Piece.Wall,Tool.Foundation=>Piece.Foundation,
                Tool.Floor=>Piece.Floor,Tool.Door=>Piece.Door,Tool.Roof=>Piece.Roof,Tool.Chest=>Piece.Chest,
                _=>Wide?Piece.StockGate:Piece.FootGate
            };
            Proposal=Stock.Snap(Aim,rotate,kind);
            int available=BuildBudget(me,Proposal);
            var error=Stock.Check(Proposal,available);
            Valid=error==null;
            bool siding=Stock.SidingAt(Proposal);
            if(ghostKind!=kind||ghostOkay!=Valid||ghost==null||ghostSiding!=siding){
                ghostSiding=siding;
                ghost?.QueueFree();ghostKind=kind;ghostOkay=Valid;
                var tint=Valid?new Color("72dabc96"):new Color("ff79579e");
                ghost=siding?Joinery.Model(kind,false,tint):Camp.Model(kind,false,tint);
                island.AddChild(ghost);
            }
            ghost.Visible=true;
            Camp.Pose(ghost,Proposal,Stock.HeightAt(Proposal));
            string pieceName=Mode switch {Tool.Shelter=>"Trail shelter",Tool.Gate=>Wide?"Wide gate":"Narrow gate",_=>Mode.ToString()};
            Hint=error??$"{pieceName}   ·   {Proposal.Cost} timber   ·   {available} available";
            Tip=Mode==Tool.Gate?"R   Rotate   ·   G   Width   ·   Right click   Pieces":"Click   Place   ·   R   Rotate   ·   Right click   Pieces";
            ShowSnap(Proposal,Valid);
            return;
        }
        if(hit.Count>0){
            var obj=hit["collider"].AsGodotObject();
            foreach(var piece in Stock.Parts)if(obj==piece.Body && EdgeDistance(piece.Site,from)<(Mode==Tool.Salvage?10.8f:5.8f))Focus=piece;
            canRide=!Survival&&!Down(DinoId)&&obj==Dino&&DinoDistance<4.7f;
        }
        // An open gate is usable even when the ray goes between the posts.
        foreach(var gate in Stock.Parts) {
            if(!gate.Open||!gate.Site.Opens||EdgeDistance(gate.Site,from)>(Mode==Tool.Salvage?10.8f:5.8f))continue;
            Vector2 a=gate.Site.Local(Flat(origin)), v=gate.Site.Local(Flat(origin+dir))-a;
            if(Abs(v.Y)<.001f)continue;
            float t=-a.Y/v.Y, y=origin.Y+t*dir.Y-gate.Y;
            if((Focus==null||Focus.Site.Kind!=Piece.Chest)&&t>.01f && t<reach && Abs(a.X+v.X*t)<gate.Site.Width*.5f+.1f && y>-.2f&&y<(gate.Site.IsGate?3.6f:2.15f)) {Focus=gate;reach=t;}
        }
        if(Mode==Tool.Salvage) {
            // The cursor can rest slightly in front of a snapped wall at ground level.
            // Match the actual snap cell, and only consider this fallback on a ground hit.
            if(Focus==null && hit.Count>0 && hit["collider"].AsGodotObject() is StaticBody3D body
                && body.CollisionLayer==1 && Flat(at).DistanceTo(from)<=9.65f) {
                float closest=1.01f;
                foreach(var piece in Stock.Parts){
                    var cell=Stock.Snap(Flat(at),piece.Site.Turned,piece.Site.Kind);
                    float separation=EdgeDistance(piece.Site,Flat(at));
                    if(cell==piece.Site && separation<closest){Focus=piece;closest=separation;}
                }
            }
            string blocked=Focus==null?"Aim at a timber piece":Stock.CanRemove(Focus);
            Valid=blocked==null;
            Hint=blocked??$"Recover {Focus.Site.Cost} timber   ·   {Focus.Site.Kind}";
            Tip="Click   Dismantle    ·    Right click   Pieces";
            return;
        }
        if(Focus?.Site.Kind==Piece.Chest){
            Hint="F   Open chest   ·   "+Cargo.Kg(Cargo.Weight(Focus.Items))+" / 300 kg";
            Tip="E   Open    ·    T   Transfer in inventory";
            return;
        }
        if(Focus?.Site.Kind==Piece.Door){
            Hint=Focus.Open?"E   Close door":"E   Open door";
            return;
        }
        if(TargetRecovery()||TargetMeadow(origin,dir,reach)) {Focus=null;canRide=false;return;}
        if(Focus!=null&&Focus.Site.IsGate) {
            Hint=(Focus.Open?"E   Close":"E   Open")+(HeldItem=="hammer"?
                (Focus.Site.Kind==Piece.FootGate?"        R   Widen":"        R   Narrow"):"        Hammer to refit");
        } else {
            // A close, unobstructed saddle can be reached from beside the animal.
            if(!Survival&&!Down(DinoId)&&!canRide && DinoDistance<4.4f) {
                using var check=PhysicsRayQueryParameters3D.Create(Walker.Position+Vector3.Up*1.5f,Dino.Position+Vector3.Up*1.7f,7);
                canRide=GetWorld3D().DirectSpaceState.IntersectRay(check).Count==0;
            }
            if(canRide){
                Hint=SeatId!=null?"Bracken has a rider":brackenPack.Gear=="saddle"?"E   Ride Bracken":"F   Equip Bracken";
                Tip="F   Gear and cargo";
            }
            else if(AtStockpile)Tip="Tab   Camp stockpile";

        }
    }
}
