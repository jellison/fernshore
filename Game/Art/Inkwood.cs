using Godot;

/// <summary>One atlas and a variable-width ink shell on the same animated surface.</summary>
internal static class Inkwood
{
    public static ShaderMaterial Apply(MeshInstance3D mesh, float width)
    {
        var material = (BaseMaterial3D)mesh.GetActiveMaterial(0);
        var paint = new ShaderMaterial { Shader = GD.Load<Shader>("res://Art/Paint.gdshader") };
        paint.SetShaderParameter("atlas", material.AlbedoTexture);
        var ink = new ShaderMaterial { Shader = GD.Load<Shader>("res://Art/Ink.gdshader") };
        ink.SetShaderParameter("weight", width);
        paint.NextPass = ink;
        mesh.MaterialOverride = paint;
        return paint;
    }
}
