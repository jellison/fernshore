using Godot;
using System;
using System.Linq;
using System.IO;
using System.Threading.Tasks;

public partial class Expedition {
    // Art capture only. Every prop, animal and landscape comes from this build.
    public async Task Landscapes(string dir){
        if(!IsTesting)throw new InvalidOperationException();
        var args=OS.GetCmdlineUserArgs();
        bool wide=args.Contains("--panorama");
        int which=int.TryParse(args.FirstOrDefault(a=>a.StartsWith("--plate="))?[8..],out var index)?index:-1;
        int num=0;
        Hud.Visible=false;ShowHud=false;
        foreach(int seed in new[]{417,932,17431,8017}){
            if(which>=0 && num/4!=which/4){num+=4;continue;}
            RenderingServer.RenderLoopEnabled=false;
            Rebuild(seed,true,"High wood");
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
                Pose(animal,at,Face((-right-forward*.38f).Normalized()));
                Pose(other,at+forward*7.3f-right*3.2f,Face((right-forward*.15f).Normalized()));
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
}
