using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// What a tree looks like from afar. The shapes follow FloraShape: the same tiers of
// branches at the same heights, or the same heap of crowns, seen from the side. They are
// for a tree of size one. Points lie left or right of the trunk and above its foot, and
// FarTrees.gdshader turns them to the eye.
public partial class Coast
{
    internal sealed partial class FarLand
    {
        readonly ArrayMesh[] _models=new ArrayMesh[Wooded+1];
        // Every corner is that of a pine and also that of a broad tree, so one batch draws
        // both. The shader picks one. The shape with fewer corners has its last ones all in
        // one place, where nobody sees them.
        static ArrayMesh TreeOf(int level)
        {
            // Across is in widths of the tree and up in heights. Shade runs from the dark
            // color of its kind to the bright one, and turn says where a side faces.
            List<Color> corners=new(),pine=new(),crown=new();
            List<float> barks=new(),pineBark=new(),crownBark=new();
            void Corner(float across,float up,float shade,float turn){corners.Add(new(across,up,shade,turn));barks.Add(0);}
            void Trunk(float width,float up)
            {
                corners.Add(new(-width,-.05f,0,0));corners.Add(new(0,up,0,0));corners.Add(new(width,-.05f,0,0));
                for(int n=0;n<3;n++)barks.Add(1);
            }
            (corners,barks)=(pine,pineBark);Pine();
            (corners,barks)=(crown,crownBark);Crown();
            int most=Math.Max(pine.Count,crown.Count);
            foreach(var shape in new[]{pine,crown})while(shape.Count<most)shape.Add(default);
            foreach(var bark in new[]{pineBark,crownBark})while(bark.Count<most)bark.Add(0);
            using var arrays=new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            // Not in the color, which the engine multiplies with that of the instance. There
            // is none, and what it takes instead made every tree as dark as its shade.
            arrays[(int)Mesh.ArrayType.Vertex]=pine.Select(c=>new Vector3(c.R,c.G,0)).ToArray();
            arrays[(int)Mesh.ArrayType.TexUV]=pine.Select(c=>new Vector2(c.B,c.A)).ToArray();
            arrays[(int)Mesh.ArrayType.Custom0]=crown.SelectMany(c=>new[]{c.R,c.G,c.B,c.A}).ToArray();
            arrays[(int)Mesh.ArrayType.TexUV2]=pineBark.Zip(crownBark,(a,b)=>new Vector2(a,b)).ToArray();
            var model=new ArrayMesh();
            model.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays,
                flags:(Mesh.ArrayFormat)((long)Mesh.ArrayCustomFormat.RgbaFloat<<(int)Mesh.ArrayFormat.FormatCustom0Shift));
            return model;

            void Pine()
            {
                if(level==Wooded)
                {
                    // Two kilometres away only the outline is left.
                    Corner(-.92f,.16f,.10f,-1);Corner(0,1,.72f,0);Corner(.92f,.16f,.10f,1);
                    return;
                }
                int tiers=level==0?4:2;
                Trunk(level==0?.16f:.22f,.34f);
                for(int tier=0;tier<tiers;tier++)
                {
                    // Two tiers have to reach into each other as four do.
                    float t=tier/(tiers-1f)*(tiers==2?.55f:1),wide=1.12f-.80f*t,low=.255f+.50f*t,high=tier==tiers-1?1:tiers==2?.82f:low+.34f;
                    float shade=.10f+.72f*t;
                    // A lit side and a dark one, with branches that hang at their ends.
                    Corner(-wide,low-.03f,shade+.10f,-1);Corner(0,high,shade*.6f,-.4f);Corner(.05f,low+.035f,shade*.5f,-.2f);
                    Corner(.05f,low+.035f,shade*.5f,.2f);Corner(0,high,shade*.6f,.4f);Corner(wide,low-.01f,shade+.10f,1);
                }
            }

            // Crowns of leaves around a trunk. The middle of each, and how large it is.
            void Crown()
            {
                (float X,float Y,float Wide,float Tall)[] blobs=level switch
                {
                    0=>new[]{(-.52f,.46f,.50f,.17f),(.50f,.52f,.52f,.18f),(-.30f,.68f,.52f,.18f),(.32f,.74f,.46f,.17f),(0,.85f,.50f,.18f)},
                    1=>new[]{(-.34f,.54f,.64f,.24f),(.36f,.60f,.62f,.24f),(0,.81f,.54f,.21f)},
                    _=>new[]{(0f,.66f,.95f,.36f)}
                };
                if(level==0)Trunk(.12f,.5f);
                foreach(var (x,y,wide,tall) in blobs)
                {
                    // Six corners, flat below.
                    var rim=level==Wooded?new[]{(-1f,-.25f),(-.45f,.85f),(.5f,.9f),(1f,-.2f)}:
                        new[]{(-.68f,-.72f),(-1f,.02f),(-.52f,.80f),(.46f,.92f),(1f,.10f),(.62f,-.70f)};
                    void Rim(int n)
                    {
                        var (a,b)=rim[n];
                        Corner(x+a*wide,y+b*tall,.16f+.62f*(.5f+.5f*b)+.12f*(y-.6f),a);
                    }
                    for(int n=1;n+1<rim.Length;n++){Rim(0);Rim(n);Rim(n+1);}
                }
            }
        }

        readonly ShaderMaterial[] _leaves=new ShaderMaterial[2*(Wooded+1)];
        ShaderMaterial LeavesOf(int level,bool edge)
        {
            ref var leaves=ref _leaves[level*2+(edge?1:0)];
            if(leaves!=null)return leaves;
            leaves=Woodland.Material("FarTrees");
            leaves.SetShaderParameter("among_tiles",edge);
            leaves.SetShaderParameter("tiles",_mask);
            return leaves;
        }
    }
}
