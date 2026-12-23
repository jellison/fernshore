using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// A 1 m heightfield. The collision triangles, sampling and rendered surface share
/// one diagonal per cell. A brush rebuilds only the tiles it touches (+ normal apron).
/// Local XZ and world XZ coincide. The practice coast keeps its own fixed layout.
/// </summary>
public partial class Coast : Node3D
{
    private const int Half = 128, Span = Half * 2, Side = Span + 1;
    internal const int Tile = 32;
    private const int TileCount = Span / Tile;
    private readonly float[] _surface = new float[Side * Side];
    private readonly MeshInstance3D[,] _draw = new MeshInstance3D[TileCount, TileCount];
    private readonly CollisionShape3D[,] _floor = new CollisionShape3D[TileCount, TileCount];
    private readonly int[] _faces = new int[Tile * Tile * 6];
    private int _seed;
    private float _phase;
    private ImageTexture _bed;
    private ShaderMaterial _ground;
    private bool _built;

    private static float Ease(float a, float b, float x)
    {
        float v = Math.Clamp((x - a) / (b - a), 0f, 1f);
        return v * v * (3f - 2f * v);
    }

    private static float Mix(float a, float b, float t) => a + (b - a) * t;

    private float Hash(int x, int z)
    {
        unchecked
        {
            uint h = (uint)x * 0xDEADBEEFu ^ (uint)z * 0x2C1B3C6Du ^ (uint)_seed * 0x9E3779B9u;
            h ^= h >> 16;
            h *= 0x7feb352du;
            h ^= h >> 15;
            h *= 0x846ca68bu;
            h ^= h >> 16;
            return (h >> 8) * (1f / 8388608f) - 1f;
        }
    }

    private float Noise(float x, float z)
    {
        int i = (int)MathF.Floor(x), j = (int)MathF.Floor(z);
        float u = Ease(0, 1, x - i), v = Ease(0, 1, z - j);
        return Mix(Mix(Hash(i,j), Hash(i+1,j), u), Mix(Hash(i,j+1), Hash(i+1,j+1), u), v);
    }

    public bool OnMap(float x, float z) => Continental
        ? MathF.Abs(x)<CoordinateLimit && MathF.Abs(z)<CoordinateLimit
        : MathF.Abs(x)<=110 && MathF.Abs(z)<=110;

    // The path begins by the water, curves past camp and winds up the inland slope.
    public float Trail(float z) =>
        0.94f * MathF.Sin(z * .15f + _phase) +
        Ease(4, 50, -z) * (12 + 6 * MathF.Sin(z * .112f + _phase)) -
        Ease(6, 39, z) * (12 + 5 * MathF.Sin(z * .12f - _phase));

    public bool Wilderness { get; private set; }
    public Vector2 Landing { get; private set; } = new(0,8.3f);
    public float TrailDistance(float x, float z) => Wilderness ? float.MaxValue : MathF.Abs(x - Trail(z));

    public bool Clear(float x,float z) => Wilderness ? Glade(x,z) || Continental && BeachApproach(x,z) :
        x*x + z*z < 13f*13f || TrailDistance(x,z) < 3.3f ||
        (x < -2 && z < -8 && z > -22 && x < -2 + (z + 8) * .14f);

