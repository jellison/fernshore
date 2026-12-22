using Godot;
using System.Collections.Generic;

// One import for the entire session. The two soft pieces use the live
// animal's named bones. The other pieces are authored around local zero.
public partial class RecoveryArt : Node3D
{
    static readonly Dictionary<string,(Mesh Mesh, Skin Skin)> parts = new();
    public bool Loose { get; set; }

    internal static MeshInstance3D Part(string name)
    {
        if(parts.Count==0){
            var source=GD.Load<PackedScene>("res://Art/Recovery.glb").Instantiate<Node3D>();
            try {
                foreach(MeshInstance3D node in source.FindChildren("*","MeshInstance3D",true,false))
                    parts.Add(node.Name.ToString(),(node.Mesh,node.Skin));
            } finally {
                source.Free();
            }
        }
        var part=parts[name];
        var instance=new MeshInstance3D{Name=name,Mesh=part.Mesh,MaterialOverride=FieldKit.Paint,Layers=3};
        if(part.Skin!=null){
            instance.Skin=part.Skin;
            instance.Skeleton="..";
            instance.ExtraCullMargin=1.5f;
        }
        return instance;
    }

    public override void _Ready()
    {
        var model=Part(Loose?"Pouch":"TrailMarker");
        if(Loose)model.Name="Bundle";
        AddChild(model);
    }
}
