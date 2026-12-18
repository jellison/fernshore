using Godot;
using System;
using static System.MathF;

// Lightweight, fixed daylight. All surface markings are in beach coordinates,
// so there is no independent clock or animated water in this motion study.
public static class Studio
{
    const string Shore = @"
shader_type spatial;
render_mode diffuse_lambert, specular_disabled;
uniform sampler2D grain : repeat_enable, filter_linear_mipmap;
varying vec2 p;
void vertex(){p=VERTEX.xz;}
void fragment(){
    vec2 uv=p.yx;
    vec3 a=texture(grain,uv*.016).rgb;
    vec3 b=texture(grain,uv*.142).rgb;
    float d=texture(grain,uv*.67).r;
    float run=p.x-4.9-.42*sin(.64*p.y)-.16*sin(1.7*p.y)-.24*(a.g-.5);
    float r=.53*a.r+.25*a.g+.22*b.b;
    float dust=.7*b.g+.30*d;
    float wash=smoothstep(-1.75,.05,run);
    float ripple=sin(uv.y*19.+uv.x*3.+5.*a.g+3.*a.r);
    vec3 sand=mix(vec3(.647,.526,.400),vec3(.897,.799,.618),r);
    sand+=(dust-.5)*.092+(d-.5)*.084+.012*ripple;
    sand=mix(sand,vec3(.555,.523,.442),wash*.72);
    vec3 color=sand;
    if(run>-.35){
        float shine=texture(grain,vec2(uv.x*.007,uv.y*.09)).r;
        float glint=smoothstep(.75,.885,shine);
        vec3 water=mix(vec3(.42,.665,.65),vec3(.375,.573,.613),smoothstep(0.,11.,run));
        water+=(shine-.5)*.114+.11*glint;
        water=mix(water,vec3(.755,.80,.8),smoothstep(3.,47.,run)*.82);
        float edge=run+.07*(b.g-.5);
        water=mix(water,vec3(.96,.91,.79),.79*(1.-smoothstep(.02,.19,abs(edge-.08))));
        color=mix(sand,water,smoothstep(-.14,.04,edge));
    }
    ALBEDO=OUTPUT_IS_SRGB ? color : pow(color,vec3(2.2));
    ROUGHNESS=1.;
}";
    const string Air = @"
shader_type sky;
void sky(){
    vec3 d=EYEDIR;
    float h=max(.0,d.y);
    float g=clamp(.52-.38*d.z,0.,1.);
    vec3 low=mix(vec3(.788,.824,.806),vec3(1.,.922,.772),g);
    vec3 high=mix(vec3(.44,.627,.686),vec3(.705,.784,.786),g);
    vec3 color=mix(low,high,1.-exp(-6.4*h));
    float haze = .122+.016*sin(9.*d.z)+.006*cos(18.*d.z);
    color+=.041*exp(-43.*abs(h-haze));
    COLOR=color;
}";