    private float Sample(int x,int z)
    {
        float range = MathF.Max(MathF.Abs(x),MathF.Abs(z));
        float shore = -17f + 3.3f * Noise(14f,z * .047f) +
            Ease(9,34,-z) * 11f - Ease(40,65,-z)*10f +
            8f * MathF.Sin(z * .076f + _phase) * Ease(20,65,MathF.Abs(z));
        float inland = x - shore;
        float wave = .095f * Noise(x*.13f+7, z*.13f) + .022f * Noise(x*.4f, z*.4f);
        float flat = Ease(0f,1f,MathF.Max((MathF.Abs(x)-8f)/16f,(MathF.Abs(z)-11f)/17f));
        float noise = 3.8f * Noise(x*.036f, z*.036f) + 1.4f * Noise(x*.075f,z*.075f)
                      + .38f * Noise(x*.21f,z*.21f);
        float rise = 3.6f * Ease(10,42,-z) - 2f * Ease(46,65,-z);
        float hills = 7f * Ease(12,51,x) + 2.4f * MathF.Sin(z*.092f + _phase);
        float path = Ease(1,12,TrailDistance(x,z));
        float ground = 3f + wave + flat * (rise + path*hills + (.18f + path*.82f)*noise);
        // Keep a continuous route even if an unusually deep cove lies by the path.
        ground = MathF.Max(.85f + (1-path)*1.3f, ground);
        float shoreHeight = Mix(-5.6f,0f,Ease(-22,0,inland));
        float shoreWidth = 7.5f + 1.6f * Noise(17f,z*.072f);
        // Even a deep cove must leave a full building pad around camp.
        shoreWidth=Mix(MathF.Min(shoreWidth,-8f-shore),shoreWidth,Ease(11f,18f,MathF.Abs(z)));
        float h = Mix(shoreHeight, ground, Ease(-.45f,shoreWidth,inland));
        if (inland < 0) h += .17f * inland;
        // A high rocky rim behind the forest softens the eastern map boundary.
        h += Ease(88f,125f,range) * Ease(1f,20f,inland) *
            (11f + 6f*Noise(x*.06f,z*.06f) + 3.5f*Noise(x*.15f,z*.15f));
        return h;
    }

    // Worlds are continents. The trail is the fixed practice coast, and the
    // valley only frames art studies. Neither one is offered to players.
    public enum Layout { Trail, Valley, Continent }

    public void Generate(int seed, Layout layout=Layout.Trail)
    {
        _seed = seed;
        _phase = Hash(428,719) * MathF.PI;
        Wilderness=layout!=Layout.Trail;
        Continental=layout==Layout.Continent;
        if (Continental) StartBySea();
        else if (Wilderness) GenerateValleys();
        else
        {
            Landing=new(0,8.3f);
            for (int z=-Half; z<=Half; z++)
            for (int x=-Half; x<=Half; x++)
                _surface[(z+Half)*Side+x+Half] = Sample(x,z);
        }

        Array.Copy(_surface,_generated,_surface.Length);
        _edits.Clear();

        _ground = Woodland.Material(Wilderness ? "Heath" : "CoastGround");
        if(Continental)_ground.SetShaderParameter("coastal",true);
        if (!_built)
        {
            int n = 0;
            for (int z=0; z<Tile; z++)
            for (int x=0; x<Tile; x++)
            {
                int a=z*(Tile+1)+x, b=a+1, c=a+Tile+1, d=c+1;
                _faces[n++]=a; _faces[n++]=b; _faces[n++]=d;
                _faces[n++]=a; _faces[n++]=d; _faces[n++]=c;
            }
        }

        if (Continental) { _built=true; return; }
        for (int tz=0; tz<TileCount; tz++)
        for (int tx=0; tx<TileCount; tx++)
            BuildTile(tx,tz);

        BuildHorizon(seed);
        Verge();
        _built=true;
    }

    /// <summary>Interpolate the triangle hit by a vertical ray, including the tilt within each cell.</summary>
    public float Height(float x,float z)
    {
        if (Continental) return WorldHeight(x,z);
        float gx=Math.Clamp(x+Half,0f,Span), gz=Math.Clamp(z+Half,0f,Span);
        int ix=Math.Min((int)gx,Span-1), iz=Math.Min((int)gz,Span-1);
        float u=gx-ix, v=gz-iz;
        int i=iz*Side+ix;
        float a=_surface[i], d=_surface[i+Side+1];
        return u > v ? a*(1-u)+_surface[i+1]*(u-v)+d*v
                     : a*(1-v)+_surface[i+Side]*(v-u)+d*u;
    }

    public int GroundVersion {get;private set;}
    public void Level(Vector2 xz,float radius,float target)
    {
        GroundVersion++;
        if (!OnMap(xz.X,xz.Y) || radius<=0 || !float.IsFinite(radius) || !ValidHeight(target)) return;
        if (Continental) { LevelWorld(xz,radius,target); return; }
        int x0=Math.Max(-Half,(int)MathF.Floor(xz.X-radius));
        int z0=Math.Max(-Half,(int)MathF.Floor(xz.Y-radius));
        int x1=Math.Min(Half,(int)MathF.Ceiling(xz.X+radius));
        int z1=Math.Min(Half,(int)MathF.Ceiling(xz.Y+radius));
        for (int z=z0; z<=z1; z++)
        for (int x=x0; x<=x1; x++)
        {
            float d=(new Vector2(x,z)-xz).Length();
            if (d >= radius) continue;
            int i=(z+Half)*Side+x+Half;
            _surface[i]=Mix(target,_surface[i],Ease(radius*.65f,radius,d));
            TrackEdit(i);
        }
        int tx0=Math.Max(0,(x0+Half-2)/Tile), tx1=Math.Min(TileCount-1,(x1+Half+1)/Tile);
        int tz0=Math.Max(0,(z0+Half-2)/Tile), tz1=Math.Min(TileCount-1,(z1+Half+1)/Tile);
        for (int tz=tz0; tz<=tz1; tz++)
        for (int tx=tx0; tx<=tx1; tx++)
            BuildTile(tx,tz);
        RefreshSeabed();
        Verge(xz.Y-radius,xz.Y+radius);
    }

