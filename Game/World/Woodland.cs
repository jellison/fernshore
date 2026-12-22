using Godot;

internal static class Woodland
{
    // All surfaces sample the same world-space patches of sun and shade.
    internal static ShaderMaterial Material(string name, string folder="World")
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>($"res://{folder}/{name}.gdshader") };
        material.SetShaderParameter("strata", GD.Load<Texture2D>("res://World/Strata.png"));
        return material;
    }
}
