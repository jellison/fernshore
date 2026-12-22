using Godot;
using System;
using System.Collections.Generic;

public partial class Coast
{
    private sealed class Chunk
    {
        // Only natural heights are cached. Edits are shared by all tiles
        // touching a sample, including when just one side is resident.
        public readonly float[] Heights=new float[Tile*Tile];
        public bool Visible;
        public MeshInstance3D Draw;
        public CollisionShape3D Floor;
        private MeshInstance3D _water;
        private ImageTexture _depth;

        public void UpdateWater(int left,int top,Vector3[] positions)
        {
            if(!Array.Exists(positions,p=>p.Y<=0))
            {
                if(_water!=null)_water.Visible=false;
                return;
            }
            var data=new float[positions.Length];
            for(int i=0;i<data.Length;i++)data[i]=positions[i].Y;
            byte[] bytes=new byte[data.Length*sizeof(float)];
            Buffer.BlockCopy(data,0,bytes,0,bytes.Length);
            using var image=Image.CreateFromData(Tile+1,Tile+1,false,Image.Format.Rf,bytes);
            if(_water==null)
            {
                var center=new Vector2(left+Tile/2,top+Tile/2);
                var shader=Woodland.Material("CoastWater");
                shader.SetShaderParameter("sea_floor",_depth=ImageTexture.CreateFromImage(image));
                shader.SetShaderParameter("span",(float)Tile);
                shader.SetShaderParameter("tile_center",center);
                shader.SetShaderParameter("tiled",true);
                _water=new MeshInstance3D {
                    Position=new(center.X,0,center.Y), Mesh=new PlaneMesh{Size=new(Tile,Tile)},
                    MaterialOverride=shader, CastShadow=GeometryInstance3D.ShadowCastingSetting.Off
                };
                Draw.AddChild(_water);
            }
            else {_depth.Update(image);_water.Visible=true;}
        }
    }

    private readonly Dictionary<Vector2I,Chunk> _chunks=new();
    internal IEnumerable<Vector2I> Loaded => _chunks.Keys;
    internal static Vector2I TileAt(Vector2 p) => new(Mathf.FloorToInt(p.X/Tile),Mathf.FloorToInt(p.Y/Tile));

    // Arithmetic shift is floor division even west and north of the origin.
    private static Vector2I SampleTile(int x,int z) => new(x>>5,z>>5);
    private static long SampleKey(int x,int z) => ((long)x<<32)|(uint)z;
    private static bool ValidSample(long key) =>
        Math.Abs(key>>32)<=CoordinateLimit+4 && Math.Abs((long)(int)key)<=CoordinateLimit+4;

    internal bool LoadTile(Vector2I key,bool draw)
    {
        if(_chunks.ContainsKey(key))return false;
        var chunk=new Chunk{Visible=draw};
        for(int z=0;z<Tile;z++)
        for(int x=0;x<Tile;x++)
            chunk.Heights[z*Tile+x]=NaturalVertex(key.X*Tile+x,key.Y*Tile+z);
        _chunks.Add(key,chunk);
        BuildTile(key.X,key.Y);
        return true;
    }

    internal void UnloadTile(Vector2I key)
    {
        var node=_chunks[key].Draw;
        _chunks.Remove(key);
        RemoveChild(node);
        node.QueueFree();
    }

    private float Vertex(int x,int z,bool natural=false)
    {
        if(!natural && _edits.TryGetValue(SampleKey(x,z),out var h))return h;
        return _chunks.TryGetValue(SampleTile(x,z),out var tile)
            ? tile.Heights[(z&(Tile-1))*Tile+(x&(Tile-1))]
            : NaturalVertex(x,z);
    }

    // Rendering, the two collision faces and all gameplay queries use the
    // same diagonal. Off-screen samples don't instantiate a scene or a cache.
    internal float WorldHeight(float x,float z,bool natural=false)
    {
        int ix=(int)MathF.Floor(x), iz=(int)MathF.Floor(z);
        float u=x-ix,v=z-iz;
        float a=Vertex(ix,iz,natural);
        if(u==0 && v==0)return a;
        float d=Vertex(ix+1,iz+1,natural);
        return u>v ? a*(1-u)+Vertex(ix+1,iz,natural)*(u-v)+d*v
                   : a*(1-v)+Vertex(ix,iz+1,natural)*(v-u)+d*u;
    }

    internal bool ChangedCell(float x,float z)
    {
        if(_edits.Count==0)return false;
        int i=(int)MathF.Floor(x),j=(int)MathF.Floor(z);
        return _edits.ContainsKey(SampleKey(i,j)) || _edits.ContainsKey(SampleKey(i+1,j)) ||
               _edits.ContainsKey(SampleKey(i,j+1)) || _edits.ContainsKey(SampleKey(i+1,j+1));
    }

    private void LevelWorld(Vector2 center,float radius,float target)
    {
        int left=Mathf.FloorToInt(center.X-radius),right=Mathf.CeilToInt(center.X+radius);
        int top=Mathf.FloorToInt(center.Y-radius),bottom=Mathf.CeilToInt(center.Y+radius);
        for(int z=top;z<=bottom;z++)
        for(int x=left;x<=right;x++)
        {
            float d=center.DistanceTo(new(x,z));
            if(d>=radius)continue;
            float h=Mix(target,Vertex(x,z),Ease(radius*.65f,radius,d));
            long key=SampleKey(x,z);
            if(h==Vertex(x,z,true))_edits.Remove(key);
            else _edits[key]=h;
        }
        // Include both owners of a seam and the one-vertex normal apron.
        var min=SampleTile(left-2,top-2);
        var max=SampleTile(right+1,bottom+1);
        for(int z=min.Y;z<=max.Y;z++)
        for(int x=min.X;x<=max.X;x++)
            if(_chunks.ContainsKey(new(x,z)))BuildTile(x,z);
    }

    private void RestoreWorld(Dictionary<long,float> edits)
    {
        if(_edits.Count==0 && edits.Count==0)return;
        _edits.Clear();
        foreach(var pair in edits)_edits.Add(pair.Key,pair.Value);
        foreach(var key in Loaded)BuildTile(key.X,key.Y);
    }
}
