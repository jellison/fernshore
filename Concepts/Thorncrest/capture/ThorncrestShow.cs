using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

// Stills for the concept, staged on woodland seed 11209 with the game's terrain,
// light, shaders and actors. Every frame is posed, not played.
public partial class Expedition
{
    sealed record Take(float Seconds,Action<float> Frame,Action Setup=null);

    public async Task ThorncrestShow(string folder)
    {
        if(!IsTesting)throw new InvalidOperationException();
        var args=OS.GetCmdlineUserArgs();
        string want=args.First(a=>a.StartsWith("--thorncrest="))[13..];
        bool film=args.Contains("--film");
        RenderingServer.RenderLoopEnabled=false;
        GetTree().PhysicsInterpolation=false;
        Rebuild(11209,true,"Thorncrest",valley:true);
        StageWildlife();
        SetPause(false);await Step(4);SetPause(true);
        GetViewport().Msaa3D=Viewport.Msaa.Msaa4X;
        Hud.Visible=false;ShowHud=false;
        foreach(var patch in patchArt)patch.Hide();
        foreach(var b in herd)b.Body.Hide();
        hunter.Hide();traveler.Hide();
        var home=Land.Landing;
        var lens=new Camera3D{Fov=40,Near=.06f,Far=550};
        island.AddChild(lens);lens.MakeCurrent();
        var star=new ThorncrestActor();island.AddChild(star);

        Vector2 P(float x,float y)=>home+new Vector2(x,y);
        void Look(Vector2 from,float height,Vector2 at,float focus,float fov){
            lens.Fov=fov;lens.Position=Surface(from,height);lens.LookAt(Surface(at,focus));
        }
        void Aim(Vector3 from,Vector3 at,float fov){lens.Fov=fov;lens.Position=from;lens.LookAt(at);}
        void Wren(Vector2 at,Vector2 facing){
            traveler.Show();Walker.Position=Surface(at,.02f);traveler.Rotation=new(0,Face(facing),0);
            for(int i=0;i<30;i++)traveler.Animate(.05,0);
        }
        void Beside(float raptorX,float parasaurX,float z){
            var animal=herd[1];animal.Body.Show();
            animal.Body.Position=Surface(P(parasaurX,z-.6f),.03f);animal.Body.Rotation=new(0,-1.10f,0);
            animal.Skin.Posture("alert");for(int i=0;i<20;i++)animal.Skin.Animate(.05f,0,"well");
            hunter.Show();hunter.Position=Surface(P(raptorX,z),.012f);hunter.Rotation=new(0,1.35f,0);
            raptor.Pose(.05f,0,"warning",.5f);
        }
        Take Still(Action setup)=>new(1,_=>{},setup);
        // Walks past at the speed of its own feet.
        void Travel(float t,Vector2 from,Vector2 way){
            float gone=t*1.151f;
            star.Plant(Land,from+way*gone,Face(way));
            star.Pose("Walk",gone/ThorncrestActor.Stride["Walk"],1/30f,t);
        }
        var west=new Vector2(-1,.14f).Normalized();
        var takes=new Dictionary<string,Take>{
            ["hero"]=Still(()=>{
                star.Plant(Land,P(1.0f,-1.7f),2.25f);star.Pose("Idle",.02f);
                Look(P(-1.1f,5.5f),1.02f,P(.30f,-1.1f),1.45f,46);}),
            ["face"]=Still(()=>{
                star.Plant(Land,P(1.6f,-1),2.02f);star.Pose("Idle",.02f);
                var skull=star.Bone("Skull");
                Aim(skull+new Vector3(-2.35f,.05f,3.35f),skull+new Vector3(-.28f,.06f,.2f),36);}),
            // Anything on the wrong side of it sees four eyes.
            ["guard"]=new(5,t=>star.Pose("Guard",t/star.Length("Guard")),()=>{
                star.Plant(Land,P(.9f,-1.2f),2.55f);
                Wren(P(3.3f,-2.2f),new(-.8f,1));
                Look(P(-1.55f,5.2f),.78f,P(.55f,-1.0f),1.35f,46);}),
            ["belly"]=new(4,t=>star.Pose("Belly",t/star.Length("Belly")),()=>{
                star.Plant(Land,P(.3f,-1.0f),2.02f);
                Wren(P(2.75f,-.2f),new(-1,-.2f));
                Look(P(.2f,6.4f),1.35f,P(.2f,-1.1f),.98f,42);}),
            ["ride"]=new(4,t=>{Travel(t,P(4.2f,-1.5f),west);
                Look(P(-1.9f,4.9f),1.35f,P(.75f,-1.1f),1.85f,48);},()=>star.Saddle(true)),
            ["family"]=Still(()=>{
                star.Plant(Land,P(2.2f,-3.0f),1.98f);star.Pose("Idle",.02f);
                Beside(8.3f,-6.3f,-2.8f);
                Wren(P(-2.3f,-2.6f),new(.25f,1));
                Look(P(.75f,12.5f),1.7f,P(.75f,-3),1.95f,38);}),
            // From the rider's own eyes, level with the horizon.
            ["view"]=Still(()=>{
                star.Saddle(true);star.Plant(Land,P(3.0f,-1.5f),Face(west));star.Pose("Walk",.1f);
                var rig=star.Rider.Rig;
                var eye=rig.GlobalTransform*rig.GetBoneGlobalPose(rig.FindBone("Head")).Origin+Vector3.Up*.12f;
                Aim(eye+star.Ahead*.22f,eye+star.Ahead*10,75);}),
            ["chase"]=Still(()=>{
                star.Saddle(true);star.Plant(Land,P(3.0f,-1.5f),Face(west));star.Pose("Walk",.1f);
                var at=star.Position;
                Aim(at-star.Ahead*6.2f+Vector3.Up*4.2f,at+star.Ahead*3+Vector3.Up*2.3f,60);}),
        };
        // Orthographic design views on a plain ground. Only the actor's layer draws.
        const uint Sheet=1u<<10;
        void Plain(bool on){
            lens.CullMask=on?Sheet:0xfffffu;
            lens.Projection=on?Camera3D.ProjectionType.Orthogonal:Camera3D.ProjectionType.Perspective;
            lens.Environment=on?new Godot.Environment{BackgroundMode=Godot.Environment.BGMode.Color,BackgroundColor=new Color("e9dcbd")}:null;
            foreach(MeshInstance3D m in star.FindChildren("*","MeshInstance3D",true,false))m.Layers=on?3|Sheet:3;
        }
        void Turn(string clip,float phase,float yaw,bool tack=false,float high=0){
            star.Position=Vector3.Up*200;star.Rotation=Vector3.Zero;
            star.Level();star.Saddle(tack);star.Pose(clip,phase);
            Plain(true);
            float a=Mathf.DegToRad(yaw);
            var focus=star.Position+new Vector3(0,tack?1.95f:1.6f,-.1f);
            lens.Size=5.2f;lens.Position=focus+20*new Vector3(Mathf.Sin(a),high,-Mathf.Cos(a));lens.LookAt(focus);
        }
        foreach(var (name,clip,phase,yaw,tack) in new[]{("side","Idle",0f,-90f,false),("front","Idle",0,0,false),("rear","Idle",0,180,false),
            ("quarter","Idle",0,-42,false),("tack","Idle",0,-90,true),("tackfront","Idle",0,-35,true),("tackrear","Idle",0,-145,true),
            ("wall","Guard",.2f,-42,false),("wallfront","Guard",0,0,false),("wallside","Guard",.2f,-90,false),("wallride","Guard",.2f,-75,true),
            ("flat","Belly",.1f,-60,false),("flatside","Belly",.1f,-90,false),("flatfront","Belly",.1f,0,false)})
            takes[name]=Still(()=>Turn(clip,phase,yaw,tack,yaw%90==0?0:clip=="Belly"?.4f:.13f));
        foreach(string clip in new[]{"Idle","Walk","Trot","Charge","Push","Graze","Guard","Thrust","Shake","Flop","Belly","Scratch","Rise"})
            takes[clip.ToLowerInvariant()+"clip"]=new(star.Length(clip),t=>Turn(clip,t/star.Length(clip),-58,false,.13f));
        async Task Save(string file){
            RenderingServer.RenderLoopEnabled=true;
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            using var image=GetViewport().GetTexture().GetImage();
            if(image.SaveJpg(Path.Combine(folder,file+".jpg"),film?.93f:.985f)!=Error.Ok)throw new IOException(file);
            RenderingServer.RenderLoopEnabled=false;
        }
        // name renders its middle, name@1.5 a moment, name@1:2 part of a film take.
        foreach(string item in want.Split(',')){
            var part=item.Split('@');
            var take=takes[part[0]];
            traveler.Hide();hunter.Hide();star.Saddle(false);Plain(false);
            foreach(var b in herd)b.Body.Hide();
            take.Setup?.Invoke();
            float Number(string s)=>float.Parse(s,System.Globalization.CultureInfo.InvariantCulture);
            float from=take.Seconds/2,to=from;
            if(part.Length>1){var range=part[1].Split(':');from=Number(range[0]);to=Number(range[^1]);}
            else if(film){from=0;to=take.Seconds;}
            int begin=Mathf.RoundToInt(from*30),end=film?Mathf.RoundToInt(Math.Min(to,take.Seconds)*30):begin+1;
            for(int i=begin;i<end;i++){
                take.Frame(i/30f);
                if(traveler.Visible)traveler.Animate(1/30f,0);
                await Save(film?$"{part[0]}-{i:000}":item.Replace('@','-'));
            }
            GD.Print($"Take {part[0]} {end-begin} frames");
        }
        RenderingServer.RenderLoopEnabled=true;
    }
}