    private static readonly Color Moss=new("475845"), Clover=new("6b774e"), Straw=new("938159"),
        WetSand=new("8a765e"), Sand=new("c0ad8b"), Shale=new("716e63"), Ochre=new("84654b");

    private Color Pigment(int x,int z,float h,Vector3 normal)
    {
        float mottling = .58f*Noise(x*.067f,z*.067f) + .32f*Noise(x*.23f,z*.23f) +
                         .17f*Noise(x*.6f,z*.6f);
        float slope = 1f-normal.Y;
        Color meadow = Moss.Lerp(Clover,Ease(-.55f,-.08f,mottling))
                           .Lerp(Straw,Ease(-.1f,.48f,mottling));
        if(Wilderness)
        {
            var grass=Heath(x,z,h,slope,meadow,mottling);
            if(!Continental)return grass;
            return WetSand.Lerp(Sand,Ease(.04f,.66f,h)).Lerp(grass,Ease(.9f,1.9f,h+.32f*mottling));
        }
        float rut=TrailDistance(x,z)+.25f*Noise(x*.5f,z*.75f);
        float width=1.2f+.25f*MathF.Sin(z*.43f+_phase);
        meadow = meadow.Lerp(Ochre.Lerp(Sand,.2f + .29f*mottling),1f-Ease(width-.52f,width+.7f,rut));
        Color earth = WetSand.Lerp(Sand,Ease(.04f,.66f,h)).Lerp(meadow,Ease(1.02f,1.73f,h+.4f*mottling));
        earth = earth.Lerp(Shale,Ease(.10f,.39f,slope+.035f*mottling));
        float tint = 1f + .055f*Hash(x,z) + .08f*mottling;
        return new Color(earth.R*tint,earth.G*tint,earth.B*tint);
    }

    // Everything the engine needs to draw and collide with a tile.
    internal sealed record Surface(Vector3[] Points,Vector3[] Normals,Color[] Colors,int[] Corners,Vector3[] Faces,
        Vector2[] Marks=null,Perch[] Perches=null,Facets Stone=null);
    // The split stone of a tile by cell, for whoever has to stay out of it.
    internal sealed record Facets(Vector3[] Points,int[] Corners,int[] Cells);

    private Surface Shape(int left,int top,bool visible,bool tiled,Func<int,int,float> at)
    {
        const int count=(Tile+1)*(Tile+1);
        var pos=new Vector3[count];
        var normals=visible?new Vector3[count]:null;
        var colors=visible?new Color[count]:null;
        int n=0;
        for (int j=0; j<=Tile; j++)
        for (int i=0; i<=Tile; i++)
        {
            int x=left+i, z=top+j;
            float h=at(x,z);
            pos[n]=new Vector3(x,h,z);
            if(visible)
            {
                float west=at(x-1,z),east=at(x+1,z),north=at(x,z-1),south=at(x,z+1);
                var normal=new Vector3(west-east,2,north-south).Normalized();
                normals[n]=normal;
                colors[n]=Pigment(x,z,h,normal);
                // Alpha is the bend of the ground, dark at the foot of a face
                // and bright along its rim.
                if(tiled)colors[n].A=Math.Clamp(.5f+.22f*(h-.25f*(west+east+north+south)),0,1);
            }
            n++;
        }
        var corners=tiled?Triangles(pos):_faces;
        var faces=new Vector3[corners.Length];
        for (int i=0; i<corners.Length;i++) faces[i]=pos[corners[i]];
        if(!visible || !tiled)return new(pos,normals,colors,corners,faces);
        var beds=Beds.On(this,left,top,at);
        if(!beds.Any)return new(pos,normals,colors,corners,faces);
        // Steep cells are drawn as split stone instead. The vertices of the
        // metre grid stay first, where the water looks for them.
        beds.Build();
        var drawn=new List<int>(corners.Length+beds.Corners.Count);
        for(int j=0,c=0;j<Tile;j++)
        for(int i=0;i<Tile;i++,c+=6)
            if(!beds.Covers(i,j))for(int k=0;k<6;k++)drawn.Add(corners[c+k]);
        var cells=(int[])beds.Cells.Clone();
        for(int i=0;i<cells.Length;i++)cells[i]+=drawn.Count;
        foreach(int c in beds.Corners)drawn.Add(c+count);
        var indices=drawn.ToArray();
        T[] Join<T>(T[] grid,List<T> more)
        {
            var all=new T[count+more.Count];
            grid.CopyTo(all,0);more.CopyTo(all,count);
            return all;
        }
        var points=Join(pos,beds.Points);
        return new(points,Join(normals,beds.Normals),Join(colors,beds.Colors),indices,faces,
            Join(new Vector2[count],beds.Marks),beds.Perches.ToArray(),new(points,indices,cells));
    }

