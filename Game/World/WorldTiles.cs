using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

public partial class Coast
{
    private sealed class Chunk
    {
        // Only natural heights are cached. Edits are shared by all tiles
        // touching a sample, including when just one side is resident.
        public Survey Natural;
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

    /// <summary>
    /// The untouched ground of one tile with a margin, so that normals, plants
    /// and rocks near its border never wait for a neighbour. It is a pure
    /// function of the seed and never touches the engine, so a tile can be
    /// prepared on another thread. Ground outside it is sampled directly.
    /// </summary>
    internal sealed partial class Survey
    {
        public const int Margin=4,Row=Tile+2*Margin+1;
        const byte Path=1,Face=2,Open=4;
        readonly Coast _land;
        readonly int _left,_top;
        readonly float[] _heights;
        readonly byte[] _marks;
        // How firmly grass holds on faces, for each corner of the tile. Above a half
        // the face is a steep bank instead of stone. Only drawn tiles have it.
        public Vector2[] Turf;
        // The unedited surface, until the tile is built.
        public Surface Ready;

        public Survey(Coast land)=>_land=land;
        public Survey(Coast land,Vector2I key)
        {
            _land=land;
            _heights=new float[Row*Row];
            _marks=new byte[Row*Row];
            _left=key.X*Tile-Margin;_top=key.Y*Tile-Margin;
            for(int j=0,n=0;j<Row;j++)
            for(int i=0;i<Row;i++,n++)
            {
                _heights[n]=land.NaturalVertex(_left+i,_top+j,out bool path);
                if(path)_marks[n]=Path;
                else if(Sparse && _keptClear)_marks[n]=Open;
            }
            for(int j=0;j+1<Row;j++)
            for(int i=0;i+1<Row;i++)
            {
                int n=j*Row+i;
                if(Grade(_heights[n],_heights[n+1],_heights[n+Row],_heights[n+Row+1])>Climbable)_marks[n]|=Face;
            }
        }
        int At(int x,int z)=>(z-_top)*Row+x-_left;
        bool Holds(int x,int z)=>_heights!=null && (uint)(x-_left)<Row && (uint)(z-_top)<Row;
        public float this[int x,int z]=>Holds(x,z)?_heights[At(x,z)]:_land.NaturalVertex(x,z);
        internal bool IsPath(int x,int z)
        {
            if(Holds(x,z))return (_marks[At(x,z)]&Path)!=0;
            _land.NaturalVertex(x,z,out bool path);
            return path;
        }
        // Look E2: where nothing may stand, though no way shows.
        bool IsOpen(int x,int z)
        {
            if(Holds(x,z))return (_marks[At(x,z)]&(Path|Open))!=0;
            _land.NaturalVertex(x,z,out bool path);
            return path || _keptClear;
        }
        // A mark belongs to the cell whose low corner it is.
        internal bool IsFace(int x,int z)=>Holds(x,z) && Holds(x+1,z+1)?(_marks[At(x,z)]&Face)!=0:
            Grade(this[x,z],this[x+1,z],this[x,z+1],this[x+1,z+1])>Climbable;

        public float Height(float x,float z)
        {
            int i=(int)MathF.Floor(x),j=(int)MathF.Floor(z);
            float u=x-i,v=z-j,a=this[i,j];
            return u==0 && v==0?a:Across(a,this[i+1,j],this[i,j+1],this[i+1,j+1],u,v);
        }
        public bool Clear(float x,float z)=>_land.Clear(x,z);

