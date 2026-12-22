using Godot;
using System;
using System.Collections.Generic;

// Grip-space Blender meshes are shared by the camera, local player and
// visitors. Retain resources only, never the imported staging nodes.
internal static class FieldKit
{
    private static readonly Dictionary<string, Mesh> meshes = new();
    private static ShaderMaterial paint;
    internal static ShaderMaterial Paint => paint ??= new ShaderMaterial {
        Shader = GD.Load<Shader>("res://Art/Equipment.gdshader")
    };

    internal static bool Carried(string item) => item is "axe" or "hammer" or "hoe" or "spear" or "bloom";

    internal static Mesh Shape(string name)
    {
        if (meshes.TryGetValue(name, out var mesh)) return mesh;
        var file = name == "pipe" ? "Reed" : "FieldKit";
        var source = GD.Load<PackedScene>($"res://Art/{file}.glb").Instantiate<Node3D>();
        try
        {
            foreach (MeshInstance3D part in source.FindChildren("*","MeshInstance3D",true,false))
            {
                string key = part.Name == "ReedPipe" ? "pipe" : part.Name.ToString().ToLowerInvariant();
                meshes[key] = part.Mesh;
            }
        }
        finally { source.Free(); }
        return meshes.TryGetValue(name,out mesh) ? mesh : throw new InvalidOperationException(name);
    }

    internal static MeshInstance3D Part(string label) => new() {
        Name = label, Layers = 3, MaterialOverride = Paint, Visible = false
    };
}
