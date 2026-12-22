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
            AmbientLightColor=new Color("bfcee0"), AmbientLightEnergy=.328f, AmbientLightSkyContribution=0,
            ReflectedLightSource=Godot.Environment.ReflectionSource.Sky,
            FogEnabled=true,FogLightColor=new Color("83a69f"),FogDensity=.013f,
            FogSunScatter=.035f,FogSkyAffect=.06f
        };
        root.AddChild(new WorldEnvironment { Name="SeaHaze", Environment=env });
        var light=new DirectionalLight3D {Name="MorningSun",LightColor=new Color("ffe0b7"),
            LightEnergy=.76f,ShadowEnabled=true,DirectionalShadowMaxDistance=57,
            DirectionalShadowBlendSplits=true,ShadowNormalBias=.85f,ShadowBias=.048f};
        root.AddChild(light);
        light.LookAt(new Vector3(.69f,-1.1f,.33f),Vector3.Up);
        var rim=new DirectionalLight3D {Name="SkyBounce",LightColor=new Color("d0dde2"),LightEnergy=.16f};
        root.AddChild(rim);
        rim.LookAt(new Vector3(-.27f,-.27f,-.92f),Vector3.Up);
    }
}