    private void BuildTile(int tx,int tz)
    {
        var chunk=Continental?_chunks[new(tx,tz)]:null;
        bool visible=chunk?.Visible??true;
        int left=tx*Tile-(Continental?0:Half), top=tz*Tile-(Continental?0:Half);
        // A loaded tile has its own margin. Reading past an edge never samples a neighbour.
        var surface=chunk==null?Shape(left,top,true,false,(x,z)=>Height(x,z)):
            chunk.Natural.Ready is {} ready && !Edited(left,top)?ready:
            Shape(left,top,visible,true,(x,z)=>_edits.TryGetValue(SampleKey(x,z),out float edit)?edit:chunk.Natural[x,z]);
        if (Continental ? chunk.Draw==null : !_built)
        {
            var node=new MeshInstance3D { Name=$"Ground_{tx}_{tz}" };
            var body=new StaticBody3D { CollisionLayer=1, CollisionMask=0 };
            var shape=new CollisionShape3D();
            AddChild(node);
            node.AddChild(body);
            body.AddChild(shape);
            if(Continental){chunk.Draw=node;chunk.Floor=shape;}
            else {_draw[tx,tz]=node; _floor[tx,tz]=shape;}
        }
        if(chunk!=null)chunk.Stone=surface.Stone;
        var draw=chunk?.Draw??_draw[tx,tz];
        var floor=chunk?.Floor??_floor[tx,tz];
        if(visible){draw.MaterialOverride=_ground;draw.Mesh=MeshOf(surface.Points,surface.Normals,surface.Colors,surface.Corners,surface.Marks);}
        var collider=new ConcavePolygonShape3D();
        collider.SetFaces(surface.Faces);
        floor.Shape=collider;
        if(Continental && visible)chunk.UpdateWater(left,top,surface.Points);
    }

    // The shared triangles, or a copy with some cells split the other way.
    private int[] Triangles(Vector3[] pos)
    {
        var result=_faces;
        for(int z=0,n=0;z<Tile;z++)
        for(int x=0;x<Tile;x++,n+=6)
        {
            int a=z*(Tile+1)+x,b=a+1,c=a+Tile+1,d=c+1;
            if(!Crossed(pos[a].Y,pos[b].Y,pos[c].Y,pos[d].Y))continue;
            if(result==_faces)result=(int[])_faces.Clone();
            result[n]=a;result[n+1]=b;result[n+2]=c;
            result[n+3]=b;result[n+4]=d;result[n+5]=c;
        }
        return result;
    }

    private static ArrayMesh MeshOf(Vector3[] vertices,Vector3[] normals,Color[] colors,int[] indices=null,Vector2[] marks=null)
    {
        using var arrays=new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex]=vertices;
        arrays[(int)Mesh.ArrayType.Normal]=normals;
        arrays[(int)Mesh.ArrayType.Color]=colors;
        if (marks!=null) arrays[(int)Mesh.ArrayType.TexUV]=marks;
        if (indices!=null) arrays[(int)Mesh.ArrayType.Index]=indices;
        var mesh=new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
