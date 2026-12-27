using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

public partial class Flora
{
    // One owner for each tile's batches, physics bodies and obstacle bins.
    // Removing the owner drops all three together. Only the meshes are shared.
    private Dictionary<Vector2I,Flora> _sections;
    private Grove _grove;
    private float _phase;
    private int _seed;

    // The bottom five bits of a tree's number are its spot in the tile, and two 20-bit
    // coordinates name the tile. Whoever knows where a tree stands knows its number, also
    // without the tile. The practice coast numbers its trees in the order it plants them.
    const int TileBias=1<<19;
    internal static long TreeId(Vector2I tile,int slot)=>((long)(tile.X+TileBias)<<25) | ((long)(tile.Y+TileBias)<<5) | (uint)slot;
    internal static Vector2I TreeTile(long id)=>new((int)(id>>25)-TileBias,(int)((id>>5)&0xfffff)-TileBias);
    internal static bool ValidTreeId(long id,bool streamed)=>streamed
        ? id>=0 && id<(1L<<45) && (id&31)<TreeSlots : id is >=0 and <4096;

    Flora TreeOwner(long key,out int slot)
    {
        slot=-1;
        if(!ValidTreeId(key,_sections!=null))return null;
        var section=this;
        if(_sections!=null)
        {
            var tile=TreeTile(key);
            if(!_sections.TryGetValue(tile,out section))return null;
            key&=31;
        }
        slot=(int)key;
        return section.Stands(slot)?section:null;
    }
    // A spot of a tile may be empty.
    bool Stands(int slot)=>slot<trunks.Count && trunks[slot].Batch!=null;
    internal bool HasTree(long key)=>TreeOwner(key,out _)!=null;

    internal void RestoreCuts(Vector2I key,Dictionary<long,int> cuts)
    {
        if(cuts==null || cuts.Count==0)return;
        var section=_sections[key];
        for(int slot=0;slot<TreeSlots;slot++)
            if(section.Stands(slot) && cuts.GetValueOrDefault(TreeId(key,slot))==4)section.SetLocalFelled(slot,true,false);
    }

    internal void StartWoodland(int seed)
    {
        _sections=new();
        _seed=seed;
        _grove=new Grove(seed);
        _phase=new Random(seed^0x1FE427B).NextSingle()*120-60;
        CreateLibrary();
        StartRocks(seed);
    }

    // Tiles being planted on other threads, beside the survey of their ground.
    // The node exists from the start but nothing in the engine sees it until
    // Grow adds it, and planting only fills in its lists.
    private readonly Dictionary<Vector2I,(Flora Section,Task<bool> Ready)> _nursery=new();

    internal void Foresee(IReadOnlyCollection<Vector2I> keys,int seed,Coast land,bool draw)
    {
        land.Foresee(keys,draw);
        foreach(var key in new List<Vector2I>(_nursery.Keys))
            if(!keys.Contains(key) && _nursery.Remove(key,out var stale))stale.Section.Free();
        foreach(var key in keys)
        {
            if(_sections.ContainsKey(key) || _nursery.ContainsKey(key))continue;
            var section=Sow();
            _nursery.Add(key,(section,land.After(key,ground=>section.Sprout(key,seed,ground,draw))));
        }
    }
    public override void _Notification(int what)
    {
        if(what!=NotificationPredelete)return;
        foreach(var (section,_) in _nursery.Values)section.Free();
        _nursery.Clear();
    }

    private Flora Sow()=>new(){_library=_library,_shapes=_shapes,_outcrop=_outcrop,_grove=_grove,_phase=_phase,_seed=_seed};

    // A pure function of the seed. It must not call the engine.
    private bool Sprout(Vector2I key,int seed,Coast.Survey ground,bool draw)
    {
        _rng=new Random(unchecked(seed ^ (key.X*73856093) ^ (key.Y*19349663)));
        _height=ground.Height;
        int left=key.X*Coast.Tile,top=key.Y*Coast.Tile;
        PlantTrees(key,ground);
        PlaceRocks(key,seed,ground);
        if(!draw)return true;
        EdgePlants(seed,ground);
        Details(left,top,left+Coast.Tile,top+Coast.Tile,_phase,_grove.Density,ground.Clear,null,(x,z)=>ground.OnFace(x,z) || ground.Bare(x,z)>.6f);
        BankPlants(key,seed,ground);
        CliffPlants(key,seed,ground);
        return true;
    }

    // Whether only the footprints are wanted, and nothing will be drawn or stood on.
    private bool _plan;

    // Footprints of all trunks and solid rocks in a tile, loaded or not. Several
    // threads may ask at once.
    internal List<Vector3> SolidsIn(Vector2I key,int seed,Coast.Survey ground)
    {
        var section=Sow();
        section._plan=true;
        section.Sprout(key,seed,ground,false);
        var found=section._obstacles.Values.SelectMany(b=>b).Distinct().Select(o=>new Vector3(o.X,o.Z,o.Radius)).ToList();
        section.Free();
        return found;
    }

    /// <summary>Whether a tile foreseen earlier can be loaded without waiting for it.</summary>
    internal bool Grown(Vector2I key)=>!_nursery.TryGetValue(key,out var ahead) || ahead.Ready.IsCompleted;

    internal void Grow(Vector2I key,int seed,Coast land,List<Segment> buildings,bool draw)
    {
        Flora section;
        if(_nursery.Remove(key,out var ahead))
        {
            section=ahead.Section;
            ahead.Ready.GetAwaiter().GetResult();
        }
        else
        {
            section=Sow();
            section.Sprout(key,seed,land.GroundAt(key.X*Coast.Tile,key.Y*Coast.Tile),draw);
        }
        _sections.Add(key,section);
        section._solids=new StaticBody3D { CollisionLayer=2,CollisionMask=0 };
        section.Embody();
        section.EmbodyRocks();
        if(draw)
        {
            section.DrawRocks(land.GroundAt(key.X*Coast.Tile,key.Y*Coast.Tile));
            section.DrawBatches();
        }
        section.AddChild(section._solids);
        section.Visible=land.Far==null;
        AddChild(section);
        section._height=land.Height;
        land.AlignFlora(section);
        foreach(var part in buildings)section.Cover(part.Site,1);
    }

    // A tile may be here for somebody else and too far away to be shown.
    internal void ShowTile(Vector2I key,bool here)
    {
        if(_sections.TryGetValue(key,out var section) && section.Visible!=here)section.Visible=here;
    }
    private bool _treesHidden;
    // Whether the trees of a tile show every branch, or stay hidden because the distance
    // draws them. Returns false if there are none to show yet.
    internal bool ShowTrees(Vector2I key,bool here)
    {
        if(!_sections.TryGetValue(key,out var section))return false;
        if(section._treesHidden==!here)return true;
        section._treesHidden=!here;
        foreach(var (batch,_) in section.trunks)
            if(batch?.Draw!=null && batch.Draw.Visible!=here)batch.Draw.Visible=here;
        return true;
    }

    internal void Unload(Vector2I key)
    {
        var section=_sections[key];
        _sections.Remove(key);
        RemoveChild(section);
        // What only this tile has goes with it. Left to the garbage collector, all of it would
        // come back for thousands of trees at once, and the engine would stop to free it.
        foreach(var child in section._solids.GetChildren())(child as CollisionShape3D)?.Shape?.Dispose();
        foreach(var child in section.GetChildren())(child as MultiMeshInstance3D)?.Multimesh?.Dispose();
        section.QueueFree();
    }
}
