using Godot;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;

// The trees on the distant squares. Each stands where TreeAt says one grows, so it is
// there on arrival. From afar a tree is a few flat triangles that face the eye.
public partial class Coast
{
    internal sealed partial class FarLand
    {
        const int Slots=Flora.TreeSlots;
        internal sealed class Wood
        {
            // The trees of a whole coarse square, tile by tile. Finer squares share them.
            public Flora.Trunk[][] Trees;
            // One for every tree of this square in the same order, or null if it has none.
            public MultiMesh Mesh;
            public int Version,Cuts,Count;
        }

        // Working out where trees stand takes much longer than drawing them, so it is
        // done once for a coarse square and the finer ones take their share.
        bool NeedsTrees(Node node,out bool later)
        {
            later=false;
            if(node.Ground is {Sea:true} || !Detailed(node.Key))return false;
            later=node.Ground==null;
            if(node.Wood is {} now && (now.Version!=node.Version || now.Cuts!=node.Cuts))return true;
            if(node.Key.Level==Wooded)
            {
                if(node.Wood!=null)return false;
                later|=!LandReady(node);
                return true;
            }
            var above=node.Parent.Wood;
            later|=above==null;
            return node.Wood==null || above!=null && node.Wood.Trees!=above.Trees;
        }
        Task<Wood> StartPlanting(Node node)
        {
            node.Planting=true;
            var (key,version,cuts)=(node.Key,node.Version,node.Cuts);
            var trees=(key.Level==Wooded?node:node.Parent).Wood?.Trees;
            return Crew.Far.Run(()=>Plant(key,trees,version,cuts),_left);
        }

        // Three rows of a pose, and what FarTrees.gdshader has to know about a tree.
        const int Numbers=16;
        [ThreadStatic] static float[] _rows;

        // A pure function of the seed, the hoe and the axe, safe on any thread.
        Wood Plant(Key key,Flora.Trunk[][] trees,int version,int cuts)
        {
            const int all=(Cells*Finest<<Wooded)/Tile;
            int side=key.Size/Tile;
            var first=key.Corner/Tile;
            trees??=Survey(first,all);
            var rows=_rows??=new float[all*all*Slots*Numbers];
            float low=float.PositiveInfinity,high=float.NegativeInfinity;
            int count=0,left=first.X&(all-1),top=first.Y&(all-1);
            for(int z=0;z<side;z++)
            for(int x=0;x<side;x++)
            {
                uint felled=_felled.GetValueOrDefault(first+new Vector2I(x,z));
                foreach(var tree in trees[(top+z)*all+left+x])
                {
                    float y=Rooted(tree),size=(felled>>tree.Slot&1)!=0?0:tree.Size;
                    low=Math.Min(low,y);high=Math.Max(high,y);
                    var row=rows.AsSpan(count++*Numbers,Numbers);
                    row.Clear();
                    row[0]=row[5]=row[10]=size;
                    row[3]=tree.X-key.Corner.X;row[7]=y;row[11]=tree.Z-key.Corner.Y;
                    row[12]=tree.Kind;row[13]=tree.Turn;row[14]=tree.Turn*7.13f%1;
                }
            }
            var made=new Wood{Trees=trees,Version=version,Cuts=cuts,Count=count};
            if(count==0)return made;
            made.Mesh=new MultiMesh{TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,UseCustomData=true,Mesh=_models[key.Level],
                CustomAabb=new(new(0,low-1,0),new(key.Size,high-low+18,key.Size)),InstanceCount=count};
            RenderingServer.MultimeshSetBuffer(made.Mesh.GetRid(),rows.AsSpan(0,count*Numbers));
            return made;
        }
        Flora.Trunk[][] Survey(Vector2I first,int all)
        {
            var trees=new Flora.Trunk[all*all][];
            var found=new List<Flora.Trunk>();
            for(int n=0;n<trees.Length;n++)
            {
                _left.ThrowIfCancellationRequested();
                var tile=first+new Vector2I(n%all,n/all);
                found.Clear();
                var middle=tile*Tile+new Vector2I(Tile/2,Tile/2);
                // The shore is a slope of one in ten, so nothing grows on a tile this far out.
                if(_land.CoastalField(middle.X,middle.Y)>-40)
                {
                    var glance=Coast.Survey.Glance(_land,tile);
                    for(int slot=0;slot<Slots;slot++)
                        if(_trees.TreeAt(tile,slot,glance,out var tree))found.Add(tree);
                }
                trees[n]=found.Count==0?Array.Empty<Flora.Trunk>():found.ToArray();
            }
            return trees;
        }
        // The ground below a tree with any hoe work.
        float Rooted(in Flora.Trunk tree)
        {
            if(_land._reshaped.IsEmpty)return tree.Y;
            int i=(int)MathF.Floor(tree.X),j=(int)MathF.Floor(tree.Z);
            bool changed=false;
            float At(int x,int z)
            {
                if(_land._reshaped.TryGetValue(SampleKey(x,z),out float h)){changed=true;return h;}
                return float.NaN;
            }
            float a=At(i,j),b=At(i+1,j),c=At(i,j+1),d=At(i+1,j+1);
            if(!changed)return tree.Y;
            float Fill(float h,int x,int z)=>float.IsNaN(h)?_land.NaturalVertex(x,z):h;
            return Across(Fill(a,i,j),Fill(b,i+1,j),Fill(c,i,j+1),Fill(d,i+1,j+1),tree.X-i,tree.Z-j);
        }

        void DrawWood(Node node,Wood wood)
        {
            var was=node.Wood?.Mesh;
            node.Wood=wood;
            node.Drawn.Trees.Multimesh=wood.Mesh;
            was?.Dispose();
            node.Drawn.Land.MaterialOverride=null;
            if(node.Seen!=_look)return;
            Dress(node);
            if(Meets(node.Key))_joined=false;
        }

        // The felled trees of every tile, one bit for each spot.
        readonly ConcurrentDictionary<Vector2I,uint> _felled=new();
        void TreeChanged(long id,bool down)
        {
            var tile=Flora.TreeTile(id);
            uint slot=1u<<(int)(id&31),slots=_felled.GetValueOrDefault(tile);
            _felled[tile]=down?slots|slot:slots&~slot;
            var key=Key.At(0,tile*Tile);
            for(;key.Level<=Wooded;key=key.Parent)
                if(_nodes.TryGetValue(key,out var node)){node.Cuts++;_settled=false;}
        }
        // Which one of a square's trees stands on a spot.
        static bool Find(Node node,Vector2I tile,int slot,out int at,out Flora.Trunk tree)
        {
            const int all=(Cells*Finest<<Wooded)/Tile;
            var first=node.Key.Corner/Tile;
            var here=tile-first;
            at=0;tree=default;
            for(int n=0,side=node.Key.Size/Tile;n<=here.Y*side+here.X;n++)
            {
                var trees=node.Wood.Trees[((first.Y&(all-1))+n/side)*all+(first.X&(all-1))+n%side];
                if(n<here.Y*side+here.X){at+=trees.Length;continue;}
                int spot=Array.FindIndex(trees,t=>t.Slot==slot);
                if(spot<0)return false;
                at+=spot;tree=trees[spot];
            }
            return true;
        }
    }
}
