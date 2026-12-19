using System;
using System.IO;
using System.Linq;
using Godot;

public partial class Expedition
{
    // Repeatable movement and encounter review using a temporary seed.
    // The starting marks, encounter and gear are staged. The ordinary input,
    // AI, collision, stamina, attack and dodge systems run throughout.
    async void TrailTake(string[] args)
    {
        bool record=args.Contains("--trail-take"), sample=args.Contains("--sample-take");
        string output=OS.GetEnvironment("FERNSHORE_SHOTS");
        string single=OS.GetEnvironment("FERN_TRACK");
        var lens=new Camera3D {Fov=34,Near=.08f,Far=440};
        island.AddChild(lens);
        int saved=0;
        try
        {
            if(!IsTesting || Seed!=417)throw new InvalidOperationException("Use the temporary coast.");
            if(record){
                if(DisplayServer.GetName()=="headless" || string.IsNullOrEmpty(output))throw new InvalidOperationException("Recording requires a display and FERNSHORE_SHOTS.");
                Directory.CreateDirectory(output);
                if(Directory.EnumerateFiles(output,"field*.jpg").Any())throw new IOException("Use an empty directory.");
                CaptureBudget();
            }
            ShowHud=false;
            shoulder=true;
            lens.MakeCurrent();
            void Place(CharacterBody3D actor,float x,float z,float angle)
            {
                actor.Position=Surface(new(x,z),.02f);
                actor.Velocity=Vector3.Zero;
                actor.Rotation=Vector3.Up*angle;
                actor.ResetPhysicsInterpolation();
            }
            void Walk(bool slow)
            {
                Input.ActionPress("walk_w");
                if(slow)Input.ActionPress("bridle");
            }
            void Release(){
                foreach(string a in new[]{"walk_w","bridle","run"})Input.ActionRelease(a);
            }
            static void Check(bool ok,string name){if(!ok)throw new InvalidOperationException(name);}
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            for(int shot=0;shot<4;shot++)
            {
                Release();
                if(shot==0){
                    Place(Walker,11.5f,-14.65f,0);
                    SetCamera(Mathf.Pi,-.15f);
                }else if(shot==1){
                    // A committed charge. Step to the side just before takeoff.
                    Place(Walker,11.5f,-5.75f,0);
                    Place(hunter,11.5f,-17.7f,Mathf.Pi);
                    Hunt.Pos=new(hunter.Position);
                    Hunt.Angle=Mathf.Pi;
                    Hunt.Target=PlayerId;
                    Hunt.Misses=0;
                    State("warning",1.19f);
                    SetCamera(0,-.12f);
                }else if(shot==2){
                    Place(hunter,spawnSamples[0].X,spawnSamples[0].Y,0);
                    Hunt.Pos=new(hunter.Position);
                    State("distracted",30);
                    Place(Dino,1.1f,14.3f,.15f);
                    Place(Walker,7.04f,2.31f,0);
                    SetCamera(0,-.16f);
                    // Keep a clear view of the four individually marked coats.
                    for(int n=0;n<herd.Count;n++){
                        var b=herd[n];
                        float x=8.4f+3.35f*(n%2);
                        float z=-3.42f-(n/2)*7.08f+(n%2)*4.4f;
                        Place(b.Body,x,z,Mathf.Pi+.14f-.28f*n);
                        b.State.Pos=new(b.Body.Position);b.State.Angle=b.Body.Rotation.Y;
                        b.State.Mood="graze";b.State.Timer=14+2*n;
                    }
                }else{
                    for(int n=0;n<herd.Count;n++){
                        var b=herd[n];
                        b.Body.Position=b.State.Home.Vec();
                        b.State.Pos=b.State.Home;
                    }
                    var tide=herd[1];
                    Place(tide.Body,11.5f,-14.65f,Mathf.Pi);
                    tide.State.Pos=new(tide.Body.Position);
                    tide.State.Angle=Mathf.Pi;
                    FinishTame(tide,"Contented");
                    tide.State.Pack.Gear="saddle";
                    Check(Seat(me,true,tide)==null,"Tide mount");
                    SetCamera(Mathf.Pi,-.19f);
                    lens.MakeCurrent();
                }
                bool jumped=false,dodged=false,recovered=false;
                string state="";
                const int count=135;
                for(int i=-15;i<count;i++)
                {
                    if(shot==0 || shot==3){
                        if(i==-9)Walk(true);
                        if(i==(shot==3?33:30))Input.ActionRelease("bridle");
                        if(i==(shot==3?64:60))Input.ActionPress("run");
                        if(i==92 && shot==0)jump=true;
                        if(i==99 && shot==3)Input.ActionRelease("run");
                    }
                    if(shot==1 && DodgeCooldown<=0 && Hunt.Mode=="windup" && Hunt.Time<.155f){
                        // The faster charge can turn for a second leap within this take.
                        SetCamera(Face(Flat(hunter.Position-Walker.Position)),-.12f);
                        Input.ActionPress("walk_a");DodgeKey();Input.ActionRelease("walk_a");dodged=true;
                    }
                    if(shot==2 && i==0)Walk(true);
                    if(shot==2 && i==64)Release();
                    bool draw=record && i>=0 && (single.Length==0||single==shot.ToString()) &&
                       (!sample || i is 0 or 17 or 30 or 46 or 57 or 63 or 70 or 77 or 83 or 88 or 91 or 97 or 101 or 109 or 120 or 134);
                    if(record)RenderingServer.RenderLoopEnabled=draw;
                    await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    if(i<0)continue;
                    float t=i/(count-1f);
                    if(shot==0 || shot==3){
                        var body=shot==0?Walker:herd[1].Body;
                        if(!body.IsOnFloor())jumped=true;
                        if(i is 24 or 56 or 86 or 130){
                            float actual=Flat(body.GetRealVelocity()).Length();
                            float want=shot==0?(i==24?1.35f:i==56?4.7f:7.5f):(i==24?1.3f:i==86?10f:5.7f);
                            GD.Print($"{(shot==0?"Player":"Tide")} at f{i}   {actual:F2} m/s");
                            Check(Mathf.Abs(actual-want)<.32f,"Travel obstructed");
                        }
                    }else if(shot==1){
                        if(state!=Hunt.Mode){
                            state=Hunt.Mode;
                            GD.Print($"Utahraptor f{i}   {state}   {hunter.Position}   HP {Health}");
                            if(state=="recover")recovered=true;
                        }
                    }
                    if(!draw)continue;
                    if(shot==0){
                        Vector3 body=Walker.Position;
                        float y=Land.Height(body.X,body.Z);
                        float a=.66f-1.09f*t;
                        var mark=new Vector3(body.X,y+.95f+.49f*(body.Y-y),body.Z+.15f);
                        float radius=4.02f+.74f*Mathf.SmoothStep(.59f,.75f,t);
                        lens.Position=mark+new Vector3(-radius*Mathf.Cos(a),.33f,radius*Mathf.Sin(a));
                        lens.LookAt(mark);
                    }else if(shot==1){
                        var pos=hunter.Position;
                        float approach=Mathf.SmoothStep(.29f,.53f,t);
                        float angle=.39f-.62f*t-.32f*approach;
                        float radius=6.49f+approach*2.45f;
                        Vector3 mark=pos+new Vector3(-.76f*approach,1.22f-.32f*approach,-.32f+approach*1.84f);
                        mark.Z=Mathf.Min(mark.Z,-6.61f);
                        lens.Position=mark+new Vector3(-radius*Mathf.Cos(angle),1.03f+approach*.81f,radius*Mathf.Sin(angle));
                        lens.LookAt(mark);
                    }else if(shot==2){
                        var pos=herd[0].Body.Position;
                        Vector3 mark=pos+new Vector3(1.07f,1.38f,-.36f);
                        float a=.75f-.41f*t;
                        lens.Position=mark+new Vector3(-11.5f*Mathf.Cos(a),3f-1.68f*t,11.5f*Mathf.Sin(a));
                        lens.LookAt(mark);
                    }else{
                        var pos=herd[1].Body.Position;
                        float angle=.41f-.67f*t;
                        Vector3 mark=pos+new Vector3(0,2.01f,-.36f+.5f*Mathf.Sin(angle));
                        float radius=8.84f+.41f*Mathf.Sin(Mathf.Pi*t);
                        lens.Position=mark+new Vector3(-radius*Mathf.Cos(angle),1.05f,radius*Mathf.Sin(angle));
                        lens.LookAt(mark);
                    }
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    using var img=GetViewport().GetTexture().GetImage();
                    if(img.SaveJpg(Path.Combine(output,$"field{shot*count+i:000}.jpg"),.985f)!=Error.Ok)throw new IOException("Frame write failed.");
                    if(++saved%45==0)GD.Print($"Captured {saved}");
                }
                if(shot==0)Check(jumped && Walker.IsOnFloor(),"Jump or landing missing");
                if(shot==1)Check(recovered && dodged && Health==100,"Failed dodge or missed recovery");
                if(shot==2)Check(herd[0].State.Mood=="alert","Missing alert response");
                if(shot==3)Check(Mounted && RideHerd(me)==herd[1],"Lost the new mount");
            }
            Release();
            GD.Print($"PASS  Player, jump, pursuit, evasion, grazing, alert and riding Tide. {saved} frames recorded.");
            RequestExit();
        }
        catch(Exception e){GD.PrintErr("FAIL trail "+e);RequestExit(1);}
        finally{
            if(record)RenderingServer.RenderLoopEnabled=true;
            foreach(var a in new[]{"walk_w","run","bridle","walk_a"})Input.ActionRelease(a);
        }
    }
}
