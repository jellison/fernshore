using Godot;
using System;
using System.Collections.Generic;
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
        map.SavePng(Path.Combine(folder,$"map-{Coast.Look}-{seed}.png"));
        if(OS.GetCmdlineUserArgs().Contains("--inlets"))GD.Print("MAP "+Land.Inlets().Replace("\n","\nMAP "));
        if(OS.GetEnvironment("PEAKS_SPOTS") is {Length:>0} t)
        {
            var q=t.Split(',').Select(float.Parse).ToArray();
            GD.Print("MAP "+Land.Outlooks(q[0],q[1],q[2]>0).Replace("\n","\nMAP "));
        }
        if(OS.GetEnvironment("PEAKS_ROUTE") is {Length:>0} w)
        {
            var q=w.Split(',').Select(int.Parse).ToArray();
            GD.Print("MAP "+Land.Route(q[0],q[1],q[2]).Replace("\n","\nMAP "));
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
        (sun.ShadowNormalBias,sun.ShadowBias)=(2.2f,.09f);
        sun.LightColor=on?new Color("ff9d62"):new Color("ffe0b7");
        sun.LightEnergy=on?.62f:.76f;
        sun.Basis=Basis.LookingAt(on?new Vector3(.68f,-.30f,.88f):new Vector3(.69f,-1.1f,.33f),Vector3.Up);
    }

    bool ShowPeaks(bool wait)
    {
        if(!Coast.Mountainous)return true;
        var lens=GetViewport().GetCamera3D();
        if(lens!=null && lens!=Camera && lens.Name=="RenderView" && lens.Far<Camera.Far){lens.Far=Camera.Far;lens.Environment=Camera.Environment;}
        return Land.UpdateFar(Flat(Walker.Position),wait);
    }

    // Views as name:x,z,yaw,pitch[,fov[,mode]] with yaw in degrees from north,
    // clockwise. Mode r shows the ranger from behind, m adds Mosscrest.
    internal async System.Threading.Tasks.Task PeaksViews(string folder)
    {
        RenderingServer.RenderLoopEnabled=false;
        Rebuild((int)Setting("PEAKS_SEED",11209),true,"Peaks");OpenCamp();
        SetPause(true);Hud.Visible=false;
        LoadMosscrest();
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
            if(Coast.Mountainous)Evening(mode.Contains('d'));
            if(Coast.Mountainous)Camera.Environment.FogDensity=1/Mathf.Lerp(1250,2500,Mathf.SmoothStep(20,330,Walker.Position.Y));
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
            mosscrest.Visible=mode.Contains('m');
            if(mosscrest.Visible)Pose(at+Turned(turn,N(10,3),N(11,-4)),turn+Mathf.DegToRad(N(12,-60)),"Stand",.4f);
            Camera.Position=eye;
            RenderingServer.RenderLoopEnabled=true;
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            using var image=GetViewport().GetTexture().GetImage();
            image.SavePng(Path.Combine(folder,name+".png"));
            RenderingServer.RenderLoopEnabled=false;
            GD.Print($"VIEW {name} ground={Walker.Position.Y:0} {Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame):0} primitives {Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame):0} calls, {Trees.Trunks} trees near and {Land.FarWoods} far, far squares {Land.FarCount}, ready after {clock.ElapsedMilliseconds} ms");
        }
        RenderingServer.RenderLoopEnabled=true;
    }

    static Vector2 Turned(float turn,float right,float back){var v=new Basis(Vector3.Up,turn)*new Vector3(right,0,back);return new(v.X,v.Z);}

    // The concept model, read straight from its folder so that no build carries it.
    Node3D mosscrest;AnimationPlayer mosscrestClips;
    void LoadMosscrest()
    {
        AddChild(mosscrest=new Node3D{Visible=false});
        string file=ProjectSettings.GlobalizePath("res://").PathJoin("../Concepts/Mosscrest/Mosscrest.glb");
        var reader=new GltfDocument();var state=new GltfState();
        if(reader.AppendFromFile(file,state)!=Error.Ok)return;
        var model=(Node3D)reader.GenerateScene(state);
        model.RotateY(Mathf.Pi);mosscrest.AddChild(model);
        foreach(var node in model.FindChildren("*","MeshInstance3D",true,false))
            if(node is MeshInstance3D mesh){mesh.Layers=3;mesh.ExtraCullMargin=3;Inkwood.Apply(mesh,.05f);}
        mosscrestClips=(AnimationPlayer)model.FindChildren("*","AnimationPlayer",true,false)[0];
        mosscrestClips.CallbackModeProcess=AnimationMixer.AnimationCallbackModeProcess.Manual;
    }
    void Pose(Vector2 at,float heading,string clip,float when)
    {
        if(mosscrestClips==null)return;
        mosscrest.Position=Surface(at,-.03f);mosscrest.Rotation=new(0,heading,0);
        mosscrestClips.Play(clip);mosscrestClips.Seek(when,true);
    }

    // PEAKS_PATH is x,z;x,z;... walked at PEAKS_PACE m/s, one PNG a frame.
    // PEAKS_LOOK is yaw,pitch at the end, eased in over the last third.
    internal async System.Threading.Tasks.Task PeaksFilm(string folder)
    {
        RenderingServer.RenderLoopEnabled=false;
        Rebuild((int)Setting("PEAKS_SEED",11209),true,"Peaks");OpenCamp();
        SetPause(true);Hud.Visible=false;
        var way=OS.GetEnvironment("PEAKS_PATH").Split(';').Select(t=>{var q=t.Split(',').Select(float.Parse).ToArray();return new Vector2(q[0],q[1]);}).ToArray();
        var look=OS.GetEnvironment("PEAKS_LOOK").Split(',').Select(float.Parse).ToArray();
        float pace=Setting("PEAKS_PACE",7),linger=Setting("PEAKS_LINGER",4),length=0;
        for(int i=1;i<way.Length;i++)length+=way[i].DistanceTo(way[i-1]);
        const float dt=1/30f;
        int frames=(int)((length/pace+linger)/dt),every=(int)Setting("PEAKS_EVERY",1);
        Vector2 On(float s)
        {
            for(int i=1;i<way.Length;i++)
            {
                float d=way[i].DistanceTo(way[i-1]);
                if(s<=d || i==way.Length-1)return way[i-1].Lerp(way[i],Mathf.Min(1,s/d));
                s-=d;
            }
            return way[0];
        }
        Vector2 Smooth(float s){var sum=Vector2.Zero;for(int i=-6;i<=6;i++)sum+=On(Mathf.Clamp(s+i,0,length));return sum/13;}
        float Level(Vector2 p){float y=0;for(int i=-2;i<=2;i++)for(int j=-2;j<=2;j++)y+=Land.Height(p.X+i*1.2f,p.Y+j*1.2f);return y/25;}
        Camera.Fov=66;
        float height=float.NaN,yaw=0;
        for(int n=0;n<frames;n++)
        {
            float s=n*dt*pace;
            // Slow to a stop at the top.
            float end=length-pace*1.0f;
            if(s>end)s=end+pace*1.0f*(1-Mathf.Exp(-(s-end)/(pace*1.0f)));
            var at=Smooth(s);var ahead=Smooth(Mathf.Min(length,s+3));var behind=Smooth(Mathf.Max(0,s-3));
            var d=(ahead-behind).Normalized();
            float heading=Mathf.Atan2(-d.X,-d.Y);
            Walker.Position=Surface(at,.03f);
            StreamWorld(true);ShowPeaks(true);
            if(n==0){Evening(OS.GetCmdlineUserArgs().Contains("--dusk"));yaw=heading;}
            float speed=(Smooth(Mathf.Min(length,s+.25f))-at).Length()/.25f*pace*Mathf.Clamp((length-s)/pace,0,1);
            traveler.Visible=true;float turn=Mathf.SmoothStep(.62f,.95f,n/(float)frames);
            traveler.Rotation=new(0,Mathf.LerpAngle(heading,-Mathf.DegToRad(look[0]),Mathf.SmoothStep(.86f,.97f,n/(float)frames)),0);traveler.Animate(dt,speed);
            yaw=Mathf.LerpAngle(yaw,Mathf.LerpAngle(heading,-Mathf.DegToRad(look[0]),turn),.035f);
            float target=Level(at);
            height=float.IsNaN(height)?target:Mathf.Lerp(height,target,.10f);
            var back=new Basis(Vector3.Up,yaw)*new Vector3(1.1f,0,Mathf.Lerp(5.6f,6.6f,turn));
            var eye=new Vector3(at.X,height+Mathf.Lerp(2.5f,3.1f,turn),at.Y)+back;
            eye.Y=Mathf.Max(eye.Y,Level(new(eye.X,eye.Z))+1.1f);
            Camera.Position=n==0?eye:Camera.Position.Lerp(eye,.35f);
            Camera.Rotation=new(Mathf.DegToRad(Mathf.Lerp(look.Length>2?look[2]:4,look[1],turn)),yaw,0);
            Camera.Environment.FogDensity=1/Mathf.Lerp(1250,2500,Mathf.SmoothStep(20,330,Walker.Position.Y));
            if(n%every!=0)continue;
            RenderingServer.RenderLoopEnabled=true;
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            if(n==0)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            using var image=GetViewport().GetTexture().GetImage();
            image.SaveJpg(Path.Combine(folder,$"{n/every:0000}.jpg"),.95f);
            RenderingServer.RenderLoopEnabled=false;
        }
        GD.Print($"FILM {frames} frames over {length:0} m, climbed {Land.Height(On(length).X,On(length).Y)-Land.Height(way[0].X,way[0].Y):0} m");
        RenderingServer.RenderLoopEnabled=true;
    }

    // The same route on foot, with real keys and the game's own physics. PEAKS_ROUTE
    // is a file from the walkability check. Without a display it only reports.
    internal async System.Threading.Tasks.Task PeaksHike(string folder)
    {
        bool film=DisplayServer.GetName()!="headless";
        if(film)RenderingServer.RenderLoopEnabled=false;
        Rebuild((int)Setting("PEAKS_SEED",11209),true,"Peaks");OpenCamp();
        var way=System.IO.File.ReadAllText(OS.GetEnvironment("PEAKS_ROUTE")).Split(';').Select(t=>{var q=t.Split(',').Select(float.Parse).ToArray();return new Vector2(q[0],q[1]);}).ToArray();
        int next=(int)(Setting("PEAKS_FROM",0)/2.32f),first=next,last=Math.Min(way.Length-1,(int)(Setting("PEAKS_TO",99999)/2.32f));
        var look=(OS.GetEnvironment("PEAKS_LOOK") is {Length:>0} l?l:"0,0,2").Split(',').Select(float.Parse).ToArray();
        Walker.Position=Surface(way[next],.05f);Walker.Velocity=Vector3.Zero;StreamWorld(true);ShowPeaks(true);
        SetPause(false);Hud.Visible=false;shoulder=true;
        float yawNow=float.NaN,height=0,most=-99,walked=0;int frame=0,shot=0,stuck=0,since=0,done=-1,linger=(int)Setting("PEAKS_LINGER",120);
        var before=Walker.Position;double began=Seconds;var hold=Walker.Position;int held=0;
        if(film){Evening(false);Camera.Fov=66;}
        Input.ActionPress("walk_w");if(film)Input.ActionPress("run");
        while(done<0 || frame<done+linger)
        {
            if(film){await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
            else await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            frame++;
            var at=Flat(Walker.Position);
            walked+=at.DistanceTo(Flat(before));before=Walker.Position;most=Mathf.Max(most,Walker.Position.Y);
            while(next<last && at.DistanceTo(way[next])<(film?2.6f:1.3f)){next++;since=frame;}
            if(next==last && at.DistanceTo(way[last])<1.6f && done<0){done=frame;Input.ActionRelease("walk_w");}
            var to=way[next]-at;
            if(done<0)SetCamera(Face(to),-.05f);
            if(me.Hp<100 || me.Deaths>0)me.Hp=100;
            if(frame%90==0)
            {
                if(done<0 && hold.DistanceTo(Walker.Position)<1.2f){held++;jump=true;if(held%3==1)GD.Print($"HIKE held up at ({at.X:0.0},{at.Y:0.0}) {Walker.Position.Y:0} m on the way to ({way[next].X:0},{way[next].Y:0})");}
                hold=Walker.Position;
            }
            if(frame-since>(film?450:900) && done<0){stuck++;GD.Print($"HIKE stuck at ({at.X:0.0},{at.Y:0.0}) {Walker.Position.Y:0} m, set down at the next point");next=Math.Min(last,next+1);Walker.Position=Surface(way[next],.05f);since=frame;}
            if(!film){if(frame%3600==0)GD.Print($"HIKE {next} of {last}, {Walker.Position.Y:0} m");continue;}
            ShowPeaks(false);
            // A quieter camera than the one for play.
            float turn=done<0?0:Mathf.SmoothStep(0,60,frame-done);
            float goal=Mathf.LerpAngle(Face(way[Math.Min(last,next+4)]-at),-Mathf.DegToRad(look[0]),turn);
            yawNow=float.IsNaN(yawNow)?goal:Mathf.LerpAngle(yawNow,goal,.045f);
            float target=Walker.Position.Y;height=frame==1?target:Mathf.Lerp(height,target,.14f);
            var eye=new Vector3(at.X,height+2.3f,at.Y)+new Basis(Vector3.Up,yawNow)*new Vector3(1.1f,0,5.2f);
            eye.Y=Mathf.Max(eye.Y,Land.Height(eye.X,eye.Z)+1.0f);
            Camera.Position=eye;Camera.Rotation=new(Mathf.DegToRad(Mathf.Lerp(look[2],look[1],turn)),yawNow,0);
            Camera.Environment.FogDensity=1/Mathf.Lerp(1250,2500,Mathf.SmoothStep(20,330,Walker.Position.Y));
            traveler.Visible=true;
            RenderingServer.RenderLoopEnabled=true;
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            using var image=GetViewport().GetTexture().GetImage();
            image.SaveJpg(Path.Combine(folder,$"{shot++:0000}.jpg"),.95f);
            RenderingServer.RenderLoopEnabled=false;
        }
        Input.ActionRelease("walk_w");Input.ActionRelease("run");
        GD.Print($"HIKE {way[first]} to {way[last]}: {walked:0} m walked in {Seconds-began:0} s, up to {most:0} m, set down {stuck} times, held up {held} times, stands at {Walker.Position}");
        RenderingServer.RenderLoopEnabled=true;
    }

    // What the ground material draws, seen from straight above with everything else
    // hidden. PEAKS_OLD_GROUND=1 measures the material from before the grass.
    internal async System.Threading.Tasks.Task PeaksCensus()
    {
        RenderingServer.RenderLoopEnabled=false;
        Rebuild(11209,true,"Peaks");SetPause(true);Hud.Visible=false;
        bool old=OS.GetEnvironment("PEAKS_OLD_GROUND")!="";
        Land.Census(old);
        int[] tops={35,100,200,300,400,900};
        var seen=new long[tops.Length,3];var spots=new int[tops.Length];
        var random=new Random(7);
        int each=(int)Setting("PEAKS_EACH",14);
        Camera.Projection=Camera3D.ProjectionType.Orthogonal;Camera.Size=90;
        var where=new List<Vector2>();
        for(int tries=0;tries<20000 && spots.Any(n=>n<each);tries++)
        {
            var p=new Vector2(random.Next(-700,3300),random.Next(-300,3000));
            float y=Land.Height(p.X,p.Y);
            if(y<4)continue;
            int band=Array.FindIndex(tops,t=>y<t);
            if(spots[band]>=each || where.Any(q=>q.DistanceTo(p)<95))continue;
            spots[band]++;where.Add(p);
        }
        foreach(var at in where)
        {
            Walker.Position=Surface(at,.04f);StreamWorld(true);
            traveler.Visible=false;
            foreach(var node in island.FindChildren("*","GeometryInstance3D",true,false).Cast<GeometryInstance3D>())
                node.Visible=Land.IsGround(node);
            Camera.Position=new(at.X,Walker.Position.Y+400,at.Y);Camera.Rotation=new(-Mathf.Pi/2,0,0);Camera.Far=1200;
            RenderingServer.RenderLoopEnabled=true;
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            using var image=GetViewport().GetTexture().GetImage();
            RenderingServer.RenderLoopEnabled=false;
            int wide=image.GetWidth(),tall=image.GetHeight();float metre=90f/tall;
            if(at==where[0])image.SavePng(OS.GetEnvironment("FERNSHORE_SHOTS")+(old?"/census-old.png":"/census.png"));
            for(int j=1;j<tall;j+=3)for(int i=(wide-tall)/2;i<(wide+tall)/2;i+=3)
            {
                float y=Land.Height(at.X+(i-wide*.5f)*metre,at.Y+(j-tall*.5f)*metre);
                if(y<2)continue;
                var c=image.GetPixel(i,j);float top=Mathf.Max(c.R,Mathf.Max(c.G,c.B));
                if(top<.3f)continue;
                seen[Array.FindIndex(tops,t=>y<t),c.G>=top?0:c.R>=top?1:2]++;
            }
        }
        for(int b=0;b<tops.Length;b++)
        {
            double all=Math.Max(1,seen[b,0]+seen[b,1]+seen[b,2]);
            GD.Print($"CENSUS {(old?"before":"after")} {(b==0?2:tops[b-1])} to {tops[b]} m: grass {100*seen[b,0]/all:0.0} %, bare {100*seen[b,1]/all:0.0} %, snow {100*seen[b,2]/all:0.0} %  ({all:0} samples, {spots[b]} squares of 90 m)");
        }
        RenderingServer.RenderLoopEnabled=true;
    }
}
