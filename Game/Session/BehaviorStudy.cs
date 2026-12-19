using Godot;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

public partial class Expedition {
    // Disposable staging only. The real movement controller, order checks,
    // collision and animation run at 60 Hz. Capture the rendered view at 30 Hz.
    public async Task BehaviorStudy(string folder){
        if(!IsTesting)throw new InvalidOperationException();
        bool sample=OS.GetCmdlineUserArgs().Contains("--sample");
        bool stills=OS.GetCmdlineUserArgs().Contains("--stills");
        int frame=0;
        async Task Draw(string file){
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            using var img=GetViewport().GetTexture().GetImage();
            string path=Path.Combine(folder,file);
            var result=file.EndsWith(".png")?img.SavePng(path):img.SaveJpg(path,.983f);
            if(result!=Error.Ok)throw new IOException(path);
        }
        try {
            RenderingServer.RenderLoopEnabled=false;
            StagePassage(417,3);
            var gate=Stock.Parts[0];
            Stock.Toggle(gate);
            await Step(8);OrderGroup();await Step(180);
            Expect(BlockedAdvice=="Widen the gate","Three animals are waiting at the foot gate");
            if(stills){
                Walker.Position=Surface(new(1.85f,-6.1f),.05f);
                SetCamera(Mathf.Pi-.327f,-.07f);
                RenderingServer.RenderLoopEnabled=true;
                await Step(6);await Draw("Blocked.png");
                Tap(Key.H);await Step(4);await Draw("Controls.png");
                return;
            }
            ShowHud=false;
            Camera3D Lens(){
                CaptureBudget();
                var lens=new Camera3D {Fov=40,Near=.08f,Far=470};
                island.AddChild(lens);lens.MakeCurrent();return lens;
            }
            var eye=Lens();
            async Task Film(int n,Action<int,float> pose){
                for(int i=0;i<n;i++,frame++){
                    bool draw=!sample || i==0 || i==n-1 || i%36==0;
                    RenderingServer.RenderLoopEnabled=draw;
                    await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    pose(i,(float)i/(n-1));
                    if(draw)await Draw($"take{frame:000}.jpg");
                    if(i%36==0)GD.Print($"Frame {frame}   {herd[0].Pos}   {herd[1].Pos}   {herd[2].Pos}");
                }
                RenderingServer.RenderLoopEnabled=false;
            }
            await Film(241,(i,t)=>{
                if(i==18 && BuildFrom(me,gate.Site,4,()=>Stock.Refit(gate))!=null)
                    throw new InvalidOperationException("Refit failed");
                var pan=Mathf.SmoothStep(.08f,.93f,t);
                var mark=Surface(new(0,1.0f-5.3f*pan),1.48f);
                eye.Position=mark+new Vector3(11.4f-2.1f*t,7-2.95f*t,-10.8f);
                eye.LookAt(mark);
            });
            Expect(herd.Take(3).All(b=>b.Pos.Y< -2.3f),"Three followers cleared the opening");
            Rebuild(417,true);ShowHud=false;eye=Lens();
            Walker.Position=Surface(new(2.2f,4.8f),.05f);
            for(int i=0;i<4;i++){
                var b=herd[i];
                var pt=i switch {0=>new Vector2(0,-4.5f),1=>new Vector2(-4.6f,-3.5f),
                    2=>new Vector2(4.3f,-4.8f),_=>new Vector2(9,-23)};
                b.Body.Position=Surface(pt,.04f);b.Body.Velocity=Vector3.Zero;
                b.State.Angle=i%2==0?1.2f:-1.3f;b.State.Pos=new Point(b.Body.Position);
            }
            hunter.Position=Surface(new(.6f,-18),.06f);hunter.Velocity=Vector3.Zero;
            Hunt.Pos=new(hunter.Position);Hunt.Angle=Mathf.Pi;
            State("distracted",30);await Step(8);
            bool scattered=false;
            await Film(108,(i,t)=>{
                if(i==27){Hunt.Target=PlayerId;State("chase");}
                if(herd.Count(b=>b.State.Mood=="flee")>=2)scattered=true;
                var pan=Mathf.SmoothStep(.24f,.95f,t);
                var mark=Surface(new(0,-7.8f+7*pan),1.24f);
                eye.Position=mark+new Vector3(13.4f,4.8f-1.3f*t,7.3f);
                eye.LookAt(mark);
            });
            Expect(scattered,"Wild animals scattered from the charge");
        } finally { RenderingServer.RenderLoopEnabled=true; }
    }
}
