using Godot;
using System;
using System.IO;
using System.Linq;

// PROTOTYPE. Stills and clips of the mountain looks. See World/PeaksDemo.cs.
public partial class Expedition
{
    internal void PeaksMap(string folder)
    {
        int seed=int.Parse(OS.GetEnvironment("PEAKS_SEED") is {Length:>0} s?s:"11209");
        Rebuild(seed,true,"Peaks");
        var clock=System.Diagnostics.Stopwatch.StartNew();
        float metres=float.Parse(OS.GetEnvironment("PEAKS_METRES") is {Length:>0} m?m:"8");
        var at=OS.GetEnvironment("PEAKS_AT") is {Length:>0} a?new Vector2(float.Parse(a.Split(',')[0]),float.Parse(a.Split(',')[1])):Land.Landing;
        using var map=Land.PeaksMap(at,1200,metres);
        map.SavePng(Path.Combine(folder,$"map-{Coast.Peaks}-{seed}.png"));
        if(OS.GetCmdlineUserArgs().Contains("--inlets"))GD.Print("MAP "+Land.Inlets().Replace("\n","\nMAP "));
        if(OS.GetEnvironment("PEAKS_SPOTS") is {Length:>0} t)
        {
            var q=t.Split(',').Select(float.Parse).ToArray();
            GD.Print("MAP "+Land.Outlooks(q[0],q[1],q[2]>0).Replace("\n","\nMAP "));
        }
        GD.Print($"MAP {seed} {clock.ElapsedMilliseconds} ms");
    }

    static float Setting(string name,float normal)=>OS.GetEnvironment(name) is {Length:>0} s?float.Parse(s,System.Globalization.CultureInfo.InvariantCulture):normal;

    void OpenPeaks(Godot.Environment env,ShaderMaterial sky)
    {
        Land.FarFlora=Trees;Trees.FarSeed=Seed;
        sky.SetShaderParameter("mountain",true);
        env.FogMode=Godot.Environment.FogModeEnum.Exponential;
        env.FogDensity=1/1250f;
        Camera.Far=9000;
        Evening(OS.GetCmdlineUserArgs().Contains("--dusk"));
    }

    // There is no clock in the game. This turns the one fixed morning into one
    // fixed evening, for a picture.
    void Evening(bool on)
    {
        RenderingServer.GlobalShaderParameterSet("dusk",on?1f:0f);
        RenderingServer.GlobalShaderParameterSet("evening",on?new Vector3(.52f,.335f,.40f):Vector3.One);
        var env=Camera.Environment;
        env.FogLightColor=on?new Color(.270f,.275f,.385f):new Color(.462f,.612f,.606f);
        env.AmbientLightColor=on?new Color("8d86b4"):new Color("bfcee0");
        env.AmbientLightEnergy=on?.24f:.328f;
        var sun=GetNode<DirectionalLight3D>("MorningSun");
        sun.LightColor=on?new Color("ff9d62"):new Color("ffe0b7");
        sun.LightEnergy=on?.62f:.76f;
        sun.Basis=Basis.LookingAt(on?new Vector3(.68f,-.30f,.88f):new Vector3(.69f,-1.1f,.33f),Vector3.Up);
    }

    bool ShowPeaks(bool wait)
    {
        var lens=GetViewport().GetCamera3D();
        if(lens!=null && lens!=Camera && lens.Name=="RenderView" && lens.Far<Camera.Far){lens.Far=Camera.Far;lens.Environment=Camera.Environment;}
        return Land.UpdateFar(Flat(Walker.Position),wait);
    }

    // Views as name:x,z,yaw,pitch[,fov[,mode]] with yaw in degrees from north,
    // clockwise. Mode r shows the ranger from behind, m adds Mosscrest.
    internal async System.Threading.Tasks.Task PeaksViews(string folder)
    {
        RenderingServer.RenderLoopEnabled=false;
        Rebuild((int)Setting("PEAKS_SEED",11209),true,"Peaks");
        SetPause(true);Hud.Visible=false;
        foreach(var text in OS.GetEnvironment("PEAKS_VIEWS").Split(';',StringSplitOptions.RemoveEmptyEntries))
        {
            var name=text.Split(':')[0];var v=text.Split(':')[1].Split(',');
            float N(int i,float normal)=>v.Length>i && v[i]!=""?float.Parse(v[i],System.Globalization.CultureInfo.InvariantCulture):normal;
            string mode=v.Length>5?v[5]:"";
            float turn=-Mathf.DegToRad(N(2,0)),tilt=Mathf.DegToRad(N(3,0)),raise=N(6,1.65f);
            var at=new Vector2(N(0,0),N(1,0));
            Walker.Position=Surface(at,.04f);Walker.Velocity=Vector3.Zero;
            var clock=System.Diagnostics.Stopwatch.StartNew();
            StreamWorld(true);ShowPeaks(true);
            Evening(mode.Contains('d'));
            Camera.Environment.FogDensity=1/Mathf.Lerp(1250,2500,Mathf.SmoothStep(20,330,Walker.Position.Y));
            Camera.Fov=N(4,62);
            Camera.Rotation=new(tilt,turn,0);
            var eye=Walker.Position+Vector3.Up*raise;
            traveler.Visible=mode.Contains('r');
            if(traveler.Visible)
            {
                traveler.Rotation=new(0,turn+Mathf.DegToRad(N(7,14)),0);
                for(int i=0;i<30;i++)traveler.Animate(.05,0);
                eye=Walker.Position+Vector3.Up*(1.5f+raise*.4f)+new Basis(Vector3.Up,turn)*new Vector3(N(8,1.5f),0,N(9,5.4f));
                eye.Y=Mathf.Max(eye.Y,Land.Height(eye.X,eye.Z)+.9f);
            }
            if(eye.Y<raise)eye.Y=raise;
            Camera.Position=eye;
            RenderingServer.RenderLoopEnabled=true;
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            using var image=GetViewport().GetTexture().GetImage();
            image.SavePng(Path.Combine(folder,name+".png"));
            RenderingServer.RenderLoopEnabled=false;
            GD.Print($"VIEW {name} ground={Walker.Position.Y:0} {Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame):0} primitives {Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame):0} calls, far squares {Land.FarCount}, ready after {clock.ElapsedMilliseconds} ms");
        }
        RenderingServer.RenderLoopEnabled=true;
    }
}
