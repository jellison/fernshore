using Godot;
using System.Collections.Generic;

// One instance and one vertex-painted surface per site. A spent patch swaps
// meshes in place. Placement, shade, culling and edit ownership stay together.
public partial class ForageArt : MeshInstance3D
{
    private static readonly Dictionary<string,Mesh> Library=new();
    private static ShaderMaterial herbs, bark, flint;
    private Mesh whole, cut;
    public bool Gatherable => Visible && !Spent;
    public bool Spent { get; private set; }

    private static ShaderMaterial Paint(bool grows=false,bool wood=false)
    {
        var mat=Woodland.Material("Forage");
        mat.SetShaderParameter("grows",grows);
        mat.SetShaderParameter("wood",wood);
        mat.SetShaderParameter("bast",GD.Load<Texture2D>("res://World/Bast.png"));
        return mat;
    }

    public static ForageArt Create(string kind,int index,bool shore)
    {
        if(Library.Count==0)
        {
            var sheet=GD.Load<PackedScene>("res://World/Forage.glb").Instantiate<Node3D>();
            try
            {
                foreach(MeshInstance3D part in sheet.FindChildren("*","MeshInstance3D",true,false))
                    Library[part.Name.ToString().ToLowerInvariant()]=part.Mesh;
            }
            finally {sheet.Free();}
        }
        bool large=kind=="timber";
        string key=shore?"shore":kind;
        var mesh=Library[key+index%3];
        return new ForageArt
        {
            whole=mesh, cut=Library[key+"cut"+index%3], Mesh=mesh, ExtraCullMargin=.11f,
            MaterialOverride=kind switch {
                "stone"=>flint??=Paint(),
                "timber" or "wood"=>bark??=Paint(wood:true),
                _=>herbs??=Paint(grows:true)
            },
            VisibilityRangeEnd=large?95:82,VisibilityRangeEndMargin=4
        };
    }

    // A successful strike disables targeting immediately. Hold the standing
    // mesh for a few frames while the tool travels to the point of contact.
    internal bool Striking;
    internal void Impact()
    {
        Striking=false;
        if(Spent)Mesh=cut;
    }

    public void Display(bool spent,bool covered)
    {
        if(Spent!=spent)
        {
            Spent=spent;
            Mesh=spent && !Striking?cut:whole;
        }
        Visible=!covered;
    }
}
