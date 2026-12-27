using Godot;
using System;
using System.Linq;
using System.IO;
using System.Threading.Tasks;

public partial class Expedition {
    // A wiki build only needs a few stills from each study. Run the same
    // staging steps but skip the other renders and file writes.
    static bool WantsPhoto(string name){
        var selection=OS.GetCmdlineUserArgs().FirstOrDefault(a=>a.StartsWith("--photos=",StringComparison.Ordinal));
        return selection==null || selection[9..].Split(',').Contains(name);
    }

    // Art capture only. Every prop, animal and landscape comes from this build.
    public async Task Landscapes(string dir){
        if(!IsTesting)throw new InvalidOperationException();
        var args=OS.GetCmdlineUserArgs();
        bool wide=args.Contains("--panorama");
        bool cover=args.Contains("--cover");
        int which=int.TryParse(args.FirstOrDefault(a=>a.StartsWith("--plate="))?[8..],out var index)?index:-1;
        int num=0;
        Hud.Visible=false;ShowHud=false;
        foreach(int seed in new[]{417,932,17431,8017}){
            if(which>=0 && num/4!=which/4){num+=4;continue;}
            RenderingServer.RenderLoopEnabled=false;
            // Keep the title's original glade and framing when new worlds
            // change. The grazer still uses the current Bracken model.
            if(cover)Rebuild(seed,true,"High wood",valley:true);
            else Rebuild(seed,true,"High wood");
            StageWildlife();
            SetPause(false);await Step(4);SetPause(true);
            var view=new Camera3D{Fov=46,Near=.06f,Far=550};
            island.AddChild(view);view.MakeCurrent();
            foreach(var obj in patchArt)obj.Visible=false;
            foreach(var b in herd)b.Body.Visible=false;
            hunter.Visible=false;
            var mark=Land.Landing;
            for(int j=0;j<4;j++,num++){
                if(which>=0 && num!=which)continue;
                var forward=Vector2.Up.Rotated(.56f+Mathf.Pi*.5f*j);
                var right=new Vector2(-forward.Y,forward.X);
                var at=mark+right*2.6f;
                var animal=herd[0];var other=herd[1];
                animal.Body.Visible=true;other.Body.Visible=true;
                void Pose(Beast b,Vector2 p,float angle){
                    b.Body.Position=Surface(p,.04f);b.Body.Rotation=new(0,angle,0);
                    b.Skin.Animate(.1f,0,"well");
                }
                if(cover){
                    // Keep the crest and eyes clear of the title and save list.
                    animal.Body.Hide();
                    other.Skin.Posture("graze");
                    Pose(other,at+right*.28f,Face((-right-forward*.53f).Normalized()));
                    for(int i=0;i<16;i++)other.Skin.Animate(.05f,0,"well");
                }else{
                    Pose(animal,at,Face((-right-forward*.38f).Normalized()));
                    Pose(other,at+forward*7.3f-right*3.2f,Face((right-forward*.15f).Normalized()));
                }
                var target=Surface(mark,1.72f);
                view.Position=Surface(mark-forward*8.1f,1.23f);
                view.LookAt(target);
                if(wide){
                    animal.Body.Visible=other.Body.Visible=false;
                    view.Position=Surface(mark-forward*51,57);
                    view.LookAt(Surface(mark));
                }
                RenderingServer.RenderLoopEnabled=true;
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var picture=GetViewport().GetTexture().GetImage();
                picture.SaveJpg(Path.Combine(dir,$"Glade{num:00}.jpg"),.984f);
                RenderingServer.RenderLoopEnabled=false;
            }
        }
        RenderingServer.RenderLoopEnabled=true;
    }

