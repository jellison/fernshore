using Godot;
using System;

public partial class Expedition
{
    internal const Key FlightKey=Key.F3;
    // Every build offers flight while the world is being explored and tuned.
    // Set this to false to limit it to the editor and to runs that ask for it.
    const bool FlightForEveryone=true;
    internal bool FlightEnabled {get;private set;}
    internal bool Flying {get;private set;}
    internal float FlightSpeed=>Input.IsActionPressed("run")?96:Input.IsActionPressed("bridle")?5:24;
    Vector3 flightSavePoint;
    Godot.Environment walkingEnvironment;
    float walkingFar;

    void StartFlight()
    {
        if(!CanSwitch){Tell("Flight is available in solo play");return;}
        if(Mounted){Tell("Dismount before flying");return;}
        Flying=true;
        Notice="";
        jump=press=aimHeld=false;
        heldHeight=null;
        HideSnap();
        marker.Visible=false;
        if(ghost!=null)ghost.Visible=false;
        if(handGear!=null)handGear.Visible=false;
        me.StepEnd=0;
        Walker.Velocity=Vector3.Zero;
        flightSavePoint=Walker.Position;
        ShowHorizon(Flat(Walker.Position));
        Hud.QueueRedraw();
    }

    // The haze stays as close as it is on foot until there is something behind
    // it. That takes a moment, and flight does not wait for it.
    const float FlightView=1450;
    internal bool HazeLifted {get;private set;}
    void ShowHorizon(Vector2 eye)
    {
        if(Coast.Mountainous || !Land.Continental || !Land.UpdateHorizon(eye,HazeLifted?FlightView:0) || HazeLifted)return;
        var lens=GetViewport().GetCamera3D();
        walkingEnvironment=lens.Environment;
        walkingFar=lens.Far;
        var env=(Godot.Environment)Camera.Environment.Duplicate();
        env.FogDepthBegin=60;
        env.FogDepthEnd=FlightView;
        lens.Environment=env;
        lens.Far=1600;
        HazeLifted=true;
    }

    void StopFlight()
    {
        if(!Flying)return;
        Flying=false;
        if(Land.Continental)
        {
            if(HazeLifted)
            {
                var lens=GetViewport().GetCamera3D();
                lens.Environment=walkingEnvironment;
                lens.Far=walkingFar;
                walkingEnvironment=null;
                HazeLifted=false;
            }
            Land.ClearHorizon();
        }
        pitch=Math.Clamp(pitch,-1.32f,1.10f);
        Hud.QueueRedraw();
    }

    bool CanLand(Vector2 p)
    {
        if(!Land.OnMap(p.X,p.Y) || !ClearFor(me,p,.48f) || HunterOccupies(p,.48f))return false;
        float y=Land.Height(p.X,p.Y);
        if(y<.05f)return false;
        // Reject a cliff edge or an abrupt cut from the leveling tool.
        return !Land.Steep(p,.48f,.875f);
    }

    void LandFlight()
    {
        var at=Flat(Walker.Position);
        // Prefer the exact point below the player. A trunk or another
        // animal may occupy it, so try a few steps around it as well.
        for(int i=0;i<=48;i++)
        {
            var p=at+Vector2.FromAngle(i*2.399963f)*(.5f*MathF.Sqrt(i));
            if(!CanLand(p))continue;
            Walker.Position=Surface(p,.045f);
            Walker.Velocity=Vector3.Zero;
            Walker.ResetPhysicsInterpolation();
            StopFlight();
            SetView(false);
            Tell("Landed");
            return;
        }
        Tell($"No clear ground below   ·   Fly over land and press {FlightKey}");
    }

    bool FlightInput(InputEvent input)
    {
        if(IsPaused)return false;
        if(input is InputEventKey {Pressed:true,Echo:false} k)
        {
            var key=k.PhysicalKeycode==Key.None?k.Keycode:k.PhysicalKeycode;
            if(key==FlightKey && FlightEnabled && !Hud.BuildOpen && !Hud.SatchelOpen)
            {
                if(Flying)LandFlight();else StartFlight();
                return true;
            }
            if(key is Key.F1 or Key.F11 or Key.M or Key.F5 or Key.V or Key.Escape)return false;
        }
        return Flying && input is not InputEventMouseMotion;
    }

    void Fly(Vector3 wish,float dt)
    {
        wish.Y=Input.GetAxis("flight_down","flight_up");
        var p=Walker.Position+wish.LimitLength()*FlightSpeed*dt;
        float edge=Land.Continental?Coast.CoordinateLimit-2:110;
        p.X=Math.Clamp(p.X,-edge,edge);
        p.Z=Math.Clamp(p.Z,-edge,edge);
        float floor=Math.Max(0,Land.Height(p.X,p.Z));
        p.Y=Math.Clamp(p.Y,floor+.12f,Land.Continental?600:105);
        Walker.Position=p;
        ShowHorizon(Flat(p));
        // Saves load on foot, even when an autosave occurs high over open sea.
        if(CanLand(Flat(p)))flightSavePoint=Surface(Flat(p),.045f);
    }
}
