using Godot;
using System;
using System.IO;
using static System.MathF;

// Standalone art review. These are the gameplay rigs and real speeds on a
// level strip. No gameplay state, input simulation or user profile is needed.
public partial class StrideStudy : Node3D {
    Camera3D lens;
    CharacterBody3D origin;
    WalkerVisual person;
    RaptorVisual hunter;
    BrackenVisual mount;
    const int Rate=48;
    void Course(){
        Day.Create(this);
        RenderingServer.DirectionalShadowAtlasSetSize(1536,true);
        GetViewport().Msaa3D=Viewport.Msaa.Disabled;
        var light=GetNode<DirectionalLight3D>("MorningSun");
        light.DirectionalShadowMode=DirectionalLight3D.ShadowMode.Orthogonal;
        light.DirectionalShadowMaxDistance=21;
        light.ShadowNormalBias=.85f;
        var haze=GetNode<WorldEnvironment>("SeaHaze").Environment;
        haze.FogDensity=.023f;
        haze.FogLightColor=new Color("a2b6af");
        var brush=new Shader{Code=@"shader_type spatial;
varying vec3 local;
void vertex(){local=VERTEX;}
float h(vec2 p){return fract(sin(dot(p, vec2(12.911,78.32)))*273.53);}
float n(vec2 p){vec2 a=floor(p), f=smoothstep(vec2(0.),vec2(1.),fract(p));return mix(mix(h(a),h(a+vec2(1,0)),f.x),mix(h(a+vec2(0,1)),h(a+1.),f.x),f.y);}
void fragment(){
vec2 p=local.xz;
float dry=1.-smoothstep(.9,2.75,abs(p.x)+.66*n(p*.92)-.31);
float tint=.43*n(p*.35)+.2*n(p*2.)+.18*n(p*5.1)+.19*h(floor(p*31.));
ALBEDO=mix(mix(vec3(.19,.24,.13),vec3(.63,.67,.36),tint),mix(vec3(.39,.284,.19),vec3(.77,.64,.43),tint),dry);
ROUGHNESS=.99;
}"};
        AddChild(new MeshInstance3D{Mesh=new PlaneMesh{Size=new(170,190)},MaterialOverride=new ShaderMaterial{Shader=brush}});
        var plants=new Flora();
        AddChild(plants);
        plants.Populate(417,(x,z)=>x is >=-4 and <24 && Abs(z)<26 ? 3f:-5f,
            (x,z)=>x<4||x>24||Abs(z)>26,(x,z)=>Abs(x));
        plants.Position=Vector3.Down*3;
        // Low, irregular skyline beyond the nearer stands of spruce.
        var rng=new Random(7);
        for(int j=-12;j<=12;j++){
            float height=9+rng.Next(14);
            AddChild(new MeshInstance3D{
                Mesh=new CylinderMesh{TopRadius=rng.Next(4),BottomRadius=14,Height=height,RadialSegments=7,Rings=0},
                Position=new(42, height*.5f-2,j*6),Rotation=new(.08f,rng.Next(8),.11f),
                MaterialOverride=new StandardMaterial3D{AlbedoColor=new Color("435353"),Roughness=1}
            });
        }
        AddChild(lens=new Camera3D{Fov=37,Near=.08f,Far=115,Current=true});
        AddChild(origin=new CharacterBody3D());
        origin.AddChild(person=new WalkerVisual());
        origin.AddChild(mount=new BrackenVisual());
        mount.SetRider(true);
        origin.AddChild(hunter=new RaptorVisual());
    }
    public override async void _Ready(){
        try{
            Course();
            string directory=OS.GetEnvironment("FERNSHORE_SHOTS");
            if(string.IsNullOrWhiteSpace(directory))directory=ProjectSettings.GlobalizePath("user://stride");
            Directory.CreateDirectory(directory);
            bool small=OS.GetEnvironment("FERN_SAMPLE")=="1";
            var start=Time.GetTicksMsec();
            int i=0;
            string track=OS.GetEnvironment("FERN_TRACK");
            foreach(int which in new[]{0,1,2}){
                person.Visible=which==0;mount.Visible=which==1;hunter.Visible=which==2;
                int frames=which==1?168:120;
                if (track.Length>0 && track!=which.ToString()) { i+=frames; continue; }
                float z=which==1?15:9;
                for(int k=-24;k<frames;k++){
                    float progress=k/(float)(frames-1);
                    float weight=Mathf.SmoothStep(.15f,.47f,progress);
                    float speed=which switch {0=>Mathf.Lerp(4.7f,7.5f,weight),1=>Mathf.Lerp(5.7f,10,weight),_=>6.65f};
                    for(int sub=0;sub<2;sub++){
                        const float dt=1f/(Rate*2);
                        z-=dt*speed;
                        origin.Position=new(0,.004f,z);
                        if(which==0)person.Animate(dt,speed);
                        else if(which==1)mount.Animate(dt,speed);
                        else hunter.Pose(dt,speed,"chase",0);
                    }
                    if(k<0||small&&k!=frames/2)continue;
                    float a=which==0?-.69f+progress*.97f:which==1?.35f-.62f*progress:-.51f+.75f*progress;
                    float radius=which switch {0=>3.43f,1=>7.85f,_=>5.94f};
                    float y=which switch {0=>.87f,1=>1.81f,_=>1.04f};
                    var mark=new Vector3(0,y,z+(which==1?.44f:which==2?.38f:-.12f));
                    lens.Position=mark+new Vector3(-Cos(a)*radius,.13f*radius,Sin(a)*radius);
                    lens.LookAt(mark);
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    using var frame=GetViewport().GetTexture().GetImage();
                    if(frame.SavePng(Path.Combine(directory,$"take-{i:000}.png"))!=Error.Ok)throw new IOException();
                    if(i++%24==0||small)GD.Print($"Frame {i} in {(Time.GetTicksMsec()-start)/1000.0:0.0}s");
                }
            }
            Expedition.Quit(GetTree());
        }catch(Exception ex){GD.PrintErr("FAIL "+ex);Expedition.Quit(GetTree(),1);}
    }
}
