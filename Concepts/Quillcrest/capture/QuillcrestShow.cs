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

    public async Task QuillcrestShow(string folder)
    {
        if(!IsTesting)throw new InvalidOperationException();
        var args=OS.GetCmdlineUserArgs();
        string want=args.First(a=>a.StartsWith("--quillcrest="))[13..];
        bool film=args.Contains("--film");
        RenderingServer.RenderLoopEnabled=false;
        GetTree().PhysicsInterpolation=false;
        Rebuild(11209,true,"Quillcrest",valley:true);
        StageWildlife();
        SetPause(false);await Step(4);SetPause(true);
        GetViewport().Msaa3D=Viewport.Msaa.Msaa4X;
        Hud.Visible=false;ShowHud=false;
        foreach(var patch in patchArt)patch.Hide();
        foreach(var b in herd)b.Body.Hide();
        var home=Land.Landing;
        var lens=new Camera3D{Fov=40,Near=.06f,Far=550};
        island.AddChild(lens);lens.MakeCurrent();
        var flock=new[]{1f,.93f,1.06f,.88f,1.02f,.97f}.Select(s=>new QuillcrestActor(Land,s)).ToArray();
        foreach(var q in flock)island.AddChild(q);
        var star=flock[0];

        void Look(Vector2 from,float height,Vector2 at,float focus,float fov){
            lens.Fov=fov;lens.Position=Surface(from,height);lens.LookAt(Surface(at,focus));
        }
        void Aim(Vector3 from,Vector3 at,float fov){lens.Fov=fov;lens.Position=from;lens.LookAt(at);}
        Vector2 P(float x,float y)=>home+new Vector2(x,y);
        float Ease(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.Clamp((t-a)/(b-a),0,1));
        void Wren(Vector2 at,Vector2 facing){
            traveler.Show();Walker.Position=Surface(at,.02f);traveler.Rotation=new(0,Face(facing),0);
        }
        void Settle(){for(int i=0;i<30;i++)traveler.Animate(.05,0);}
        void All(float d){foreach(var q in flock)if(q.Visible)q.Step(d);}
        bool At(float t,float when)=>t>=when&&t<when+1/30f-.0001f;      // true for one step
        const float West=Mathf.Pi/2;
        Take Still(Action setup)=>new(1,()=>{setup();return (_,_)=>{};},_=>{});

        var takes=new Dictionary<string,Take>{
            ["size"]=Still(()=>{
                star.Put(P(.75f,-.3f),1.9f);
                flock[1].Put(P(2.4f,-1.6f),-1.2f,"Peck",.2f);flock[2].Put(P(-2.3f,-1.2f),2.7f,"Alert",.1f);
                Wren(P(-.75f,-.2f),new(.3f,1));Settle();
                Look(P(0,5.4f),1.2f,P(.1f,-.5f),.75f,40);
            }),
            ["face"]=new(3,()=>{star.Put(P(.6f,-1),2.0f,"Idle",.02f);return (_,d)=>star.Step(d);},_=>{
                var skull=star.Bone("Skull");
                Aim(skull+new Vector3(-.75f,.08f,1.6f),skull+new Vector3(-.03f,.0f,.05f),32);
            }),
            // Breakfast. One wanders through, the rest keep eating.
            ["graze"]=new(5,()=>{
                star.Put(P(3.0f,-.2f),West+.12f,"Walk");star.Go(.57f,West+.12f);
                flock[1].Put(P(-2.5f,-1.5f),-1.9f,"Peck",.05f);flock[2].Put(P(-.7f,-2.5f),2.2f,"Peck",.45f);
                flock[3].Put(P(1.3f,-4.6f),-2.5f,"Idle",.1f);flock[4].Put(P(4.4f,-3.2f),1.1f,"Peck",.7f);flock[5].Put(P(-4.1f,-3.7f),-.9f,"Idle",.6f);
                return (t,d)=>{if(At(t,3.3f))star.Halt("Peck",.02f);All(d);};
            },t=>Look(P(.9f-.22f*t,4.1f),.62f,P(.45f-.22f*t,-1),.62f,42)),
            // Everyone freezes at the same instant.
            ["hush"]=new(4.6f,()=>{
                star.Put(P(.9f,-.6f),1.75f,"Peck",.12f);flock[1].Put(P(2.3f,-1.7f),1.3f,"Peck",.20f);
                flock[2].Put(P(-.1f,-2.3f),2.0f,"Peck",.08f);flock[3].Put(P(3.6f,-.9f),1.8f,"Peck",.25f);
                var way=new Vector2(1,.05f).Normalized();var spot=P(-4.9f,-1.0f);Wren(spot,way);
                return (t,d)=>{
                    float v=1.55f*(1-Ease(1.35f,1.75f,t));spot+=way*v*d;
                    Walker.Position=Surface(spot,.02f);traveler.Animate(d,v);
                    if(At(t,1.5f))for(int i=0;i<4;i++){flock[i].Halt("Alert",.02f+.01f*i);flock[i].Want=1.62f;}
                    All(d);
                };
            },t=>Look(P(.35f,5.2f-.1f*t),.95f,P(.25f,-1),.86f,42)),
            // Tail first, at something five times its size.
            ["rattle"]=new(4.4f,()=>{
                star.Put(P(-.75f,-.2f),1.9f,"Rattle");
                hunter.Show();hunter.Rotation=new(0,1.42f,0);
                return (t,d)=>{
                    hunter.Position=Surface(P(2.75f,-1.0f),.012f);
                    raptor.Pose(d,0,"distracted",0);All(d);
                };
            },t=>Look(P(-1.15f+.1f*t,3.7f),.60f,P(.35f,-.6f),.86f,48)),
            // A shared startle, then six different plans.
            ["scatter"]=new(3.4f,()=>{
                var spots=new[]{P(.1f,-.5f),P(1.5f,-1.5f),P(-1.4f,-1.3f),P(.5f,-2.7f),P(2.7f,-.5f),P(-2.5f,-2.6f)};
                for(int i=0;i<6;i++)flock[i].Put(spots[i],2.6f+.5f*i,"Alert",.05f*i);
                var ways=new[]{Mathf.Pi+.42f,Mathf.Pi+1.0f,Mathf.Pi-.85f,-.9f,-1.9f,1.4f};
                return (t,d)=>{
                    for(int i=0;i<6;i++){
                        float hop=.75f+.04f*(i*5%6);
                        if(At(t,hop))flock[i].Halt("Hop");
                        if(At(t,hop+.72f))flock[i].Go(3.75f,ways[i]);
                    }
                    All(d);
                };
            },t=>Look(P(-.1f,4.5f),.70f,P(0,-1),.68f,49)),
            // The reason for the hurry comes into frame late.
            ["dash"]=new(4.2f,()=>{
                float w=West+.06f;
                star.Put(P(8.4f,-1.2f),w,"Run");flock[1].Put(P(9.5f,-2.2f),w,"Run",.35f);flock[3].Put(P(7.4f,-2.4f),w,"Run",.6f);flock[2].Put(P(10.5f,-1.1f),w,"Run",.8f);
                foreach(int i in new[]{0,1,2,3})flock[i].Go(3.75f,w);
                var at=P(15.3f,-2.1f);var way=new Vector2(-1,.06f).Normalized();
                hunter.Show();hunter.Rotation=new(0,Face(way),0);
                return (t,d)=>{
                    at+=way*4.35f*d;hunter.Position=Surface(at,.012f);
                    raptor.Pose(d,4.35f,"chase",0);All(d);
                };
            },t=>{var p=P(8.4f-3.75f*t,-1.2f);
                Look(p+new Vector2(.5f+.55f*Ease(.8f,3,t),4.3f),.70f,p+new Vector2(.3f+1.5f*Ease(.8f,3,t),-.4f),.80f,52);}),
            ["sleep"]=new(4.4f,()=>{
                star.Put(P(.35f,-.3f),2.35f,"Sleep");flock[1].Put(P(1.45f,-.9f),2.9f,"Sleep",.3f);flock[2].Put(P(-.75f,-1.2f),-2.7f,"Sleep",.6f);
                flock[3].Put(P(.5f,-1.7f),1.2f,"Sleep",.45f);flock[4].Put(P(2.4f,-2.0f),2.0f,"Idle",.05f);
                Wren(P(-2.0f,-1.2f),new(.75f,1));Settle();
                return (t,d)=>{traveler.Animate(d,0);All(d);};
            },t=>Look(P(-.2f+.10f*t,4.2f),.92f,P(.05f+.05f*t,-1),.66f,41)),
            // Not dead.
            ["flop"]=new(7.4f,()=>{
                star.Put(P(.55f,-.2f),1.75f,"Peck",.2f);
                var spot=P(-3.7f,-.7f);var way=new Vector2(1,.02f).Normalized();Wren(spot,way);
                return (t,d)=>{
                    float v=1.5f*(1-Ease(1.4f,1.8f,t))+1.5f*Ease(4.2f,4.6f,t);
                    if(t>3.5f)way=Vector2.Right.Rotated(Mathf.Pi*Ease(3.5f,4.3f,t));
                    spot+=way*v*d;
                    Walker.Position=Surface(spot,.02f);traveler.Rotation=new(0,Face(way),0);traveler.Animate(d,v);
                    if(At(t,1.1f))star.Halt("Alert",.03f);
                    if(At(t,1.9f))star.Halt("Flop");
                    if(At(t,3.75f))star.Halt("Peek");
                    All(d);
                };
            },t=>{float k=Ease(4.3f,5.6f,t);
                Look(P(-.35f+.5f*k,4.4f-2.5f*k),1.0f-.05f*k,P(-.35f+.62f*k,-.4f),.78f-.55f*k,44);}),
            // The key image leaves the left side of a wide frame open for the title.
            ["key"]=Still(()=>{
                star.Put(P(1.2f,.9f),1.95f,"Alert",.1f);
                flock[1].Put(P(3.5f,-1.3f),1.2f,"Rattle",.05f);flock[2].Put(P(.35f,-1.5f),2.6f,"Idle",.25f);
                flock[4].Put(P(-1.0f,-3.2f),-2.4f,"Alert",.1f);
                Look(P(.1f,4.3f),.42f,P(.45f,-.6f),.78f,42);
            }),
            ["tall"]=Still(()=>{
                star.Put(P(.15f,.9f),2.4f,"Alert",.1f);
                flock[1].Put(P(1.15f,-.7f),1.2f,"Rattle",.05f);flock[2].Put(P(-1.05f,-.9f),-2.7f,"Idle",.25f);
                Look(P(-.2f,4.2f),.42f,P(.05f,-.6f),.66f,46);
            }),
            ["family"]=Still(()=>{
                star.Put(P(1.05f,.6f),2.2f,"Idle",.02f);flock[1].Put(P(.35f,-.5f),2.7f,"Alert",.1f);
                var animal=herd[1];animal.Body.Show();
                animal.Body.Position=Surface(P(-4.0f,-3.0f),.03f);animal.Body.Rotation=new(0,-1.02f,0);
                animal.Skin.Posture("alert");for(int i=0;i<20;i++)animal.Skin.Animate(.05f,0,"well");
                hunter.Show();hunter.Position=Surface(P(3.9f,-1.3f),.012f);hunter.Rotation=new(0,1.9f,0);
                raptor.Pose(.05f,0,"warning",.5f);
                Wren(P(-1.05f,.2f),new(.35f,1));Settle();
                Look(P(.2f,7.6f),1.3f,P(.3f,-1.5f),1.2f,46);
            }),
        };
        // Orthographic design views on a plain ground. Only the actor's layer draws.
        const uint Sheet=1u<<10;
        void Plain(bool on){
            lens.CullMask=on?Sheet:0xfffffu;
            lens.Projection=on?Camera3D.ProjectionType.Orthogonal:Camera3D.ProjectionType.Perspective;
            lens.Environment=on?new Godot.Environment{BackgroundMode=Godot.Environment.BGMode.Color,BackgroundColor=new Color("e9dcbd")}:null;
            foreach(MeshInstance3D m in star.FindChildren("*","MeshInstance3D",true,false))m.Layers=on?3|Sheet:3;
        }
        void Turn(string clip,float phase,float yaw,float size=2.6f){
            Plain(true);
            star.Still(clip,phase,Vector3.Up*200);
            float a=Mathf.DegToRad(yaw);
            var focus=star.Position+new Vector3(0,.62f,.12f);
            lens.Size=size;lens.Position=focus+10*new Vector3(Mathf.Sin(a),yaw%90==0?0:.16f,-Mathf.Cos(a));lens.LookAt(focus);
        }
        foreach(var (name,clip,phase,yaw) in new[]{("side","Idle",0f,-90f),("front","Idle",0,0),("rear","Idle",0,180),("quarter","Idle",0,-42),
            ("back","Rattle",.03f,-140),("still","Alert",.1f,-60),("asleep","Sleep",0,-50),("flat","Peek",.5f,-65),("running","Run",.3f,-90),("nibble","Peck",.24f,-90)})
            takes[name]=Still(()=>Turn(clip,phase,yaw));
        // Every clip in turn from one fixed view, for judging the animation alone.
        var reel=new (string Clip,float Seconds)[]{("Idle",4),("Walk",3),("Run",2.4f),("Peck",4),("Alert",3),("Rattle",3),("Hop",1.4f),("Sleep",4),("Flop",2.6f),("Peek",3.5f)};
        takes["clips"]=new(reel.Sum(r=>r.Seconds),()=>(_,_)=>{},t=>{
            int i=0;
            while(i<reel.Length-1&&t>=reel[i].Seconds-.001f)t-=reel[i++].Seconds;
            Turn(reel[i].Clip,t/QuillcrestActor.Length(reel[i].Clip),-58,2.05f);
        });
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
            traveler.Hide();hunter.Hide();Plain(false);
            foreach(var q in flock)q.Hide();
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
