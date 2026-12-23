using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

// Stills and film takes for the concept, staged on woodland seed 11209 with the
// game's terrain, light, shaders and actors. Every frame is posed, not played.
public partial class Expedition
{
    sealed record Take(float Seconds,Action<float> Frame,Action Setup=null);

    public async Task MosscrestShow(string folder)
    {
        if(!IsTesting)throw new InvalidOperationException();
        var args=OS.GetCmdlineUserArgs();
        string want=args.First(a=>a.StartsWith("--mosscrest="))[12..];
        bool film=args.Contains("--film");
        RenderingServer.RenderLoopEnabled=false;
        GetTree().PhysicsInterpolation=false;
        Rebuild(11209,true,"Mosscrest",valley:true);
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
        var moss=new MosscrestActor();island.AddChild(moss);
        var hill=GD.Load<PackedScene>("res://Mound.glb").Instantiate<Node3D>();
        foreach(MeshInstance3D m in hill.FindChildren("*","MeshInstance3D",true,false)){m.MaterialOverride=FieldKit.Paint;m.Layers=3;}
        island.AddChild(hill);hill.Hide();
        var swarm=Swarm();island.AddChild(swarm);swarm.Hide();

        void Look(Vector2 from,float height,Vector2 at,float focus,float fov){
            lens.Fov=fov;lens.Position=Surface(from,height);lens.LookAt(Surface(at,focus));
        }
        void Aim(Vector3 from,Vector3 at,float fov){lens.Fov=fov;lens.Position=from;lens.LookAt(at);}
        void Wren(Vector2 at,Vector2 facing){
            traveler.Show();Walker.Position=Surface(at,.02f);traveler.Rotation=new(0,Face(facing),0);
            for(int i=0;i<30;i++)traveler.Animate(.05,0);
        }
        float Ease(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.Clamp((t-a)/(b-a),0,1));
        void Mound(Vector2 at,float heading){
            var spot=at+new Vector2(-Mathf.Sin(heading),-Mathf.Cos(heading))*3.0f;
            hill.Show();hill.Position=Surface(spot,-.03f);hill.Rotation=new(0,heading+Mathf.Pi,0);
        }
        void Buzz(float t,float amount){
            swarm.Visible=amount>.01f;
            if(swarm.Visible)Fly(swarm.Multimesh,hill.Position+Vector3.Up*1.0f,t,amount);
        }
        // The Forage clip in seconds. Dust and insects follow the rakes.
        void Work(float t){
            moss.Pose("Forage",t/moss.Length("Forage"));
            Buzz(t,Ease(1.2f,2.6f,t));
        }
        void Tower(float t){
            float rise=moss.Length("Rise"),began=1.0f;
            if(t<began)moss.Pose("Idle",t/moss.Length("Idle"),"Rise",0,Ease(began-.3f,began,t));
            else if(t<began+rise)moss.Pose("Rise",(t-began)/rise);
            else moss.Pose("Stand",(t-began-rise)/moss.Length("Stand"));
        }
        // Keep the feet matched to the distance covered as the trot opens up.
        float gone=0,phase=0,last=-1;
        void Travel(float t,Vector2 from,Vector2 way,Func<float,float> speed,Func<float,float> gallop,string slow,Func<Vector2,Vector2,(Vector3,Vector3,float)> view){
            float dt=last<0||t<last?1/30f:t-last;
            if(last<0||t<last){gone=phase=0;dt=0;for(float s=0;s<t;s+=1/120f)Stride(s,1/120f);}
            else Stride(t,dt);
            last=t;
            void Stride(float s,float d){
                float v=speed(s)*d;gone+=v;
                phase+=v/Mathf.Lerp(MosscrestActor.Stride[slow],MosscrestActor.Stride["Run"],gallop(s));
            }
            var at=from+way*gone;
            moss.Plant(Land,at,Face(way));
            moss.Pose(slow,phase,"Run",phase,gallop(t),dt,gallop(t),t);
            var (eye,target,fov)=view(at,way);
            Aim(eye,target,fov);
        }
        Vector3 On(Vector2 p,float h)=>Surface(p,h);
        var east=Vector2.Right;
        Take Family()=>new(1,t=>{},()=>{
            moss.Plant(Land,home+new Vector2(1.5f,-3.2f),1.88f);moss.Pose("Alert",.12f);
            var animal=herd[1];animal.Body.Show();
            animal.Body.Position=Surface(home+new Vector2(-5.4f,-3.9f),.03f);animal.Body.Rotation=new(0,-1.02f,0);
            animal.Skin.Posture("alert");for(int i=0;i<20;i++)animal.Skin.Animate(.05f,0,"well");
            hunter.Show();hunter.Position=Surface(home+new Vector2(6.2f,-1.6f),.012f);hunter.Rotation=new(0,1.9f,0);
            raptor.Pose(.05f,0,"warning",.5f);
            Wren(home+new Vector2(-1.55f,.2f),new Vector2(.35f,1));
            Look(home+new Vector2(.2f,10.4f),1.75f,home+new Vector2(.35f,-3),1.72f,49);
        });
        var takes=new Dictionary<string,Take>{
            ["walk"]=new(4.6f,t=>Travel(t,home+new Vector2(5.2f,-2.6f),new Vector2(-1,.16f).Normalized(),_=>1.0875f,_=>0,"Walk",
                (p,w)=>(On(home+new Vector2(-1.2f-.35f*t,5.6f-.12f*t),.72f),On(p,1.42f)+new Vector3(-.75f,0,0),42))),
            ["forage"]=new(6.6f,t=>{Work(t);
                float k=Ease(2.7f,4.0f,t);
                var focus=hill.Position+new Vector3(.55f-.25f*k,1.32f-.16f*k,-.1f);
                Aim(hill.Position+new Vector3(-1.55f+.55f*k,1.38f-.1f*k,6.3f-2.5f*k),focus+new Vector3(.75f*(1-k),.15f*(1-k),0),42-3*k);
            },()=>{var at=home+new Vector2(2.4f,-1.4f);moss.Plant(Land,at,1.66f);Mound(at,1.66f);}),
            ["rise"]=new(5.4f,t=>{Tower(t);
                float k=Ease(.8f,2.9f,t);
                Look(home+new Vector2(-2.15f-.15f*t,6.4f),.92f,home+new Vector2(.05f,-1.4f),Mathf.Lerp(1.55f,2.32f,k),47);
            },()=>{moss.Plant(Land,home+new Vector2(1.65f,-1.7f),1.86f);Wren(home+new Vector2(-2.15f,1.75f),new Vector2(2.0f,-2.4f));}),
            ["meet"]=new(5.0f,t=>{moss.Pose("Reach",.24f+t/moss.Length("Reach")*.72f);
                Look(home+new Vector2(-1.0f+.16f*t,5.3f),1.34f,home+new Vector2(-.35f,-.35f),1.50f,38);
            },()=>{moss.Plant(Land,home+new Vector2(2.35f,-.75f),1.44f);Wren(home+new Vector2(-1.22f,-.12f),new Vector2(1,-.12f));}),
            ["ride"]=new(5.2f,t=>Travel(t,home+new Vector2(10.5f,-2.2f),new Vector2(-1,.10f).Normalized(),
                s=>Mathf.Lerp(3.876f,6.863f,Ease(1.5f,3.0f,s)),s=>Ease(1.5f,3.0f,s),"Trot",
                (p,w)=>{float a=Mathf.Lerp(.55f,-.42f,Ease(0,5.2f,t));
                    var side=new Vector2(-w.Y,w.X);if(side.Y<0)side=-side;
                    return (On(p+w*(6.6f*Mathf.Sin(a)+.3f)+side*(6.9f*Mathf.Cos(a)),1.55f),On(p+w*.55f,1.92f),45);}),
                ()=>moss.Saddle(true)),
            ["rest"]=new(5.0f,t=>{moss.Pose("Rest",.1f+t/moss.Length("Rest"));
                Look(home+new Vector2(-.3f+.10f*t,6.6f-.08f*t),1.12f,home+new Vector2(-.05f,-.9f),1.38f,41);
            },()=>{moss.Plant(Land,home+new Vector2(1.15f,-1.5f),2.45f);Wren(home+new Vector2(-1.85f,-.35f),new Vector2(.5f,1));}),
            ["face"]=new(3.0f,t=>{moss.Pose("Idle",.3f+t/moss.Length("Idle"));
                var skull=moss.Bone("Skull");
                Aim(skull+new Vector3(-1.45f+.1f*t,.02f,2.75f),skull+new Vector3(-.22f,-.10f,.1f),33);
            },()=>moss.Plant(Land,home+new Vector2(1.6f,-1),1.95f)),
            ["family"]=Family(),
            // The camera drops a little with the landing.
            ["flip"]=new(5.3f,t=>{
                float began=.4f,flip=moss.Length("Backflip");
                if(t<began)moss.Pose("Stand",(t-began)/moss.Length("Stand"));
                else if(t<began+flip)moss.Pose("Backflip",Math.Min((t-began)/flip,.9999f));
                else moss.Pose("Stand",(t-began-flip)/moss.Length("Stand"));
                float s=t-began-2.4f,jolt=s<0?0:.10f*Mathf.Exp(-7*s)*Mathf.Cos(s*34);
                Look(home+new Vector2(-2.3f,10.2f),1.25f-jolt,home+new Vector2(-.1f,-1.6f),3.35f-jolt,50);
            },()=>{moss.Plant(Land,home+new Vector2(1.1f,-1.9f),1.75f);Wren(home+new Vector2(-3.1f,.9f),new Vector2(3.2f,-2.6f));}),
            // The key image leaves the left side of a wide frame open for the title.
            ["key"]=new(1,t=>{},()=>{
                moss.Plant(Land,home+new Vector2(2.6f,-1.9f),1.92f);moss.Pose("Stand",.93f);
                Wren(home+new Vector2(-.55f,1.25f),new Vector2(2.4f,-3f));
                Look(home+new Vector2(-1.25f,6.5f),.62f,home+new Vector2(.35f,-1.2f),2.42f,43);}),
            ["tall"]=new(1,t=>{},()=>{
                moss.Plant(Land,home+new Vector2(.95f,-1.9f),2.0f);moss.Pose("Stand",.93f);
                Wren(home+new Vector2(-1.0f,1.75f),new Vector2(1.6f,-3f));
                Look(home+new Vector2(-1.05f,7.6f),.66f,home+new Vector2(.02f,-1.4f),2.75f,54);}),
        };
        // Orthographic design views on a plain ground. Only the actor's layer draws.
        const uint Sheet=1u<<10;
        void Plain(bool on){
            lens.CullMask=on?Sheet:0xfffffu;
            lens.Projection=on?Camera3D.ProjectionType.Orthogonal:Camera3D.ProjectionType.Perspective;
            lens.Environment=on?new Godot.Environment{BackgroundMode=Godot.Environment.BGMode.Color,BackgroundColor=new Color("e9dcbd")}:null;
            foreach(MeshInstance3D m in moss.FindChildren("*","MeshInstance3D",true,false).Concat(traveler.FindChildren("*","MeshInstance3D",true,false)))
                m.Layers=on?3|Sheet:3;
        }
        Take Turn(string clip,float phase,float yaw,bool tack=false)=>new(1,t=>{},()=>{
            moss.Position=Vector3.Up*200;moss.Rotation=Vector3.Zero;
            moss.Level();moss.Saddle(tack);moss.Pose(clip,phase);
            Plain(true);
            float a=Mathf.DegToRad(yaw);
            var focus=moss.Position+new Vector3(0,2.2f,.3f);
            lens.Size=5.2f;lens.Position=focus+20*new Vector3(Mathf.Sin(a),yaw%90==0?0:.13f,-Mathf.Cos(a));lens.LookAt(focus);
        });
        takes["side"]=Turn("Idle",0,-90);takes["front"]=Turn("Idle",0,0);takes["rear"]=Turn("Idle",0,180);
        takes["quarter"]=Turn("Idle",0,-42);takes["upright"]=Turn("Stand",0,-90);takes["upfront"]=Turn("Stand",0,-28);
        takes["tack"]=Turn("Idle",0,-90,true);takes["sit"]=Turn("Rest",0,-40);
        // Every clip in turn from one fixed view, for judging the animation alone.
        var reel=new (string Clip,float Seconds)[]{("Idle",3.6f),("Walk",3.2f),("Trot",2.2f),("Run",2.4f),("Alert",3.5f),("Reach",3),("Forage",7),("Rise",1.8f),("Stand",4),("Rest",4),("Backflip",4)};
        takes["clips"]=new(reel.Sum(r=>r.Seconds),t=>{
            int i=0;
            while(i<reel.Length-1&&t>=reel[i].Seconds-.001f)t-=reel[i++].Seconds;
            moss.Pose(reel[i].Clip,t/moss.Length(reel[i].Clip));
            if(reel[i].Clip=="Backflip"){lens.Size=8.4f;lens.Position=new(lens.Position.X,moss.Position.Y+6.4f,lens.Position.Z);}
        },()=>Turn("Idle",0,-62).Setup());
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
            traveler.Hide();hill.Hide();swarm.Hide();moss.Saddle(false);Plain(false);
            foreach(var b in herd)b.Body.Hide();hunter.Hide();
            take.Setup?.Invoke();last=-1;
            float Number(string s)=>float.Parse(s,System.Globalization.CultureInfo.InvariantCulture);
            if(!film){
                take.Frame(part.Length>1?Number(part[1]):take.Seconds/2);
                await Save(part[0]);
                continue;
            }
            int count=Mathf.RoundToInt(take.Seconds*30),begin=0,end=count;
            if(part.Length>1){var range=part[1].Split(':');begin=(int)(Number(range[0])*30);end=Math.Min(count,(int)(Number(range[1])*30));}
            for(int i=begin;i<end;i++){take.Frame(i/30f);if(traveler.Visible)traveler.Animate(1/30f,0);await Save($"{part[0]}-{i:000}");}
            GD.Print($"Take {part[0]} {end-begin} frames");
        }
        RenderingServer.RenderLoopEnabled=true;
    }

    static MultiMeshInstance3D Swarm()
    {
        using var s=new SurfaceTool();
        s.Begin(Mesh.PrimitiveType.Triangles);
        void Tri(Vector3 a,Vector3 b,Vector3 c,Color k){s.SetColor(k);s.AddVertex(a);s.AddVertex(b);s.AddVertex(c);}
        var body=new Color("3a1f22");var wing=new Color("ffe9b0");
        Tri(new(0,0,-.022f),new(.007f,0,.006f),new(-.007f,0,.006f),body);
        Tri(new(0,0,.022f),new(-.007f,0,.006f),new(.007f,0,.006f),body);
        foreach(int m in new[]{-1,1})Tri(new(0,.003f,-.003f),new(.038f*m,.018f,.012f),new(.020f*m,.010f,.026f),wing);
        var paint=new ShaderMaterial{Shader=new Shader{Code="shader_type spatial;render_mode unshaded,cull_disabled;void fragment(){ALBEDO=OUTPUT_IS_SRGB?COLOR.rgb:pow(COLOR.rgb,vec3(2.2));}"}};
        return new MultiMeshInstance3D{Multimesh=new MultiMesh{TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,Mesh=s.Commit(),InstanceCount=90},
            MaterialOverride=paint,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,ExtraCullMargin=4};
    }

    static void Fly(MultiMesh flock,Vector3 origin,float t,float amount)
    {
        var r=new Random(4);
        float R()=>r.NextSingle();
        for(int i=0;i<flock.InstanceCount;i++){
            float a=R()*Mathf.Tau,spin=(R()-.5f)*2.4f,size=.18f+R()*R()*1.25f,up=R()*1.1f-.45f,wob=1+R()*3,scale=.8f+R()*.7f;
            bool on=R()<amount;
            a+=t*spin;
            var p=origin+new Vector3(Mathf.Cos(a)*size,up+.12f*Mathf.Sin(t*wob+a)+size*.25f,Mathf.Sin(a)*size);
            var basis=Basis.FromEuler(new(.4f*Mathf.Sin(t*wob*2),-a+(spin>0?0:Mathf.Pi),.6f*Mathf.Sin(t*31+i))).Scaled(Vector3.One*(on?scale:.0001f));
            flock.SetInstanceTransform(i,new(basis,p));
        }
    }
}
