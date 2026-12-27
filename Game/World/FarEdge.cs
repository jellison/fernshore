using Godot;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

// Where the detailed tiles end and the distance begins. The distance is left out exactly
// where a tile is shown, whichever tiles those are at the moment, and a skirt closes the
// steps between the two.
public partial class Coast
{
    // One side of a tile, in the order of FarLand.Sides.
    private readonly record struct Rim(Vector3[] Points,Vector3[] Normals,Color[] Colors,Vector2[] Turf,Vector2[] Rough);
    private static Rim[] RimsOf(Surface tile,Survey ground)
    {
        const int count=Tile+1;
        var rims=new Rim[4];
        for(int side=0;side<4;side++)
        {
            T[] Along<T>(T[] all)
            {
                var part=new T[count];
                for(int n=0;all!=null && n<count;n++)part[n]=all[side switch{0=>n*count+Tile,1=>n*count,2=>Tile*count+n,_=>n}];
                return part;
            }
            rims[side]=new(Along(tile.Points),Along(tile.Normals),Along(tile.Colors),Along(ground.Turf),Along(ground.Rough));
        }
        return rims;
    }

    internal sealed partial class FarLand
    {
        // Tiles farther away than this may be loaded for an animal that was left there. The
        // distance shows them well enough. The marks of FarTiles.gdshaderinc come round again
        // after this many tiles, and no square that meets one may reach that far from it.
        const int Near=4,MaskSide=32;
        // Trees show every branch up to here and stay so until they are one tile farther
        // off. A detailed one has a hundred times as many triangles as one in the distance.
        const int NearTrees=3;
        readonly HashSet<Vector2I> _groves=new();
        HashSet<Vector2I> _tiles=new(),_last=new();
        readonly byte[] _marks=new byte[2*MaskSide*MaskSide],_marked=new byte[2*MaskSide*MaskSide];
        ImageTexture _mask;
        MeshInstance3D _skirt;
        Vector2I _center;
        bool _tilesChanged=true,_joined;
        // Whether a tile that was shown is gone. The distance has to be there at once.
        bool _torn;

        void StartEdge()
        {
            using var image=Image.CreateFromData(MaskSide,MaskSide,false,Image.Format.Rg8,_marks);
            _mask=ImageTexture.CreateFromImage(image);
            var cloth=Woodland.Material("FarSkirt");
            cloth.SetShaderParameter("coastal",true);
            _root.AddChild(_skirt=new(){MaterialOverride=cloth,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off});
        }
        /// <summary>A tile was loaded or let go. A new one stays hidden until the distance
        /// has made room for it.</summary>
        internal void TileChanged(Vector2I tile)
        {
            _tilesChanged=true;
            _torn|=_tiles.Contains(tile);
        }

        void Join()
        {
            var center=TileAt(_eye);
            if(_joined && !_tilesChanged && center==_center)return;
            if(_tilesChanged || center!=_center)
            {
                _center=center;_tilesChanged=_torn=false;
                ChooseTiles();
            }
            ChooseTrees();
            Mark();
            if(_joined)return;
            _joined=true;
            Sew();
        }
        static int Apart(Vector2I a,Vector2I b)=>Math.Max(Math.Abs(a.X-b.X),Math.Abs(a.Y-b.Y));

        void ChooseTiles()
        {
            (_tiles,_last)=(_last,_tiles);
            _tiles.Clear();
            foreach(var (tile,chunk) in _land._chunks)
            {
                bool here=chunk.Visible && Apart(tile,_center)<=Near;
                if(chunk.Draw.Visible!=here)chunk.Draw.Visible=here;
                _trees.ShowTile(tile,here);
                if(here)_tiles.Add(tile);
            }
            if(_last.SetEquals(_tiles))return;
            foreach(var node in _shown)if(node.Edge || Meets(node.Key))Dress(node);
            _joined=false;
        }
        void ChooseTrees()
        {
            _groves.IntersectWith(_tiles);
            foreach(var tile in _tiles)
            {
                // Nothing else could show them until the square around them has its trees.
                bool near=Apart(tile,_center)<=NearTrees+(_groves.Contains(tile)?1:0) ||
                    SquareAt(tile) is not {Wood:not null};
                if(_trees.ShowTrees(tile,near) && near)_groves.Add(tile);else _groves.Remove(tile);
            }
        }
        void Mark()
        {
            Array.Clear(_marks);
            foreach(var tile in _tiles)
            {
                int n=2*((tile.Y&MaskSide-1)*MaskSide+(tile.X&MaskSide-1));
                _marks[n]=255;
                if(_groves.Contains(tile))_marks[n+1]=255;
            }
            if(_marks.AsSpan().SequenceEqual(_marked))return;
            _marks.CopyTo(_marked,0);
            using var image=Image.CreateFromData(MaskSide,MaskSide,false,Image.Format.Rg8,_marks);
            _mask.Update(image);
        }