    // Same seed, cameras and actor marks across art revisions. Only the first
    // two views use player input. The remaining views are posed, as in Landscapes.
    public async Task WoodlandArt(string folder) {
        if(!IsTesting)throw new InvalidOperationException();
        RenderingServer.RenderLoopEnabled=false;
        Rebuild(11209,true,"Art check",valley:true);
        StageWildlife();
        var start=Land.Landing;
        SetPause(false);
        SetCamera(0,-.13f);
        await Step(10);
        async Task Frame(string name){
            if(!WantsPhoto(name))return;
            RenderingServer.RenderLoopEnabled=true;
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            using var image=GetViewport().GetTexture().GetImage();
            if(image.SaveJpg(Path.Combine(folder,name+".jpg"),.977f)!=Error.Ok)
                throw new IOException("Could not write "+name);
            GD.Print($"Photo {name}  {Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame)} primitives  {Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame)} calls");
            RenderingServer.RenderLoopEnabled=false;
        }
        if(OS.GetCmdlineUserArgs().Contains("--walk-in")){
            // Continuous third-person play, using the untouched spawn and AI.
            bool sample=OS.GetCmdlineUserArgs().Contains("--sample-take");
            Tap(Key.V);
            Input.ActionPress("walk_w");
            for(int i=0;i<180;i++){
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                float turn=Mathf.SmoothStep(0,1,(i-34)/93f);
                SetCamera(1.12f*turn,-.14f-.10f*turn);
                if(i==133)Input.ActionRelease("walk_w");
                if(!sample || i%24==0)await Frame($"Walk{i:000}");
            }
            RenderingServer.RenderLoopEnabled=true;
            return;
        }
        await Frame("Landing");
        Tap(Key.V);
        Input.ActionPress("walk_w");
        await Step(118);
        Input.ActionRelease("walk_w");
        await Frame("Explorer");
        SetPause(true);
        Hud.Visible=false;
        var view=new Camera3D{Fov=46,Near=.06f,Far=550};
        island.AddChild(view);
        view.MakeCurrent();
        async Task Look(string name,Vector2 from,float height,Vector2 at,float focus){
            view.Position=Surface(from,height);
            view.LookAt(Surface(at,focus));
            await Frame(name);
        }
        var spot=Flat(Walker.Position);
        await Look("Finch",spot+new Vector2(.67f,-2.1f),1.52f,spot,1.18f);
        traveler.Hide();
        foreach(var patch in patchArt)patch.Hide();
        foreach(var b in herd)b.Body.Hide();
        hunter.Hide();
        var animal=herd[1];
        animal.Body.Show();
        animal.Body.Position=Surface(start+new Vector2(1.63f,-1.2f),.03f);
        animal.Body.Rotation=new Vector3(0,1.28f,0);
        animal.Skin.Posture("alert");
        for(int i=0;i<20;i++)animal.Skin.Animate(.05f,0,"well");
        traveler.Show();
        Walker.Position=Surface(start+new Vector2(-1.52f,2.4f),.02f);
        traveler.Rotation=new Vector3(0,-.56f,0);
        for(int i=0;i<30;i++)traveler.Animate(.05,0);
        await Look("Reedcrest",start+new Vector2(.05f,6.8f),1.61f,start,1.55f);
        animal.Body.Hide();
        hunter.Show();
        hunter.Position=Surface(start+new Vector2(1.38f,-.27f),.012f);
        hunter.Rotation=new Vector3(0,1.92f,0);
        raptor.Pose(.05f,0,"warning",.58f);
        await Look("Firecrest",start+new Vector2(-.57f,6.42f),1.09f,start+new Vector2(.22f,0),1.2f);
        traveler.Hide();
        hunter.Hide();
        foreach(var b in herd){
            b.Body.Show();
            var index=b.State.Pattern;
            b.Body.Position=Surface(start+new Vector2((index-1.5f)*3.95f,(index%2)*2),.03f);
            b.Body.Rotation=new Vector3(0,2.62f,0);
            b.Skin.Animate(.05f,0,"well");
        }
        await Look("Herd",start+new Vector2(0,15),2.32f,start,1.81f);
        foreach(var b in herd)b.Body.Hide();
        for(int i=0;i<4;i++){
            var bearing=Vector2.Up.Rotated(1.57f*i);
            var center=start+bearing*18;
            await Look("Wood"+i,center-bearing*7,1.74f,center,1.29f);
        }
        RenderingServer.RenderLoopEnabled=true;
    }

    async Task ContinentPictures(Vector2 shore,Vector2 outward)
    {
        string dir=OS.GetEnvironment("FERNSHORE_CONTINENT_SHOTS");
        if(string.IsNullOrEmpty(dir))return;
        Directory.CreateDirectory(dir);
        // Debug overview at 12 m per pixel. The gold marker is the landing.
        using var map=Image.CreateEmpty(1200,900,false,Image.Format.Rgb8);
        var deep=new Color("174059");var shoal=new Color("4f9b99");
        var green=new Color("265345");var ridge=new Color("b7be83");
        for(int z=0;z<900;z++)
        for(int x=0;x<1200;x++){
            int dx=x-600,dz=z-450;
            float h=Land.DistantHeight((int)Land.Landing.X+dx*12,(int)Land.Landing.Y+dz*12);
            var color=h<=0?shoal.Lerp(deep,-h/9):h<1.2f?new Color("e3d9b1"):green.Lerp(ridge,h/28);
            map.SetPixel(x,z,(dx*dx+dz*dz) switch {<20=>new Color("ffce50"),<40=>new Color("142129"),_=>color});
        }
        map.SavePng(Path.Combine(dir,"Continents.png"));
        if(DisplayServer.GetName()=="headless")return;
        SetPause(true);Hud.Visible=false;
        RenderingServer.RenderLoopEnabled=true;
        async Task Capture(string name,float side,float back,float height){
            Camera.Position=Surface(shore-outward*back,height);
            Camera.LookAt(Surface(shore+outward.Orthogonal()*side));
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            using var picture=GetViewport().GetTexture().GetImage();
            picture.SavePng(Path.Combine(dir,name+".png"));
        }
        await Capture("Shore",33,13,5);
        await Capture("Tide",-26,10,1.65f);
        RenderingServer.RenderLoopEnabled=false;
        Hud.Visible=true;SetPause(false);
    }
}
