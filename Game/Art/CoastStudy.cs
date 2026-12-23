using Godot;
using System;
using System.IO;
using static System.MathF;

// Inspect the uncluttered silhouette with the same actor used in a world.
// Reproduce a 60 fps exposure using two actual, independently posed 3D
// samples. No profiles, inputs, simulation state or reassigned rigs.
public partial class CoastStudy : Node3D
{
    public override async void _Ready()
    {
        try
        {
            string path=OS.GetEnvironment("FERNSHORE_SHOTS");
            if(string.IsNullOrWhiteSpace(path)) path=ProjectSettings.GlobalizePath("user://coast-study");
            Directory.CreateDirectory(path);
            bool sample=OS.GetEnvironment("FERN_SAMPLE")=="1";
            int single=int.TryParse(OS.GetEnvironment("FERN_TRACK"),out int track)?track:-1;
            int rate=int.TryParse(OS.GetEnvironment("FERN_RATE"),out int hz)?hz:60;
            int exposure=OS.GetEnvironment("FERN_SHARP")=="1"?1:2;
            GetViewport().Msaa3D=Viewport.Msaa.Disabled;
            Studio.Create(this);
            var camera=new Camera3D {Current=true,Fov=32,Near=.08f,Far=142};
            AddChild(camera);
            var zero=Time.GetTicksMsec();
            int saved=0;
            for(int shot=0;shot<4;shot++)
            {
                if(single<0 && shot>1 || single>=0 && shot!=single) continue;
                var origin=new CharacterBody3D();
                AddChild(origin);
                var beast=new BrackenVisual();
                var human=new WalkerVisual();
                var hunter=new RaptorVisual();
                origin.AddChild(shot==2?human:shot==3?hunter:beast);
                beast.SetGear(null,0); beast.SetRider(false);
                float z=shot==0?24:12;
                int frames=rate*(shot==0?6:shot==1?3:4);
                for (int n=-rate;n<frames;n++)
                {
                    float t=(float)n/rate;
                    float progress=Clamp((float)n/(frames-1),0,1);
                    float speed=shot switch {
                        0 => 4.3f+5.2f*Mathf.SmoothStep(1.74f,3.53f,t),
                        1 => 3.65f,
                        2 => 4.7f+2.8f*Mathf.SmoothStep(1.04f,2.61f,t),
                        _ => 6.65f
                    };
                    for(int sub=0;sub<exposure;sub++)
                    {
                        // Sample on either side of frame centre. Divide the
                        // longer gap so motion filters also see small steps.
                        int ticks=exposure==1?3:sub==0?2:1;
                        for(int j=0;j<ticks;j++)
                        {
                            float dt=1f/(rate*3);
                            z-=speed*dt;
                            origin.Position=new(0,.002f,z);
                            if(shot==2)human.Animate(dt,speed);
                            else if(shot==3)hunter.Pose(dt,speed,"chase",0);
                            else beast.Animate(dt,speed);
                        }
                        if (n<0 || sample && (n%(frames/8)!=0 || sub!=0)) continue;
                        float a=shot switch {0=>-.494f+.861f*progress,1=>.115f-.231f*progress,_=>-.43f+.66f*progress};
                        float distance=shot switch {0=>8.20f-.52f*Abs(a),1=>5.32f,2=>4.21f,_=>6.94f};
                        float height=shot switch {0=>1.61f,1=>1.155f,2=>.91f,_=>1.05f};
                        float center=shot switch {0=>.44f,1=>.165f,2=>-.10f,_=>.37f};
                        Vector3 mark=new(0,height,z+center);
                        camera.Position=mark+new Vector3(-Cos(a)*distance,.098f*distance,Sin(a)*distance);
                        camera.LookAt(mark);
                        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                        using var image=GetViewport().GetTexture().GetImage();
                        if(image.SaveJpg(Path.Combine(path,$"view-{saved:0000}.jpg"),.985f)!=Error.Ok)
                            throw new IOException("Review frame could not be saved.");
                        if(++saved%30==0 || sample) GD.Print($"Frame {saved} in {(Time.GetTicksMsec()-zero)/1000f:F2} s");
                    }
                }
                origin.Free();
                if(shot>1)beast.Free();
                if(shot!=2)human.Free();
                if(shot!=3)hunter.Free();
            }
            GD.Print($"Captured {saved} samples");
            Expedition.Quit(GetTree());
        }
        catch(Exception e){ GD.PrintErr("FAIL "+e);Expedition.Quit(GetTree(),1); }
    }
    static float Clamp(float x,float lo,float hi)=>Max(lo,Min(hi,x));
}
