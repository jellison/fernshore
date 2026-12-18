using Godot;

public static class Day
{
    public static void Create(Node3D root)
    {
        var sky = new ShaderMaterial {Shader=GD.Load<Shader>("res://World/Sky.gdshader")};
        var env = new Godot.Environment {
            BackgroundMode=Godot.Environment.BGMode.Sky,
            Sky=new Sky { SkyMaterial=sky, RadianceSize=Sky.RadianceSizeEnum.Size128 },
            AmbientLightSource=Godot.Environment.AmbientSource.Color,
            AmbientLightColor=new Color("c7ddfc"), AmbientLightEnergy=.38f, AmbientLightSkyContribution=0,
            ReflectedLightSource=Godot.Environment.ReflectionSource.Sky,
            FogEnabled=true,FogLightColor=new Color("b6c6da"),FogDensity=.0061f,
            FogSunScatter=.09f,FogSkyAffect=.06f
        };
        root.AddChild(new WorldEnvironment { Name="SeaHaze", Environment=env });
        var light=new DirectionalLight3D {Name="MorningSun",LightColor=new Color("ffe1b0"),
            LightEnergy=.72f,ShadowEnabled=true,DirectionalShadowMaxDistance=85,
            DirectionalShadowBlendSplits=true,ShadowNormalBias=1.5f,ShadowBias=.07f};
        root.AddChild(light);
        light.LookAt(new Vector3(.83f,-.88f,-.40f),Vector3.Up);
        var rim=new DirectionalLight3D {Name="SkyBounce",LightColor=new Color("fff1d8"),LightEnergy=.135f};
        root.AddChild(rim);
        rim.LookAt(new Vector3(.35f,-.2f,.86f),Vector3.Up);
    }
}
