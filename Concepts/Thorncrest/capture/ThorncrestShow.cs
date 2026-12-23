using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

// Stills and film takes for the concept, staged on woodland seed 11209 with the
// game's terrain, light, shaders and actors. A take replays from its start, so
// any moment can be photographed alone.
public partial class Expedition
{
    /// <summary>Setup places the cast and returns what happens each step. View aims the camera.</summary>
    sealed record Take(float Seconds,Func<Action<float,float>> Setup,Action<float> View);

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
        var friend=new ThorncrestFriend();island.AddChild(friend);
        var brush=new ThorncrestBrush(Land);island.AddChild(brush);

        Vector2 P(float x,float y)=>home+new Vector2(x,y);
        void Look(Vector2 from,float height,Vector2 at,float focus,float fov){
            lens.Fov=fov;lens.Position=Surface(from,height);lens.LookAt(Surface(at,focus));
        }
        void Aim(Vector3 from,Vector3 at,float fov){lens.Fov=fov;lens.Position=from;lens.LookAt(at);}
        float Ease(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.Clamp((t-a)/(b-a),0,1));
        void Wren(Vector2 at,Vector2 facing){
            traveler.Show();Walker.Position=Surface(at,.02f);traveler.Rotation=new(0,Face(facing),0);
            for(int i=0;i<30;i++)traveler.Animate(.05,0);
        }
        void Rook(Vector2 at,float heading,string mood,float progress,float d=.05f,float speed=0){
            hunter.Show();hunter.Position=Surface(at,.012f);hunter.Rotation=new(0,heading,0);
            raptor.Pose(d,speed,mood,progress);
        }
        void Parasaur(int i,Vector2 at,float heading,float d=0){
            var animal=herd[i];
            if(d==0){animal.Body.Show();animal.Skin.Posture("alert");for(int n=0;n<20;n++)animal.Skin.Animate(.05f,0,"well");}
            else animal.Skin.Animate(d,0,"well");
            animal.Body.Position=Surface(at,.03f);animal.Body.Rotation=new(0,heading,0);
        }
        Take Still(Action setup)=>new(1,()=>{setup();return (_,_)=>{};},_=>{});
        Vector2 where=home;float cycle=0;           // of the last thing that travelled
        // Moves the star along a line at the speed of its own feet, blending two gaits.
        Action<float,float> Travel(Vector2 at,Vector2 way,string slow,string fast,Func<float,float> drive,Func<float,float> pace=null,float lean=0){
            where=at;cycle=.1f;
            float Speed(string g)=>ThorncrestActor.Stride[g]/star.Length(g);
            return (t,d)=>{
                float k=drive(t),v=Mathf.Lerp(Speed(slow),Speed(fast),k)*(pace?.Invoke(t)??1);
                where+=way*v*d;cycle+=v*d/Mathf.Lerp(ThorncrestActor.Stride[slow],ThorncrestActor.Stride[fast],k);
                star.Plant(Land,where,Face(way));
                star.Pose(slow,cycle,fast,cycle,k,d==0?1/30f:d,lean*k,t);
            };
        }
        // Belly up, with Wren's hands on it. The points are on the resting hide.
        void Scratch(float t){
            var ground=star.Rig.GlobalTransform*new Vector3(-.50f,0,.44f);
            var middle=star.Rig.GlobalTransform*new Vector3(-1.5f,0,.46f);
            friend.Show();
            friend.Position=Surface(new(ground.X,ground.Z),.02f);
            friend.Rotation=new(0,Face(new(middle.X-ground.X,middle.Z-ground.Z)),0);
            float a=t*Mathf.Tau*2.3f;
            friend.Scratch(t,star.Skin("Chest",new(-.40f+.07f*Mathf.Sin(a),.90f,.70f+.03f*Mathf.Cos(a))),
                star.Skin("Spine",new(-.38f-.07f*Mathf.Sin(a),.88f,.34f+.03f*Mathf.Cos(a))),star.Bone("Skull")+Vector3.Up*.2f);
        }
        // Grown brush across the path, thin enough at the edges to see the animal.
        void Thicket(){
            var spots=new Random(7);
            float R(float a,float b)=>a+(b-a)*spots.NextSingle();
            for(int i=0;i<34;i++){
                float side=R(-1.2f,1.0f);
                brush.Grow(P(3.4f-.34f*i+R(-.2f,.2f),-1.4f+side),side>.2f?R(.75f,1.1f):R(1.1f,1.7f));
            }
            foreach(var (x,y) in new[]{(2.2f,-1.9f),(.5f,-1.0f),(-.9f,-2.1f),(-2.3f,-1.3f),(-3.7f,-2.0f),(-5.2f,-1.1f),(-6.6f,-1.9f)})brush.Grow(P(x,y),R(.24f,.33f),true);
            for(int i=0;i<12;i++)brush.Grow(P(4-.95f*i+R(-.3f,.3f),-4.2f+R(-.7f,.4f)),R(1.2f,1.9f));
        }
        var west=new Vector2(-1,.14f).Normalized();
        var level=new Vector2(-1,.03f).Normalized();
        var takes=new Dictionary<string,Take>{
            ["hero"]=Still(()=>{
                star.Plant(Land,P(1.0f,-1.7f),2.25f);star.Pose("Idle",.02f);
                Look(P(-1.1f,5.5f),1.02f,P(.30f,-1.1f),1.45f,46);}),
            ["face"]=Still(()=>{
                star.Plant(Land,P(1.6f,-1),2.02f);star.Pose("Idle",.02f);
                var skull=star.Bone("Skull");
                Aim(skull+new Vector3(-2.75f,.05f,3.95f),skull+new Vector3(-.22f,-.10f,.2f),38);}),
            ["size"]=Still(()=>{
                star.Plant(Land,P(.75f,-1.6f),2.60f);star.Pose("Idle",.02f);
                Wren(P(-1.35f,-.1f),new(.25f,1));
                Look(P(-.3f,6.6f),1.45f,P(-.05f,-1.0f),1.60f,42);}),
            // Breakfast, before anything needs standing in front of.
            ["graze"]=new(4.8f,()=>{
                star.Plant(Land,P(1.3f,-1.5f),2.05f);
                Parasaur(1,P(-6.2f,-8.5f),-1.2f);
                return (t,d)=>{star.Pose("Graze",.02f+t/star.Length("Graze"));Parasaur(1,P(-6.2f,-8.5f),-1.2f,Math.Max(d,.001f));};
            },t=>Look(P(-1.5f+.10f*t,5.3f),1.05f,P(.15f+.05f*t,-1.0f),1.30f,46)),
            // It arrives between Wren and the Firecrest, and stops there.
            ["stand"]=new(5.2f,()=>{
                var move=Travel(P(9.1f,-1.7f),level,"Trot","Trot",_=>0,t=>1-Ease(1.75f,2.55f,t));
                Wren(P(4.75f,.7f),new(-1,-.12f));
                return (t,d)=>{
                    traveler.Animate(d,0);
                    Rook(P(-4.4f,-1.5f),-1.62f+.05f*Mathf.Sin(t),"warning",.25f+.45f*Ease(.2f,1.6f,t),Math.Max(d,.001f));
                    move(t,d);
                    float k=Ease(1.95f,2.75f,t);
                    if(k>0){star.Pose("Trot",cycle,"Guard",Math.Max(0,t-2.2f)/star.Length("Guard"),k);}
                };
            },t=>Look(P(.1f,8.6f),1.35f,P(.3f,-1.4f),1.45f,48)),
            // Over the shoulder of whatever it is standing in front of Wren against.
            ["guard"]=new(5,()=>{
                star.Plant(Land,P(.9f,-1.2f),2.55f);
                Wren(P(3.3f,-2.2f),new(-.8f,1));
                return (t,d)=>{traveler.Animate(d,0);star.Pose("Guard",t/star.Length("Guard"));};
            },t=>Look(P(-1.55f+.08f*t,5.2f),.78f,P(.55f,-1.0f),1.35f,46)),
            ["charge"]=new(3.2f,()=>{
                var move=Travel(P(12f,-1.4f),level,"Trot","Charge",_=>1);
                var at=P(5.1f,-1.7f);
                return (t,d)=>{
                    move(t,d);at+=level*(6.6f+.5f*t)*d;
                    Rook(at,Face(level),"chase",0,Math.Max(d,.001f),6.6f);
                };
            },t=>{var p=where;
                Look(p+new Vector2(-4.9f,8.3f),1.05f,p+new Vector2(-4.1f,-.2f),1.35f,58);}),
            // Its job. Wren takes the path it leaves.
            ["push"]=new(5.4f,()=>{
                Thicket();
                var move=Travel(P(4.9f,-1.5f),level,"Push","Push",_=>0,_=>1.45f);
                var spot=P(9.6f,-1.4f);Wren(spot,level);
                return (t,d)=>{
                    move(t,d);
                    spot+=level*1.20f*d;Walker.Position=Surface(spot,.02f);traveler.Animate(d,1.20f);
                    var skull=star.Bone("Skull");var way=new Vector2(star.Ahead.X,star.Ahead.Z);
                    brush.Press(new Vector2(skull.X,skull.Z)+way*.75f,way,1.18f);brush.Step(d);
                };
            },t=>Look(P(.4f-1.05f*t,6.4f),1.75f,P(1.7f-1.05f*t,-1.4f),1.30f,54)),
            // Half the thicket came along.
            ["shake"]=new(3.0f,()=>{
                star.Plant(Land,P(1.5f,-1.5f),2.12f);star.Pose("Idle",0);
                Wren(P(4.3f,-3.0f),new(-1,.55f));
                var stuck=new List<(int,string,Vector3)>();var dice=new Random(5);
                float R(float a,float b)=>a+(b-a)*dice.NextSingle();
                for(int i=0;i<90;i++){
                    float y=R(-.75f,1.35f),x=R(-.7f,.7f);           // along the back, on the resting hide
                    var spot=new Vector3(x,2.44f-.42f*x*x-.16f*Mathf.Abs(y),-y);
                    stuck.Add((brush.Stick(star.Skin(y<-.2f?"Chest":y<.4f?"Spine":"Pelvis",spot)),y<-.2f?"Chest":y<.4f?"Spine":"Pelvis",spot));
                }
                return (t,d)=>{
                    float u=Math.Clamp((t-.45f)/star.Length("Shake"),0,1);
                    star.Pose(u is >0 and <1?"Shake":"Idle",u is >0 and <1?u:0);
                    traveler.Animate(d,0);
                    foreach(var (i,bone,rest) in stuck){
                        brush.Hold(i,star.Skin(bone,rest));
                        if(t>.95f+.009f*i)brush.Fling(i,new(Mathf.Sin(i*2.4f)*2.6f,1.6f+.03f*(i%40),Mathf.Cos(i*2.4f)*2.6f));
                    }
                    brush.Step(d);
                };
            },t=>Look(P(-1.3f,5.6f),1.35f,P(.55f,-1.1f),1.52f,46)),
            // Trot, then the charge, with Wren in the saddle.
            ["ride"]=new(4.6f,()=>{
                star.Saddle(true);
                return Travel(P(11.5f,-1.5f),level,"Trot","Charge",t=>Ease(1.5f,2.6f,t),null,.9f);
            },t=>{var p=where;
                Look(p+new Vector2(-2.7f,6.0f),1.30f,p+new Vector2(-.75f,-.2f),1.62f,52);}),
            // The emote. Wren stays out of the way until it stops.
            ["flop"]=new(7.0f,()=>{
                star.Plant(Land,P(.9f,.6f),1.92f);
                Wren(P(4.2f,.1f),new(-1,-.25f));
                return (t,d)=>{
                    traveler.Animate(d,0);
                    float u=(t-.25f)/star.Length("Flop");
                    if(u<1)star.Pose("Flop",Math.Max(0,u));
                    else star.Pose("Flop",.999f,"Belly",(u-1)*star.Length("Flop")/star.Length("Belly"),Ease(0,.4f,t-.25f-star.Length("Flop")));
                };
            },t=>Look(P(.2f,7.2f),1.45f,P(.45f,-.7f),1.32f,49)),
            ["scratch"]=new(5.6f,()=>{
                star.Plant(Land,P(.9f,-.2f),2.12f);
                return (t,d)=>{
                    star.Pose("Belly",.1f+t/star.Length("Belly"),"Scratch",t/star.Length("Scratch"),Ease(.5f,1.1f,t));
                    Scratch(t);
                };
            },t=>Look(P(-1.5f+.10f*t,4.9f),2.2f,P(-.55f,-.7f),1.02f,44)),
            ["family"]=Still(()=>{
                star.Plant(Land,P(1.6f,-3.0f),1.98f);star.Pose("Idle",.02f);
                Parasaur(1,P(-5.2f,-3.4f),-.88f);
                Rook(P(7.35f,-2.2f),1.95f,"warning",.5f);
                Wren(P(-2.45f,-2.4f),new(.25f,1));
                Look(P(.2f,13.4f),1.7f,P(.2f,-3),1.75f,41);}),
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
            // The key image leaves the left side of a wide frame open for the title.
            ["key"]=Still(()=>{
                star.Plant(Land,P(2.1f,-.6f),2.30f);star.Pose("Guard",.93f);
                Wren(P(4.35f,.35f),new(-1,.25f));
                Look(P(-.6f,5.3f),.60f,P(.75f,-1.0f),1.62f,46);}),
            ["tall"]=Still(()=>{
                star.Plant(Land,P(.55f,-1.0f),2.66f);star.Pose("Guard",.93f);
                Wren(P(2.35f,-.75f),new(-.6f,1));
                Look(P(-.75f,7.0f),.62f,P(.10f,-1.0f),1.00f,49);}),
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
            ("wall","Guard",.2f,-42,false),("wallride","Guard",.2f,-75,true),("running","Charge",.52f,-90,false),("brow","Push",.2f,-60,false),
            ("bow","Flop",.24f,-90,false),("over","Flop",.60f,-60,false),("flat","Belly",.1f,-74,false)})
            takes[name]=Still(()=>Turn(clip,phase,yaw,tack,yaw%90==0?0:clip is "Belly"?.22f:.13f));
        // Every clip in turn from one fixed view, for judging the animation alone.
        var reel=new (string Clip,float Seconds)[]{("Idle",4),("Walk",3.2f),("Trot",2.2f),("Charge",2.3f),("Push",3.6f),("Graze",5),("Guard",4),
            ("Thrust",1.8f),("Shake",2.1f),("Flop",5.5f),("Belly",3.6f),("Scratch",3.4f),("Rise",5.2f)};
        takes["clips"]=new(reel.Sum(r=>r.Seconds),()=>(_,_)=>{},t=>{
            int i=0;
            while(i<reel.Length-1&&t>=reel[i].Seconds-.001f)t-=reel[i++].Seconds;
            Turn(reel[i].Clip,t/star.Length(reel[i].Clip),-58,false,.13f);
        });
        foreach(string clip in reel.Select(r=>r.Clip))
            takes[clip.ToLowerInvariant()+"clip"]=new(star.Length(clip),()=>(_,_)=>{},t=>Turn(clip,t/star.Length(clip),-58,false,.13f));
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
            traveler.Hide();hunter.Hide();friend.Hide();star.Saddle(false);Plain(false);brush.Clear();
            foreach(var b in herd)b.Body.Hide();
            var step=take.Setup();
            float Number(string s)=>float.Parse(s,System.Globalization.CultureInfo.InvariantCulture);
            float from=take.Seconds/2,to=from;
            if(part.Length>1){var range=part[1].Split(':');from=Number(range[0]);to=Number(range[^1]);}
            else if(film){from=0;to=take.Seconds;}
            int begin=Mathf.RoundToInt(from*30),end=film?Mathf.RoundToInt(Math.Min(to,take.Seconds)*30):begin+1;
            for(int i=0;i<end;i++){
                step(i/30f,i==0?0:1/30f);
                if(i<begin)continue;
                take.View(i/30f);
                await Save(film?$"{part[0]}-{i:000}":item.Replace('@','-'));
            }
            GD.Print($"Take {part[0]} {end-begin} frames");
        }
        RenderingServer.RenderLoopEnabled=true;
    }
}
