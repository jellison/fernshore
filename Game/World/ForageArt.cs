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

    public static ForageArt Create(string kind,int index,bool shore,Mesh tree=null)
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
        var mesh=tree??Library[key+index%3];
        return new ForageArt
        {
            whole=mesh, cut=tree==null?Library[key+"cut"+index%3]:null, Mesh=mesh, ExtraCullMargin=.11f,
            MaterialOverride=tree!=null?null:kind switch {
                "stone"=>flint??=Paint(),
                "timber" or "wood"=>bark??=Paint(wood:true),
                _=>herbs??=Paint(grows:true)
            },
            VisibilityRangeEnd=large?95:82,VisibilityRangeEndMargin=4
        };
    }

    public void Display(bool spent,bool covered)
    {
        if(Spent!=spent)
        {
            Spent=spent;
            if(cut!=null)Mesh=spent?cut:whole;
        }
        Visible=!covered && (!spent || cut!=null);
    }
}
