using Godot;
using System;
using System.Linq;
using static System.MathF;

public enum Tool { Explore, Level, Wall, Gate, Salvage }

public partial class Expedition : Node3D
{
    public int Seed {get; private set;}=417;
    public Tool Mode {get; private set;}
    public Camp Stock {get; private set;}
    public bool Mounted {get; private set;}
    public bool Following {get; private set;}
    public bool IsPaused {get; private set;}
    public bool ShowHud=true;
    public bool Finished {get; private set;}
    public bool Blocked {get; private set;}
    public string Hint {get; private set;}="";
    public string Notice {get; private set;}="";
    public string Goal {get; private set;}="";
    public string Tip {get; private set;}="";
    public bool Valid {get; private set;}
    public bool Wide {get; private set;}
    public float DinoDistance=>Walker.GlobalPosition.DistanceTo(Dino.GlobalPosition);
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
    public Segment Focus {get;private set;}
    public Segment Starter {get;private set;}
    public Site Proposal {get;private set;}
    public Vector2 Aim {get;private set;}
    ParasaurVisual art;
    WalkerVisual traveler;
    CoastAudio audio;
    Node3D island,ghost;
    Marker marker;
    Piece? ghostKind;
    bool ghostOkay, rotate,press,canRide,jump,shoulder,lookBack;
    bool seenPass;
    float passedFrom;
    float pitch,yaw,noticeLife,stepWalk,stepDino,blockedTime,strokeDelay,angleGlide;
    float? heldHeight;
    Segment crossing;
    float crossingSide;
    public float Stamina=1f;
    public bool IsTesting {get;private set;}
    public override void _Ready()
    {
        GetTree().AutoAcceptQuit=false;
        Day.Create(this);
        AddChild(audio=new CoastAudio());
        var layer=new CanvasLayer();AddChild(layer);
        layer.AddChild(Hud=new FieldGuide {Game=this});
        Hud.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        DiscoverInputs();
        var args=OS.GetCmdlineUserArgs();
        IsTesting=args.Contains("--verify")||args.Contains("--shoot");
        foreach(string a in args) if(a.StartsWith("--seed=")&&int.TryParse(a[7..],out int testseed)) Seed=testseed;
        Rebuild(Seed);
        if(!IsTesting) Input.MouseMode=Input.MouseModeEnum.Captured;
        if(IsTesting)AddChild(new FieldCheck {Game=this});
    }

    static void DiscoverInputs()
    {
        void Bind(string name,Key key) {
            if(!InputMap.HasAction(name))InputMap.AddAction(name);
            InputMap.ActionAddEvent(name,new InputEventKey{PhysicalKeycode=key});
        }
        Bind("walk_w",Key.W);Bind("walk_s",Key.S);Bind("walk_a",Key.A);Bind("walk_d",Key.D);
        Bind("run",Key.Shift);
    }
    public Vector3 Surface(Vector2 p,float h=0)=>new(p.X, Land.Height(p.X,p.Y)+h,p.Y);
    public void Rebuild(int seed)
    {
        if(island!=null){RemoveChild(island);island.QueueFree();}
        Seed=seed;
        island=new Node3D{Name="Island"};AddChild(island);
        island.AddChild(Land=new Coast {Name="Coast"});Land.Generate(Seed);
        island.AddChild(Trees=new Flora {Name="Flora"});Trees.Populate(Seed,Land.Height,Land.Clear,Land.TrailDistance);
        island.AddChild(marker=new Marker {Visible=false});
        Mounted=Following=Finished=Blocked=seenPass=canRide=rotate=press=jump=shoulder=lookBack=false;
        crossing=null; crossingSide=0; ghost=null;ghostKind=null;Focus=null;
        Stamina=1f;stepDino=stepWalk=noticeLife=strokeDelay=blockedTime=angleGlide=0;
        Notice=Hint=Tip=""; Mode=Tool.Explore;Wide=false; heldHeight=null;
        Walker=Person("Walker",PlayerRadius,1.79f,8,23,new(0,8.3f));
        Walker.AddChild(traveler=new WalkerVisual{Visible=false});
        Dino=Person("Bracken",DinoRadius,2.38f,16,15,new(2.25f,1.6f));
        Dino.Rotation=new(0,1.94f,0);
        Dino.AddChild(art=new ParasaurVisual());
        island.AddChild(Camera=new Camera3D{Name="View",Near=.07f,Far=700,Fov=66,Current=true});
        pitch=-.075f; yaw=.065f;
        Stock=new Camp(island,Land,Trees,Occupied);
        Starter=Stock.Place(new Site(new(-2,-3),false,Piece.FootGate));
        foreach(int x in new[]{-5,-7,1})Stock.Place(new Site(new(x,-3),false,Piece.Wall));
        if(Starter==null)GD.PushError("Starter gate could not be placed");
        previousFoot=Flat(Dino.Position);passedGate=null;SetView(false);UpdateObjective();Hud.QueueRedraw();
        GD.Print($"COAST seed={Seed}  timber={Stock.TimberLeft}  structures={Stock.Parts.Count}");
    }

