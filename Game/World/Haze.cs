using Godot;

// The air over a continent, for the engine. It covers what stands on the detailed tiles.
// Haze.gdshaderinc has the same numbers for everything beyond them.
internal static class Haze
{
    internal const float View=9000;
    // A clear day in the valleys and on the summits, in metres.
    const float Low=1250,High=2500;

    internal static float Clear(float height)=>Mathf.Lerp(Low,High,Mathf.SmoothStep(20,330,height));

    internal static void Fill(Environment env)
    {
        env.FogMode=Environment.FogModeEnum.Exponential;
        env.FogLightColor=new Color(.462f,.612f,.606f);
        env.FogSkyAffect=0;
        env.FogSunScatter=0;
        env.FogDensity=1/Low;
    }
    // Summits stand above most of it.
    internal static void Rise(Environment env,float height)
    {
        float density=1/Clear(height);
        if(Mathf.Abs(density-env.FogDensity)>1e-6f)env.FogDensity=density;
    }
}
