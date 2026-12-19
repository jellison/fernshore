using Godot;
using System;
using System.IO;
using System.Linq;

public partial class Expedition
{
    // A disposable seed 417 live ride. Set --fixed-fps 30 and --ride-take
    // to record. --ride-test exercises the identical inputs without a display.
    async void RideTake(string[] args)
    {
        bool record=args.Contains("--ride-take"), sample=args.Contains("--sample-take");
        var output=OS.GetEnvironment("FERNSHORE_SHOTS");
        try
        {
            if(!IsTesting || Seed!=417) throw new InvalidOperationException("Use a disposable seed 417 coast.");
            if(record)
            {
                if(DisplayServer.GetName()=="headless" || string.IsNullOrWhiteSpace(output))
                    throw new InvalidOperationException("Recording needs a display and FERNSHORE_SHOTS.");
                Directory.CreateDirectory(output);
                if(Directory.EnumerateFiles(output,"frame*.jpg").Any())
                    throw new IOException("Use a new output folder.");
                // Capture-only software-rendering budget. Restrict the shadow
                // map and distant foliage in this temporary world. Terrain,
                // collision, the rider and all animation use the live game.
                GetViewport().Msaa3D=Viewport.Msaa.Disabled;
                RenderingServer.DirectionalShadowAtlasSetSize(2048,true);
                var light=GetNode<DirectionalLight3D>("MorningSun");
                light.DirectionalShadowMode=DirectionalLight3D.ShadowMode.Orthogonal;
                light.DirectionalShadowMaxDistance=28;
                foreach(var child in Trees.GetChildren())
                    if(child is MultiMeshInstance3D m)
                    {
                        bool detail=m.VisibilityRangeEnd>0;
                        var batch=m.Multimesh;
                        int count=0;
                        for(int i=0;i<batch.InstanceCount;i++){
                            var pose=batch.GetInstanceTransform(i);
                            var pos=pose.Origin;
                            if(pos.X>(detail?30:72)||pos.X<(detail?-12:-32)
                                ||pos.Z<(detail?-24:-38)||pos.Z>(detail?31:67))continue;
                            if(i!=count) batch.SetInstanceTransform(count,pose);
                            count++;
                        }
                        batch.VisibleInstanceCount=count;
                    }
            }
            ShowHud=false;
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            var side=new Camera3D {Fov=35,Near=.08f,Far=450};
            island.AddChild(side);
            const int frames=120;
            int saved=0;
            for(int take=0;take<2;take++)
            {
                // The only staged movement is the starting mark. Both takes use
                // regular mount acceleration, collision, stamina and seat state.
                Dino.Position=Surface(take==0?new(11.5f,-14.65f):new(6.5f,-8.25f),.04f);
                Dino.Velocity=Vector3.Zero;
                Dino.Rotation=Vector3.Up*Mathf.Pi;
                if(!Mounted) Ride(true);
                SetCamera(Mathf.Pi,-.22f);
                if(take==0) side.MakeCurrent(); else Camera.MakeCurrent();
                Input.ActionRelease("walk_w");
                for(int frame=-18;frame<frames;frame++)
                {
                    if(frame==-9){Input.ActionPress("bridle");Input.ActionPress("walk_w");}
                    if(frame==28)Input.ActionRelease("bridle");
                    if(frame==53)Input.ActionPress("run");
                    if(frame==95)Input.ActionRelease("run");
                    bool draw=record && frame>=0 && (!sample || frame is 0 or 26 or 43 or 54 or 60 or 69 or 91 or 102 or 119);
                    if(record)RenderingServer.RenderLoopEnabled=draw;
                    await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    if(frame<0)continue;
                    var pos=Dino.Position;
                    float speed=Flat(Dino.GetRealVelocity()).Length();
                    if(!Mounted || !art.Visible || !pos.IsFinite() || !Camera.GlobalTransform.IsFinite())
                        throw new InvalidOperationException($"Lost ride at frame {frame}");
                    if(frame is 21 or 48 or 84 or 118)
                    {
                        GD.Print($"Ride {take} f{frame}   {speed:F2} m/s   {pos}   {Stamina:F3} endurance");
                        if(Mathf.Abs(speed-(frame==21?1.3f:frame==84?10f:5.7f))>.25f)
                            throw new InvalidOperationException("Unexpected pace on the trail.");
                    }
                    if(!draw)continue;
                    if(take==0)
                    {
                        float a=.45f-.84f*frame/(frames-1);
                        var center=pos+new Vector3(0,1.86f,-.70f+.86f*Mathf.Sin(2*a));
                        side.Position=center+new Vector3(-9.4f*Mathf.Cos(a),1.45f,9.4f*Mathf.Sin(a));
                        side.LookAt(center);
                    }
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    using var img=GetViewport().GetTexture().GetImage();
                    int index=take*frames+frame;
                    if(img.SaveJpg(System.IO.Path.Combine(output,$"frame{index:000}.jpg"),.988f)!=Error.Ok)
                        throw new IOException("Could not write ride frame.");
                    if(++saved%30==0)GD.Print($"Ride frames {saved}");
                }
            }
            GD.Print($"PASS ride · profile and mounted view · {saved} frames recorded");
            RequestExit();
        }
        catch(Exception e){GD.PrintErr("FAIL ride "+e);RequestExit(1);}
        finally
        {
            if(record)RenderingServer.RenderLoopEnabled=true;
            foreach(var action in new[]{"walk_w","run","bridle"}) Input.ActionRelease(action);
        }
    }
}
