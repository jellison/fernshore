using Godot;
using System;
using System.Collections.Generic;

public partial class Coast
{
    // Format 1 uses row-major vertex indices on the 257 × 257 grid. Store the
    // resulting height, never a relative lift, so replaying a snapshot is safe.
    private readonly float[] _generated = new float[Side * Side];
    private readonly Dictionary<long,float> _edits = new();

    private void TrackEdit(int index)
    {
        if (_surface[index] == _generated[index]) _edits.Remove(index);
        else _edits[index] = _surface[index];
    }

    public Dictionary<long,float> CaptureEdits() => new(_edits);

    // The highest that ground may lie on a continent, natural or built up. The
    // classic coast and every sea floor fit inside ±64 m.
    internal const float Highest = 900, Classic = 64;
    // Room above the highest ground for a roof and somebody jumping on it.
    internal const float Headroom = 36;
    internal static float Ceiling(bool continental) => continental ? Highest : Classic;
    private static bool ValidHeight(float h,bool continental) => h >= -Classic && h <= Ceiling(continental);

    public static bool ValidEdits(Dictionary<long,float> edits,bool continental=false)
    {
        if (edits == null) return false;
        if (continental)
        {
            foreach(var (key,h) in edits)
                if (!ValidHeight(h,true) || !ValidSample(key)) return false;
            return true;
        }
        if (edits.Count > Side*Side) return false;
        foreach (var (index, height) in edits)
            if (index < 0 || index >= Side*Side || !ValidHeight(height,false)) return false;
        return true;
    }

    /// <summary>Replace this seed's complete change set. An empty set restores the untouched coast.</summary>
    public void RestoreEdits(Dictionary<long,float> edits)
    {
        if (!_built) throw new InvalidOperationException("Generate a coast before restoring its terrain.");
        if (!ValidEdits(edits,Continental)) throw new ArgumentException("Invalid coast sample index or height.", nameof(edits));

        if (Continental) { RestoreWorld(edits); return; }
        var dirty = new bool[TileCount * TileCount];
        int firstRow=Side, lastRow=-1;
        void Write(int index,float height)
        {
            if (_surface[index]==height) return;
            _surface[index]=height;
            int x=index%Side, z=index/Side;
            firstRow=Math.Min(firstRow,z);
            lastRow=Math.Max(lastRow,z);
            // Heights on seams belong to both tiles. Normals sample a further
            // vertex either side, including across the seam.
            int left=Math.Max(0,(x-2)/Tile), right=Math.Min(TileCount-1,(x+1)/Tile);
            int north=Math.Max(0,(z-2)/Tile), south=Math.Min(TileCount-1,(z+1)/Tile);
            for(int tz=north;tz<=south;tz++)
            for(int tx=left;tx<=right;tx++)
                dirty[tz*TileCount+tx]=true;
        }

        foreach (long index in _edits.Keys)
            if (!edits.ContainsKey(index)) Write((int)index,_generated[index]);
        _edits.Clear();
        foreach (var (index,height) in edits)
        {
            Write((int)index,height);
            TrackEdit((int)index);
        }

        if (lastRow < firstRow) return;
        for(int i=0;i<dirty.Length;i++)
            if(dirty[i]) BuildTile(i%TileCount,i/TileCount);
        RefreshSeabed();
        Verge(firstRow-Half,lastRow-Half);
    }

    /// <summary>After loading into a fresh forest, keep seeded trunk locations and update affected footprints once.</summary>
    public void AlignFlora(Flora flora)
    {
        ArgumentNullException.ThrowIfNull(flora);
        if (_edits.Count==0) return;
        bool TouchesEdit(Vector3 p)
        {
            if(Continental)return ChangedCell(p.X,p.Z);
            int x=(int)MathF.Floor(p.X+Half), z=(int)MathF.Floor(p.Z+Half);
            if (x<0 || z<0 || x>=Span || z>=Span) return false;
            int i=z*Side+x;
            return _edits.ContainsKey(i) || _edits.ContainsKey(i+1)
                || _edits.ContainsKey(i+Side) || _edits.ContainsKey(i+Side+1);
        }
        flora.GroundChanged(TouchesEdit);
    }
}