        // Long stretches with broad edges. The steepest ground within a few metres
        // decides, so that a bank is grassy from its foot to its rim.
        public bool NearGreen(Vector2 at,float reach)=>_land.NearGreen(at,reach);
        public void GrowTurf()
        {
            Turf=new Vector2[(Tile+1)*(Tile+1)];
            int left=_left+Margin,top=_top+Margin;
            for(int j=0,n=0;j<=Tile;j++)
            for(int i=0;i<=Tile;i++,n++)
            {
                int x=left+i,z=top+j;
                float hold=1.1f*_land.Noise(x*.03f+31,z*.03f-17)+.14f*_land.Noise(x*.13f-9,z*.13f+23)-.08f;
                if(Mountainous)
                {
                    hold-=2*Ease(50,120,this[x,z]);
                    // Trodden ground along the ways.
                    int trod=0;
                    for(int b=-1;b<=1;b++)for(int a=-1;a<=1;a++)if(IsPath(x+a,z+b))trod++;
                    Turf[n].Y=Ease(30,70,this[x,z])*trod/9f;
                }
                if(hold<-.45f)continue;
                float steep=0;
                for(int b=-3;b<=3;b++)
                for(int a=-3;a<=3;a++)
                {
                    float far=MathF.Sqrt(a*a+b*b);
                    if(far>3)continue;
                    float dx=(this[x+a+1,z+b]-this[x+a-1,z+b])*.5f,dz=(this[x+a,z+b+1]-this[x+a,z+b-1])*.5f;
                    steep=MathF.Max(steep,MathF.Sqrt(dx*dx+dz*dz)-.12f*far);
                }
                Turf[n].X=Math.Clamp(.5f+hold-.6f*MathF.Max(0,steep-1),0,1);
            }
        }
        public float TurfAt(float x,float z)
        {
            float u=x-_left-Margin,v=z-_top-Margin;
            int i=Math.Clamp((int)u,0,Tile-1),j=Math.Clamp((int)v,0,Tile-1),n=j*(Tile+1)+i;
            u-=i;v-=j;
            return Mix(Mix(Turf[n].X,Turf[n+1].X,u),Mix(Turf[n+Tile+1].X,Turf[n+Tile+2].X,u),v);
        }

        /// <summary>Whether ground too steep to climb lies within this distance.</summary>
        public bool NearFace(float x,float z,float reach)
        {
            if(_heights==null && reach<3)return NearFaceAfar(x,z,reach);
            for(int j=Mathf.FloorToInt(z-reach);j<=Mathf.FloorToInt(z+reach);j++)
            for(int i=Mathf.FloorToInt(x-reach);i<=Mathf.FloorToInt(x+reach);i++)
            {
                float dx=x-Math.Clamp(x,i,i+1),dz=z-Math.Clamp(z,j,j+1);
                if(dx*dx+dz*dz<=reach*reach && IsFace(i,j))return true;
            }
            return false;
        }
        // The same without a map. Every sample is worked out from the seed, so
        // take each one once instead of four times.
        bool NearFaceAfar(float x,float z,float reach)
        {
            int left=Mathf.FloorToInt(x-reach),top=Mathf.FloorToInt(z-reach);
            int wide=Mathf.FloorToInt(x+reach)-left+2,deep=Mathf.FloorToInt(z+reach)-top+2;
            Span<float> above=stackalloc float[wide],here=stackalloc float[wide];
            for(int j=0;j<deep;j++)
            {
                for(int i=0;i<wide;i++)here[i]=_land.NaturalVertex(left+i,top+j);
                for(int i=0;j>0 && i+1<wide;i++)
                {
                    float dx=x-Math.Clamp(x,left+i,left+i+1),dz=z-Math.Clamp(z,top+j-1,top+j);
                    if(dx*dx+dz*dz<=reach*reach && Grade(above[i],above[i+1],here[i],here[i+1])>Climbable)return true;
                }
                here.CopyTo(above);
            }
            return false;
        }
        /// <summary>Whether a way between two levels passes within this distance.</summary>
        public bool NearPath(float x,float z,float reach)
        {
            // Points are a metre apart, and a thin tree must not slip between them.
            if(Sparse)reach=MathF.Max(reach,.75f);
            for(int j=Mathf.CeilToInt(z-reach);j<=Mathf.FloorToInt(z+reach);j++)
            for(int i=Mathf.CeilToInt(x-reach);i<=Mathf.FloorToInt(x+reach);i++)
            {
                float dx=x-i,dz=z-j;
                if(dx*dx+dz*dz<=reach*reach && (Sparse?IsOpen(i,j):IsPath(i,j)))return true;
            }
            return false;
        }
    }