    public static void Create(Node3D root)
    {
        RenderingServer.DirectionalShadowAtlasSetSize(1024,true);
        var rand = new Random(851);
        float R()=>rand.NextSingle();
        var sky=new Sky {
            SkyMaterial=new ShaderMaterial {Shader=new Shader {Code=Air}},
            RadianceSize=Sky.RadianceSizeEnum.Size64
        };
        root.AddChild(new WorldEnvironment {Environment=new Godot.Environment{
            BackgroundMode=Godot.Environment.BGMode.Sky, Sky=sky,
            AmbientLightSource=Godot.Environment.AmbientSource.Color,
            AmbientLightColor=new Color("b4cad7"),AmbientLightEnergy=.39f,
            AmbientLightSkyContribution=0, ReflectedLightSource=Godot.Environment.ReflectionSource.Disabled
        }});
        var sun=new DirectionalLight3D {LightColor=new Color("ffe4bd"),LightEnergy=.95f,
            ShadowEnabled=true,DirectionalShadowMode=DirectionalLight3D.ShadowMode.Orthogonal,
            ShadowNormalBias=.47f,ShadowBias=.039f,DirectionalShadowMaxDistance=15.5f,
            DirectionalShadowFadeStart=.86f};
        root.AddChild(sun);
        sun.LookAt(new Vector3(.57f,-.88f,.57f));
        var rim=new DirectionalLight3D {LightColor=new Color("ffefd3"),LightEnergy=.58f};
        root.AddChild(rim);
        rim.LookAt(new Vector3(-1f,-.32f,.12f));

        // A mipmapped sand texture gives fine detail near the camera and
        // suppresses crawling high frequencies further down the shore.
        byte[] pixels=new byte[256*256*3];
        rand.NextBytes(pixels);
        using var image=Image.CreateFromData(256,256,false,Image.Format.Rgb8,pixels);
        image.GenerateMipmaps();
        var strand=new ShaderMaterial {Shader=new Shader{Code=Shore}};
        strand.SetShaderParameter("grain",ImageTexture.CreateFromImage(image));
        root.AddChild(new MeshInstance3D {Mesh=new PlaneMesh {Size=new(160,440)},MaterialOverride=strand,
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off});

        // All stony headlands, distant fir silhouettes and gravel share one
        // vertex-painted draw. The sun casts shadows only from the actor.
        using var mesh=new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        void Tri(Vector3 a,Vector3 b,Vector3 c,Color color)
        {
            mesh.SetColor(color);
            mesh.AddVertex(a);mesh.AddVertex(b);mesh.AddVertex(c);
        }
        for(int band=0;band<3;band++)
        {
            float x=band==0?48:band==1?32:19;
            Color paint=new Color(band==0?"c6ceca":band==1?"a6b9b6":"879e9c");
            Vector3 prev=default;
            for(int i=0;i<=500;i++)
            {
                float z=(i-250)*.59f;
                float q=z+band*26.6f;
                float y=(band==0?4.45f:band==1?1.52f:-.61f)
                    +(band==0?1.5f:.83f)*(1.58f*Cos(q*.187f)+.77f*Sin(q*.46f)+.35f*Cos(q*1.52f))
                    +.39f*R();
                var top=new Vector3(x+R()*.19f,y,z);
                if (i>0 && Max(prev.Y,y)>0){
                    var A=new Vector3(x,-.3f,prev.Z);
                    var B=new Vector3(x,-.3f,z);
                    var c=paint.Lerp(new Color("87a09d"),.075f*R());
                    Tri(A,prev,B,c); Tri(B,prev,top,c);
                    if(band==2 && y>.04f && R()<.75f)
                    {
                        float t=.34f+R()*.95f;
                        Vector3 p=top-Vector3.Up*.26f;
                        Vector3 w=Vector3.Back*t*.17f;
                        Tri(p-w,p+w,p+Vector3.Up*t,paint);
                        Tri(p-.64f*w+.32f*t*Vector3.Up,p+.64f*w+.32f*t*Vector3.Up,p+Vector3.Up*t*1.24f,paint);
                    }
                }
                prev=top;
            }
        }
        // Low, scattered pebbles give a stationary reference for each plant.
        for(int i=0;i<450;i++)
        {
            float x=-3.5f+8.05f*R();
            if(Abs(x)<1f && R()<.84f) continue;
            Vector3 center=new(x,-.006f,(R()-.5f)*86);
            float size=.015f+.069f*Pow(R(),3f);
            var top=center+new Vector3(.23f,.44f,.1f)*size;
            var stone=new Color("998170").Lerp(new Color("665f57"),R());
            Vector3 edge=center+new Vector3(size,0,0);
            for(int k=1;k<=6;k++)
            {
                float a=k*Tau/6;
                Vector3 next=center+new Vector3(Cos(a)*size,0,.69f*Sin(a)*size);
                Tri(top,edge,next,stone.Lerp(new Color("edd3a8"),.095f+.23f*R()));
                edge=next;
            }
        }
        var tint=new ShaderMaterial {Shader=new Shader {Code=@"shader_type spatial;
render_mode unshaded,cull_disabled;
void fragment(){ALBEDO=OUTPUT_IS_SRGB?COLOR.rgb:pow(COLOR.rgb,vec3(2.2));}"}};
        root.AddChild(new MeshInstance3D {Mesh=mesh.Commit(),MaterialOverride=tint,
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off});
    }
}
