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

    // A tile has at most 25 trunks. Use the bottom five bits for a trunk
    // and two 20-bit coordinates for its tile, independent of load order.
    const int TileBias=1<<19;
    static long TreeBase(Vector2I key)=>((long)(key.X+TileBias)<<25) | ((long)(key.Y+TileBias)<<5);
    internal static bool ValidTreeId(long id,bool streamed)=>streamed
        ? id>=0 && id<(1L<<45) && (id&31)<25 : id is >=0 and <4096;

    Flora TreeOwner(long key,out int slot)
    {
        slot=-1;
        if(!ValidTreeId(key,_sections!=null))return null;
        var section=this;
        if(_sections!=null)
        {
            var tile=new Vector2I((int)(key>>25)-TileBias,(int)((key>>5)&0xfffff)-TileBias);
            if(!_sections.TryGetValue(tile,out section))return null;
            key&=31;
        }
        slot=(int)key;
        return slot<section.trunks.Count?section:null;
    }
    internal bool HasTree(long key)=>TreeOwner(key,out _)!=null;

    internal void RestoreCuts(Vector2I key,Dictionary<long,int> cuts)
    {
        if(cuts==null || cuts.Count==0)return;
        long start=TreeBase(key);
        var section=_sections[key];
        for(int i=0;i<section.trunks.Count;i++)
            if(cuts.GetValueOrDefault(start+i)==4)section.SetLocalFelled(i,true,false);
    }

    internal void StartWoodland(int seed)
    {
        _sections=new();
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
            _nursery.Add(key,(section,land.After(key,ground=>section.Sprout(key,seed,ground,_grove,_phase,draw))));
        }
    }
    public override void _Notification(int what)
    {
        if(what!=NotificationPredelete)return;
        foreach(var (section,_) in _nursery.Values)section.Free();
        _nursery.Clear();
    }

    private Flora Sow()=>new(){_library=_library,_shapes=_shapes,_outcrop=_outcrop,_grove=_grove};

    // A pure function of the seed. It must not call the engine.
    private bool Sprout(Vector2I key,int seed,Coast.Survey ground,Grove grove,float phase,bool draw)
    {
        _rng=new Random(unchecked(seed ^ (key.X*73856093) ^ (key.Y*19349663)));
        _height=ground.Height;
        int left=key.X*Coast.Tile,top=key.Y*Coast.Tile;
        if(Woody)MountainTrees(key,seed,ground);
        else Trees(left,top,grove,ground);
        PlaceRocks(key,seed,ground);
        if(!draw)return true;
        EdgePlants(seed,ground);
        Details(left,top,left+Coast.Tile,top+Coast.Tile,phase,grove.Density,ground.Clear,null,ground.OnFace);
        BankPlants(key,seed,ground);
        if(Coast.Mountainous)AlpineCover(key,seed,ground);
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
        section.Sprout(key,seed,ground,_grove,_phase,false);
        var found=section._obstacles.Values.SelectMany(b=>b).Distinct().Select(o=>new Vector3(o.X,o.Z,o.Radius)).ToList();
        section.Free();
        return found;
    }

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
            section.Sprout(key,seed,land.GroundAt(key.X*Coast.Tile,key.Y*Coast.Tile),_grove,_phase,draw);
        }
        _sections.Add(key,section);
        section._solids=new StaticBody3D { CollisionLayer=2,CollisionMask=0 };
        section.Embody();
        section.EmbodyRocks();
        if(draw)
        {
            section.DrawRocks();
            if(Coast.Mountainous)section.DrawScree();
            section.DrawBatches();
        }
        section.AddChild(section._solids);
        AddChild(section);
        section._height=land.Height;
        land.AlignFlora(section);
        foreach(var part in buildings)section.Cover(part.Site,1);
    }

    internal void Unload(Vector2I key)
    {
        var section=_sections[key];
        _sections.Remove(key);
        RemoveChild(section);
        section.QueueFree();
    }

    private void Trees(int left,int top,Grove grove,Coast.Survey land)
    {
        // Insetting a jittered candidate in its own cell leaves a pack-width
        // passage even across tile edges. No neighbouring load order matters.
        const int cells=5;
        const float stride=Cell/cells;
        for(int i=0;i<cells;i++)
        for(int j=0;j<cells;j++)
        {
            float x=left+(i+.5f)*stride+Pick(-1.1f,1.1f);
            float z=top+(j+.5f)*stride+Pick(-1.1f,1.1f);
            float y=_height(x,z);
            if(y<.6f || land.Clear(x,z))continue;
            float density=grove.Density(x,z),roll=Pick(0,1);
            // Leave some cells open. Rockery fills the space between the trees.
            if(roll<.07f+.05f*Math.Max(0,-density))continue;
            if(y>=1.8f && roll<.56f+.53f*density)
            {
                // Roll for the tree first, so that a rejected one moves no other.
                bool broad=grove.Density(z,-x)+Pick(-.62f,.62f)>.30f+.035f*(y-12);
                var kind=broad?(Form)_rng.Next((int)Form.Oak,(int)Form.Birch+1)
                              :(Form)_rng.Next((int)Form.Pine,(int)Form.Fir+1);
                float size=Pick(.65f,1.35f),turn=Pick(0,MathF.Tau),girth=broad?.31f:.23f;
                if(!land.SolidGround(x,z,girth*size) || Coast.Mountainous && !Survives(x,z,y))continue;
                Place(kind,x,z,size,girth,broad?4.1f:6.7f,turn);
            }
        }
    }
}