    private readonly Dictionary<Vector2I,Chunk> _chunks=new();
    private readonly Dictionary<Vector2I,Task<Survey>> _surveys=new();
    private Vector2I _recentKey;
    private Chunk _recent;
    internal IEnumerable<Vector2I> Loaded => _chunks.Keys;
    internal static Vector2I TileAt(Vector2 p) => new(Mathf.FloorToInt(p.X/Tile),Mathf.FloorToInt(p.Y/Tile));

    // Arithmetic shift is floor division even west and north of the origin.
    private static Vector2I SampleTile(int x,int z) => new(x>>5,z>>5);
    private static long SampleKey(int x,int z) => ((long)x<<32)|(uint)z;
    private static bool ValidSample(long key) =>
        Math.Abs(key>>32)<=CoordinateLimit+4 && Math.Abs((long)(int)key)<=CoordinateLimit+4;

    // Survey tiles that will be wanted soon. The result never depends on when or
    // where this runs. Asking for a tile early only saves waiting for it later.
    internal void Foresee(IReadOnlyCollection<Vector2I> keys,bool draw)
    {
        List<Vector2I> stale=null;
        foreach(var key in _surveys.Keys)
            if(!keys.Contains(key))(stale??=new()).Add(key);
        if(stale!=null)foreach(var key in stale)_surveys.Remove(key);
        foreach(var key in keys)
            if(!_chunks.ContainsKey(key) && !_surveys.ContainsKey(key))
                _surveys.Add(key,Task.Run(()=>Prepare(key,draw)));
    }

    private Survey Prepare(Vector2I key,bool draw)
    {
        var survey=new Survey(this,key);
        survey.Ready=Shape(key.X*Tile,key.Y*Tile,draw,true,(x,z)=>survey[x,z]);
        if(draw)survey.GrowTurf();
        return survey;
    }
    // Work that needs the ground of a tile foreseen earlier.
    internal Task<T> After<T>(Vector2I key,Func<Survey,T> work)=>
        _surveys[key].ContinueWith(done=>work(done.GetAwaiter().GetResult()),TaskScheduler.Default);

    internal bool LoadTile(Vector2I key,bool draw)
    {
        if(_chunks.ContainsKey(key))return false;
        var natural=_surveys.Remove(key,out var ahead)?ahead.GetAwaiter().GetResult():Prepare(key,draw);
        _chunks.Add(key,new Chunk{Visible=draw,Natural=natural});
        BuildTile(key.X,key.Y);
        natural.Ready=null;
        return true;
    }

    internal void UnloadTile(Vector2I key)
    {
        var node=_chunks[key].Draw;
        _chunks.Remove(key);
        if(_recentKey==key)_recent=null;
        RemoveChild(node);
        node.QueueFree();
    }

    private Survey SurveyAt(int x,int z)
    {
        var key=SampleTile(x,z);
        if(_recent==null || _recentKey!=key)
        {
            _chunks.TryGetValue(key,out _recent);
            _recentKey=key;
        }
        return _recent?.Natural;
    }
    // Ground queries near a point, from its own tile if that is loaded.
    internal Survey GroundAt(float x,float z)=>
        SurveyAt(Mathf.FloorToInt(x),Mathf.FloorToInt(z))??(_unsurveyed??=new Survey(this));
    private Survey _unsurveyed;

    private float Vertex(int x,int z,bool natural=false)
    {
        if(!natural && _edits.Count>0 && _edits.TryGetValue(SampleKey(x,z),out var h))return h;
        return SurveyAt(x,z) is {} survey?survey[x,z]:NaturalVertex(x,z);
    }