        // Whether a square may touch the detailed tiles.
        bool Meets(Key key)=>key.Away(((Vector2)_center+Vector2.One*.5f)*Tile)<(Near+1)*Tile*1.5f;

        // Show a square with the right paint. Below the tiles only its trees may be needed.
        void Dress(Node node)
        {
            var (key,land)=(node.Key,node.Drawn.Land);
            int covered=0,all=key.Size/Tile;
            var first=key.Corner/Tile;
            if(Meets(key))foreach(var tile in _tiles)
                if(tile.X>=first.X && tile.Y>=first.Y && tile.X<first.X+all && tile.Y<first.Y+all)covered++;
            node.Edge=covered>0;
            land.Visible=true;
            land.Layers=covered<all*all && !Shared(node)?1u:0u;
            _seaChanged|=node.Ground.Sea;
            var paint=PaintOf(key.Level,node.Wood!=null,node.Edge);
            if(land.MaterialOverride==paint)return;
            land.MaterialOverride=paint;
            if(node.Wood!=null)node.Drawn.Trees.MaterialOverride=LeavesOf(key.Level,node.Edge);
        }

        static readonly Vector2I[] Sides={new(1,0),new(-1,0),new(0,1),new(0,-1)};
        // How far a skirt reaches past both edges, so that no pixel falls between.
        const float Hem=.12f;

        // Its corners, filled anew each time. There are a few sizes, and what is left over
        // lies in one place.
        sealed record Cloth(int Size)
        {
            public readonly Vector3[] Points=new Vector3[Size],Normals=new Vector3[Size];
            public readonly Color[] Colors=new Color[Size];
            public readonly Vector2[] Turf=new Vector2[Size],Rough=new Vector2[Size];
            public readonly int[] Corners=new int[3*Size];
        }
        readonly Dictionary<int,Cloth> _cloths=new();
        readonly List<(Rim Rim,Node Beyond)> _hems=new();

        // See Dispatch.
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        void Sew()
        {
            _hems.Clear();
            foreach(var tile in _tiles)
            for(int side=0;side<4;side++)
                if(!_tiles.Contains(tile+Sides[side]) && SquareAt(tile+Sides[side]) is {} square)_hems.Add((_land._chunks[tile].Rims[side],square));
            const int step=512;
            int size=(_hems.Count*2*(Tile+1)+step-1)/step*step,count=0,corner=0;
            if(!_cloths.TryGetValue(size,out var cloth))_cloths[size]=cloth=new(size);
            foreach(var (rim,square) in _hems)
            {
                bool before=false;
                for(int n=0;n<=Tile;n++)
                {
                    var p=rim.Points[n];
                    float near=Math.Max(0,p.Y),far=Math.Max(0,HeightIn(square.Key,square.Ground,p.X,p.Z));
                    // Open water meets open water.
                    if(near+far==0){before=false;continue;}
                    cloth.Points[count]=p with{Y=Math.Max(near,far)+(far>near?Hem:0)};
                    cloth.Points[count+1]=p with{Y=Math.Min(near,far)-Hem};
                    for(int end=0;end<2;end++,count++)
                    {
                        cloth.Normals[count]=rim.Normals[n];cloth.Colors[count]=rim.Colors[n];
                        cloth.Turf[count]=rim.Turf[n];cloth.Rough[count]=rim.Rough[n];
                    }
                    int a=count-4;
                    if(before)foreach(int next in Strip)cloth.Corners[corner++]=a+next;
                    before=true;
                }
            }
            var was=(ArrayMesh)_skirt.Mesh;
            if(count>0)
            {
                cloth.Points.AsSpan(count).Fill(cloth.Points[0]);
                cloth.Corners.AsSpan(corner).Clear();
                _skirt.Mesh=Coast.MeshOf(cloth.Points,cloth.Normals,cloth.Colors,cloth.Corners,cloth.Turf,cloth.Rough);
            }
            else _skirt.Mesh=null;
            was?.Dispose();
        }
        static readonly int[] Strip={0,1,2,2,1,3};

        // The square that shows a tile.
        Node SquareAt(Vector2I tile)
        {
            for(int level=0;level<=Coarsest;level++)
                if(_nodes.TryGetValue(Key.At(level,tile*Tile),out var node) && node.Drawn!=null && node.Seen==_look)return node;
            return null;
        }
        static float HeightIn(Key key,Ground ground,float x,float z)
        {
            float u=(x-key.Corner.X)/key.Step,v=(z-key.Corner.Y)/key.Step;
            int cells=key.Cells,row=cells+1,i=Math.Clamp((int)u,0,cells-1),j=Math.Clamp((int)v,0,cells-1),n=j*row+i;
            return Across(ground.Heights[n],ground.Heights[n+1],ground.Heights[n+row],ground.Heights[n+row+1],u-i,v-j);
        }
    }
}