    private CharacterBody3D Person(string name,float radius,float height,uint layer,uint mask,Vector2 p)
    {
        var actor=new CharacterBody3D {Name=name,CollisionLayer=layer,CollisionMask=mask,
            FloorMaxAngle=.82f, FloorSnapLength=.56f, FloorConstantSpeed=true, FloorStopOnSlope=true,SafeMargin=.008f};
        island.AddChild(actor);
        actor.AddChild(new CollisionShape3D{Shape=new CapsuleShape3D {Radius=radius,Height=height},Position=new(0,height*.5f,0)});
        actor.Position=Surface(p,.04f);return actor;
    }
    public bool Occupied(Vector2 p,float r) {
        return (!Mounted && Flat(Walker.Position).DistanceTo(p)<r+PlayerRadius)
             || Flat(Dino.Position).DistanceTo(p)<r+DinoRadius;
    }
    public void Tell(string msg,float life=2.3f) {Notice=msg;noticeLife=life;}
    public void SetPause(bool pause) {
        IsPaused=pause; press=false;heldHeight=null;jump=false;Hud.Clearing=false;
        Input.MouseMode=pause?Input.MouseModeEnum.Visible:Input.MouseModeEnum.Captured;
        Hud.QueueRedraw();
    }
    private bool shuttingDown;
    public async void RequestExit(int status=0) {
        if(shuttingDown)return;
        shuttingDown=true;IsPaused=true;
        audio.StopAll();
        // Allow the sound mixer to release any active samples before unloading.
        ulong until=Time.GetTicksMsec()+150;
        do { await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame); }
        while(Time.GetTicksMsec()<until);
        GetTree().Quit(status);
    }
    public override void _Notification(int what) {
        if(what==NotificationWMCloseRequest && IsNodeReady()) RequestExit();
        if(what==NotificationApplicationFocusOut && !IsTesting && IsNodeReady()) SetPause(true);
    }
    public void SetTool(Tool tool) {
        if(Mounted && tool!=Tool.Explore){Tell("Dismount to build");return;}
        Mode=tool; heldHeight=null;press=Valid=false; if(ghost!=null)ghost.Visible=false;
        marker.Visible=false;
    }
    public void SetCamera(float y,float p) {yaw=y;pitch=p;SetView(true);}
    public override void _Input(InputEvent input)
    {
        if(shuttingDown)return;
        if(input is InputEventKey k && k.Pressed && !k.Echo) {
            var key=k.PhysicalKeycode==Key.None?k.Keycode:k.PhysicalKeycode;
            if(key==Key.H || key==Key.Escape) {
                if(!IsPaused && Mode!=Tool.Explore && key==Key.Escape)SetTool(Tool.Explore);
                else SetPause(!IsPaused);
                return;
            }
            if(IsPaused){Hud.HandleKey(key);return;}
            if(key==Key.F1){ShowHud=!ShowHud;Hud.QueueRedraw();}
            if(key==Key.M){audio.Muted=!audio.Muted;Tell(audio.Muted?"Sound off":"Sound on");}
            if(key==Key.F11) DisplayServer.WindowSetMode(DisplayServer.WindowGetMode()==DisplayServer.WindowMode.Fullscreen?DisplayServer.WindowMode.Windowed:DisplayServer.WindowMode.Fullscreen);
            if(key==Key.F)Order();
            if(key==Key.E)Use();
            if(key==Key.R) {
                if(Mode==Tool.Gate){Wide=!Wide;Valid=false;}
                else if(Focus!=null&&Focus.Site.Kind!=Piece.Wall&&!Mounted) Widen(Focus);
                else Tell("Face a gate to refit it");
            }
            if(key==Key.C) {if(Mounted)lookBack=!lookBack;else {shoulder=!shoulder; traveler.Rotation=new(0,yaw,0);}}
            if(key==Key.Space)jump=true;
            if(key==Key.Q && (Mode==Tool.Gate||Mode==Tool.Wall)){rotate=!rotate;Valid=false;}
            if(key>=Key.Key1 && key<=Key.Key5)SetTool((Tool)((int)key-(int)Key.Key1));
            if(key==Key.Home)Recall();
        }
        if(IsPaused)return;
        if(input is InputEventMouseMotion motion && Input.MouseMode==Input.MouseModeEnum.Captured){
            yaw-=motion.ScreenRelative.X*.0024f;
            pitch= Math.Clamp(pitch-motion.ScreenRelative.Y*.0024f,-1.32f,1.10f);
        }
        if(input is InputEventMouseButton b){
            if(b.ButtonIndex==MouseButton.Left) {
                press=b.Pressed;
                if(press)Act(); else heldHeight=null;
            }
            if(b.Pressed&&b.ButtonIndex==MouseButton.Right) SetTool(Tool.Explore);
            if(b.Pressed&&!Mounted && (b.ButtonIndex==MouseButton.WheelDown||b.ButtonIndex==MouseButton.WheelUp))
                SetTool((Tool)(((int)Mode+(b.ButtonIndex==MouseButton.WheelDown?1:4))%5));
        }
    }
    public void Order() {
        if(Mounted){Tell("Dismount to give an order");return;}
        Following=!Following;crossing=null;Blocked=false;blockedTime=0;
        if(Following)audio.Call();
        Tell(Following?"Bracken is following":"Bracken will wait here",1.6f);
    }
    public void Widen(Segment gate) {
        var reason=Stock.Refit(gate);
        if(reason!=null){Tell(reason);return;}
        audio.Place(); Tell(gate.Site.Kind==Piece.StockGate?"Wide opening   ·   −4 timber":"Narrow opening   ·   +4 timber");
    }
    public void Use() {
        if(Mounted){Ride(false);return;}
        if(Focus!=null&&Focus.Site.Kind!=Piece.Wall) {
            var error=Stock.Toggle(Focus);
            if(error!=null) Tell(error);else audio.Gate();
        } else if(canRide)Ride(true);
        else Tell("Approach Bracken or a gate",1.4f);
    }
    public void Ride(bool on) {
        if(on==Mounted)return;
        if(on){
            Mounted=true; Walker.CollisionLayer=0;Walker.CollisionMask=0;
            Walker.Velocity=Vector3.Zero;
            Following=Blocked=false;crossing=null; angleGlide=0;
            SetTool(Tool.Explore); yaw=Dino.Rotation.Y; pitch=-.22f;lookBack=false;Notice="";
        } else {
            Vector3? spot=null;
            for(int i=0;i<12;i++) {
                Vector2 p=Flat(Dino.Position)+Vector2.FromAngle(-Dino.Rotation.Y+i*Mathf.Tau/12)*2.1f;
                if(Dry(p)&&Stock.Passable(p,.45f)&&!Trees.Blocked(p.X,p.Y,.5f)&&Abs(Land.Height(p.X,p.Y)-Dino.Position.Y)<1.3f){
                    spot=Surface(p,.08f);break;
                }
            }
            if(spot==null){Tell("Find space to dismount");return;}
            Mounted=false; Walker.Position=spot.Value;Walker.CollisionLayer=8;Walker.CollisionMask=23;
            var facing=Walker.Position-Dino.Position;
            yaw=Atan2(facing.X,facing.Z);pitch=-.08f;lookBack=false;Notice="";
        }
        art.SetRider(on);SetView(true);
    }
    public bool Dry(Vector2 p) => Land.OnMap(p.X,p.Y)&&Land.Height(p.X,p.Y)>-.50f;
    void Recall() {
        Vector2? spot=null;
        for(int ring=0;ring<10 && !spot.HasValue;ring++) for(int i=0;i<24;i++) {
            var p=new Vector2(0,8)+Vector2.FromAngle(i*Mathf.Tau/24)*ring;
            if(!Occupied(p,1.2f)&&Stock.Passable(p,1.2f)&&Dry(p)&&!Trees.Blocked(p.X,p.Y,1.2f)){spot=p;break;}
        }
        if(spot==null)return;
        var a=Mounted?Dino:Walker;
        a.Position=Surface(spot.Value,.1f);a.Velocity=Vector3.Zero;pitch=-.06f;yaw=0;
        Tell("Back at the clearing");
    }
    void Drive(CharacterBody3D actor,Vector3 target,float dt,bool leap) {
        var velocity=actor.Velocity;
        var planar=new Vector3(velocity.X,0,velocity.Z).MoveToward(target,27*dt);
        var next=Flat(actor.Position+planar*dt);
        if(!Dry(next)) {
            planar=Vector3.Zero;
            if(actor==Walker||Mounted)Tell("Edge of the coastal trail",.55f);
        }
        float y=leap&&actor.IsOnFloor()?5.9f:actor.IsOnFloor()&&velocity.Y<=0?-.45f:velocity.Y-18*dt;
        actor.Velocity=new Vector3(planar.X,y,planar.Z);
        actor.MoveAndSlide();
        if(actor.Position.Y < -2.8f) { actor.Position=Surface(Flat(actor.Position),.15f);actor.Velocity=Vector3.Zero; }
    }
    private void SetView(bool check) {
        var actor=Mounted?Dino:Walker;
        Vector3 eye=actor.Position+Vector3.Up*(Mounted?2.68f:1.65f);
        bool chase=Mounted||shoulder;
        float camPitch=chase?Math.Clamp(pitch,-1.18f,.5f):pitch;
        Camera.Rotation=new(camPitch,yaw+(lookBack&&Mounted?Mathf.Pi:0),0);
        Vector3 desired=eye;
        if(chase){
            desired+=Camera.Basis.Z*(Mounted?7.85f:3.85f)+Camera.Basis.X*(Mounted?.68f:.91f);
            if(check) {
                using var q=PhysicsRayQueryParameters3D.Create(eye,desired,7);
                var hit=GetWorld3D().DirectSpaceState.IntersectRay(q);
                if(hit.Count!=0) desired=eye.Lerp((Vector3)hit["position"],.89f);
            }
            desired.Y=Max(desired.Y,Land.Height(desired.X,desired.Z)+.26f);
        }
        Camera.Position=desired;
        traveler.Visible=shoulder && !Mounted && eye.DistanceTo(desired)>1.05f;
        if(Mounted) art.Visible=eye.DistanceTo(desired)>1.55f;
        else art.Visible=true;
    }
    // Followers stage on the near side of an opening before passing its centre.
    // Keeping the chosen direction until clear prevents a left/right oscillation.
    Vector2 AimFollow(Vector2 pos,Vector2 leader) {
        if(crossing!=null) {
            if(!Stock.Parts.Contains(crossing)||crossing.Site.Local(leader).Y*crossingSide<=0||
                crossing.Site.Local(pos).Y*crossingSide>1.28f) crossing=null;
        }
        if(crossing==null) {
            float best=10;
            foreach(var part in Stock.Parts) {
                Site s=part.Site;
                if(s.Kind==Piece.Wall)continue;
                var a=s.Local(pos); var b=s.Local(leader);
                if(a.Y*b.Y>=0||Abs(a.Y)>11)continue;
                float cut=Mathf.Lerp(a.X,b.X,a.Y/(a.Y-b.Y));
                if(Abs(cut)>4.95f||Abs(cut)>best)continue;
                crossing=part;crossingSide=Sign(b.Y);best=Abs(cut);
            }
        }
        if(crossing==null)return leader;
        var g=crossing.Site;
        var local=g.Local(pos);
        float dir=local.Y*crossingSide;
        var normal=new Vector2(-g.Axis.Y,g.Axis.X)*crossingSide;
        if(!crossing.Open)return g.Xz-normal*2.96f;
        if(dir<-.7f&&Abs(local.X)>.42f)return g.Xz-normal*2.25f;
        return g.Xz+normal*(crossing.Gap>2*DinoRadius?1.66f:-1.14f);
    }
    public override void _PhysicsProcess(double delta) {
        if(IsPaused)return;
        float dt=(float)delta;
        noticeLife-=dt;if(noticeLife<=0)Notice="";
        var move=Input.GetVector("walk_a","walk_d","walk_w","walk_s");
        var wish=Facing*(-move.Y)+Facing.Cross(Vector3.Up)*move.X;
        bool running=Input.IsActionPressed("run") && move.Length()>.05f && Stamina>.018f;
        Stamina=Math.Clamp(Stamina+(running?-.11f:.18f)*dt,0,1);
        if(!Mounted)Drive(Walker,wish*(running?7.5f:4.7f),dt,jump);
        jump=false;
        Vector3 drive=Vector3.Zero;
        if(Mounted){
            if(wish.Length()>.05f){
                Dino.Rotation=new(0,Mathf.LerpAngle(Dino.Rotation.Y,Atan2(-wish.X,-wish.Z),1-Exp(-6*dt)),0);
                drive=wish*(running?10:5.7f);
            }
        }else if(Following) {
            Vector2 dest=AimFollow(Flat(Dino.Position),Flat(Walker.Position));
            Vector2 diff=dest-Flat(Dino.Position);
            float dist=diff.Length();
            float speed= Math.Clamp((dist-(crossing!=null?.08f:3.05f))*2.0f,0,crossing!=null?3.1f:7.8f);
            if(crossing!=null&&crossing.Gap<DinoRadius*2 && dist<.36f) {speed=0;Blocked=true;}
            else Blocked=blockedTime>.76f;
            if(speed>.08f){
                var d=diff.Normalized();drive=new(d.X*speed,0,d.Y*speed);
                Dino.Rotation=new(0,Mathf.LerpAngle(Dino.Rotation.Y,Atan2(-d.X,-d.Y),1-Exp(-5*dt)),0);
            }
        }
        Drive(Dino,drive,dt,false);
        float dinoSpeed=Flat(Dino.GetRealVelocity()).Length();
        blockedTime=drive.Length()>1&&dinoSpeed<.25f?blockedTime+dt:0;
        angleGlide=Mathf.Lerp(angleGlide,dinoSpeed,1-Exp(-10*dt));
        art.Animate(delta,angleGlide);
        if(shoulder && !Mounted){
            Vector2 stride=Flat(Walker.GetRealVelocity());
            float head=Mode==Tool.Explore && stride.Length()>.15f?Atan2(-stride.X,-stride.Y):yaw;
            traveler.Rotation=new Vector3(0,Mathf.LerpAngle(traveler.Rotation.Y,head,1-Exp(-16*dt)),0);
            traveler.Animate(delta, Walker.IsOnFloor()?stride.Length():0);
        }
        if(Walker.IsOnFloor()&&!Mounted){
            stepWalk+=Flat(Walker.GetRealVelocity()).Length()*dt;
            if(stepWalk>1.78f){stepWalk=0; audio.Step(false);}
        }
        stepDino+=dt*dinoSpeed;
        if(stepDino>2.65f){stepDino=0;if(Mounted||DinoDistance<14)audio.Step(true);}
        if(Mounted)Walker.Position=Dino.Position+Vector3.Up*2;
        SetView(true);
        Target(); UpdateObjective();
        strokeDelay-=dt;
        if(press && Mode==Tool.Level && strokeDelay<=0)Act();
        Hud.QueueRedraw();
    }
    void UpdateObjective() {
        foreach(var part in Stock.Parts)if(part.Site.Kind==Piece.StockGate&&part.Open) {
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
        var uv=site.Local(position);uv.X=Max(0,Abs(uv.X)-site.Width/2);return uv.Length();
    }
    void Target() {
        Focus=null;canRide=false;Hint="";Tip="";Valid=false;
        marker.Visible=false;
        if(ghost!=null)ghost.Visible=false;
        if(Mounted) {Tip="E   Dismount     ·     C   Rear view";return;}
        var origin=Camera.Position;
        var dir=-Camera.Basis.Z;
        var from=Flat(Walker.Position);
        bool building= Mode==Tool.Wall||Mode==Tool.Gate||Mode==Tool.Level;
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
                Tip="Hold left mouse to flatten     ·     Right click to exit";
                return;
            }
            var kind=Mode==Tool.Wall?Piece.Wall:Wide?Piece.StockGate:Piece.FootGate;
            Proposal=Stock.Snap(Aim,rotate,kind);
            var error=Stock.Check(Proposal);
            Valid=error==null;
            if(ghostKind!=kind||ghostOkay!=Valid||ghost==null){
                ghost?.QueueFree();ghostKind=kind;ghostOkay=Valid;
                ghost=Camp.Model(kind,false,Valid?new Color(.33f,1,.76f,.59f):new Color(1,.29f,.12f,.62f));
                island.AddChild(ghost);
            }
            ghost.Visible=true;
            Camp.Pose(ghost,Proposal,Stock.HeightAt(Proposal));
            Hint=error??((Mode==Tool.Wall?"Timber wall":Wide?"Wide gate":"Narrow gate")+"   ·   "+Proposal.Cost+" timber");
            Tip=Mode==Tool.Gate?"Click to place    ·    Q   Rotate    ·    R   Width":"Click to place    ·    Q   Rotate";
            return;
        }
        if(hit.Count>0){
            var obj=hit["collider"].AsGodotObject();
            foreach(var piece in Stock.Parts)if(obj==piece.Body && EdgeDistance(piece.Site,from)<(Mode==Tool.Salvage?10.8f:5.8f))Focus=piece;
            canRide=obj==Dino&&DinoDistance<4.7f;
        }
        // An open gate is usable even when the ray goes between the posts.
        foreach(var gate in Stock.Parts) {
            if(!gate.Open||gate.Site.Kind==Piece.Wall||EdgeDistance(gate.Site,from)>(Mode==Tool.Salvage?10.8f:5.8f))continue;
            Vector2 a=gate.Site.Local(Flat(origin)), v=gate.Site.Local(Flat(origin+dir))-a;
            if(Abs(v.Y)<.001f)continue;
            float t=-a.Y/v.Y, y=origin.Y+t*dir.Y-gate.Y;
            if(t>.01f && t<reach && Abs(a.X+v.X*t)<2.1f && y>-.2f&&y<3.6f) {Focus=gate;reach=t;}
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
            Valid=Focus!=null;
            Hint=Valid?"Recover "+Focus.Site.Cost+" timber":"Aim at a timber piece";
            Tip="Click to dismantle     ·     Right click to exit";
            return;
        }
        if(Focus!=null&&Focus.Site.Kind!=Piece.Wall) {
            Hint=(Focus.Open?"E   Close":"E   Open")+(Focus.Site.Kind==Piece.FootGate?"        R   Widen":"        R   Narrow");
        } else {
            // A close, unobstructed saddle can be reached from beside the animal.
            if(!canRide && DinoDistance<4.4f) {
                using var check=PhysicsRayQueryParameters3D.Create(Walker.Position+Vector3.Up*1.5f,Dino.Position+Vector3.Up*1.7f,7);
                canRide=GetWorld3D().DirectSpaceState.IntersectRay(check).Count==0;
            }
            if(canRide)Hint="E   Ride Bracken";
            else if(Blocked)Hint=crossing!=null&&crossing.Gap<DinoRadius*2?"Bracken needs a wider opening":"Bracken is blocked";
        }
    }
    void Act() {
        if(Mounted)return;
        if(Mode==Tool.Explore){Use();return;}
        if(Mode==Tool.Level)strokeDelay=.14f;
        if(!Valid){Tell(Hint,1);return;}
        if(Mode==Tool.Level){
            heldHeight??=Land.Height(Aim.X,Aim.Y);
            Land.Level(Aim,BrushRadius,heldHeight.Value);
            Trees.GroundChanged(Aim,BrushRadius);
            audio.Level();
        } else if(Mode==Tool.Salvage) {
            if(Focus==null)return;
            Tell("Recovered "+Focus.Site.Cost+" timber",1.25f);
            Stock.Remove(Focus);Focus=null;audio.RemovePiece();
        } else if(Stock.Place(Proposal)!=null)audio.Place();
        Valid=false;
    }
}