    // Split a cell along its flatter diagonal. A face then has a straight edge
    // where one fixed diagonal would leave a row of teeth. Gentle ground keeps
    // the same diagonal everywhere.
    private static bool Crossed(float a,float b,float c,float d)=>MathF.Abs(a-d)>MathF.Abs(b-c)+.3f;
    private static float Grade(float a,float b,float c,float d)
    {
        static float Slope(float x,float z)=>x*x+z*z;
        return MathF.Sqrt(Crossed(a,b,c,d)
            ? MathF.Max(Slope(b-a,c-a),Slope(d-c,d-b))
            : MathF.Max(Slope(b-a,d-b),Slope(d-c,c-a)));
    }

    // The steeper of the two triangles in a cell, split as the ground splits it.
    internal float CellGrade(float a,float b,float c,float d)
    {
        if(Continental)return Grade(a,b,c,d);
        return MathF.Sqrt(MathF.Max((b-a)*(b-a)+(d-b)*(d-b),(d-c)*(d-c)+(c-a)*(c-a)));
    }
    // Whether the ground of a tile is here to be walked on.
    internal bool Holds(Vector2I tile)=>Continental?_chunks.ContainsKey(tile):
        tile.X>=-TileCount/2 && tile.Y>=-TileCount/2 && tile.X<TileCount/2 && tile.Y<TileCount/2;

    // Rendering, the two collision faces and all gameplay queries use the
    // same diagonal. Off-screen samples don't instantiate a scene or a cache.
    internal float WorldHeight(float x,float z,bool natural=false)
    {
        int ix=(int)MathF.Floor(x), iz=(int)MathF.Floor(z);
        float u=x-ix,v=z-iz;
        float a=Vertex(ix,iz,natural);
        if(u==0 && v==0)return a;
        return Across(a,Vertex(ix+1,iz,natural),Vertex(ix,iz+1,natural),Vertex(ix+1,iz+1,natural),u,v);
    }
    private static float Across(float a,float b,float c,float d,float u,float v)
    {
        if(Crossed(a,b,c,d))
            return u+v<1 ? a+(b-a)*u+(c-a)*v : d+(c-d)*(1-u)+(b-d)*(1-v);
        return u>v ? a*(1-u)+b*(u-v)+d*v
                   : a*(1-v)+c*(v-u)+d*u;
    }

    /// <summary>
    /// Whether the ground as it is now falls or climbs too steeply anywhere this
    /// far from a point. Looks all the way round, because a face can be on any side.
    /// </summary>
    internal bool Steep(Vector2 p,float reach,float grade=Climbable)
    {
        float h=Height(p.X,p.Y);
        for(int i=0;i<8;i++)
        {
            var q=p+Vector2.FromAngle(i*MathF.Tau/8)*reach;
            if(MathF.Abs(Height(q.X,q.Y)-h)>grade*reach)return true;
        }
        return false;
    }
    // Whether the ground right here, with any hoe work, is part of a face.
    internal bool OnFace(Vector2 p)
    {
        int x=Mathf.FloorToInt(p.X),z=Mathf.FloorToInt(p.Y);
        return Continental && Grade(Vertex(x,z),Vertex(x+1,z),Vertex(x,z+1),Vertex(x+1,z+1))>Climbable;
    }
    internal bool NearFace(float x,float z,float reach)=>GroundAt(x,z).NearFace(x,z,reach);
    internal bool NearPath(float x,float z,float reach)=>GroundAt(x,z).NearPath(x,z,reach);

    // Whether any sample a tile is drawn from has been changed.
    private bool Edited(int left,int top)
    {
        if(_edits.Count==0)return false;
        for(int z=top-1;z<=top+Tile+1;z++)
        for(int x=left-1;x<=left+Tile+1;x++)
            if(_edits.ContainsKey(SampleKey(x,z)))return true;
        return false;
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
