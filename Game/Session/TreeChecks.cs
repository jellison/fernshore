using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static System.MathF;

public partial class Expedition
{
    // One rule says where trees stand, near and far, in the woods and on the mountains.
    public async Task<int> CheckTrees(bool sample=false)
    {
        if(!IsTesting)throw new InvalidOperationException();
        int checks=0;
        void Check(bool ok,string message){Expect(ok,message);checks++;}
        foreach(int seed in sample?new[]{11209}:new[]{11209,417,-72977,16})
        {
            Rebuild(seed,true,"Grove",weights:Mix(50,50));
            CheckStand(sample,Check);
        }
        await CheckFelling(Check);
        return checks;
    }

    // Every tree of the first land. The sample looks at the rocks of one tile in sixteen only,
    // and of those around the tops.
    void CheckStand(bool sample,Action<bool,string> check)
    {
        var low=Coast.TileAt(Land.Bounds(Land.Home).Position);
        int side=Land.Bounds(Land.Home).Size.X/Coast.Tile+1;
        var tiles=Enumerable.Range(0,side*side).Select(n=>low+new Vector2I(n%side,n/side))
            .Where(k=>Land.LandAt(k.X*Coast.Tile+16,k.Y*Coast.Tile+16)==Land.Home).ToArray();
        var tops=Land.HeightsOf(Land.Home).Mountains;
        var trees=new List<Flora.Trunk>[tiles.Length];
        // Woods, border, the lower and upper half of a mountain and close to its top.
        string[] names={"woods","border","lower half","upper half","by the tops"};
        var level=new long[names.Length];var grown=new long[names.Length];
        int Part(Coast.Survey ground,float x,float z)
        {
            float share=ground.Mountainous(x,z);
            if(share<=0)return 0;
            if(share<1)return 1;
            float summit=ground.Summit(x,z,ground.Height(x,z));
            return summit>.6f?4:summit>0?3:2;
        }
        int wrong=0,missing=0,near=0,crowded=0,inside=0;
        object gate=new();
        Parallel.For(0,tiles.Length,n=>
        {
            var key=tiles[n];
            var ground=new Coast.Survey(Land,key);
            var glance=Coast.Survey.Glance(Land,key);
            var found=trees[n]=new List<Flora.Trunk>();
            var standing=new Flora.Trunk?[Flora.TreeSlots];
            for(int slot=0;slot<Flora.TreeSlots;slot++)
                if(Trees.TreeAt(key,slot,ground,out var tree)){standing[slot]=tree;found.Add(tree);}
            int differ=0;
            // Backward, because nothing may depend on what was asked before.
            for(int slot=Flora.TreeSlots-1;slot>=0;slot--)
            {
                Flora.Trunk? afar=Trees.TreeAt(key,slot,glance,out var tree)?tree:null;
                if(afar!=standing[slot])differ++;
            }
            // The planted tile has the same trunks and no others.
            bool look=!sample || n%16==0 || tops.Any(m=>m.Green.DistanceTo(((Vector2)key+Vector2.One*.5f)*Coast.Tile)<64);
            var solids=look?Trees.SolidsIn(key,Seed,ground):null;
            int absent=!look?0:found.Count(t=>!solids.Contains(new(t.X,t.Z,t.Girth))),pressed=0;
            if(look)foreach(var t in found)foreach(var o in solids)
                if((o.X!=t.X || o.Y!=t.Z) && new Vector2(o.X,o.Y).DistanceTo(new(t.X,t.Z))-o.Z-t.Girth<2*(DinoRadius+.07f))pressed++;
            int green=!look?0:solids.Count(o=>tops.Any(m=>m.Green.DistanceTo(new(o.X,o.Y))<Coast.GreenSide*.5f*Sqrt(2)));
            var ha=new long[names.Length];var count=new long[names.Length];
            for(int z=2;z<Coast.Tile;z+=4)for(int x=2;x<Coast.Tile;x+=4)
            {
                float px=key.X*Coast.Tile+x,pz=key.Y*Coast.Tile+z;
                if(ground.Height(px,pz)>1.8f && !ground.OnFace(px,pz))ha[Part(ground,px,pz)]+=16;
            }
            foreach(var t in found)count[Part(ground,t.X,t.Z)]++;
            lock(gate)
            {
                wrong+=differ;missing+=absent;near+=found.Count;crowded+=pressed;inside+=green;
                for(int i=0;i<names.Length;i++){level[i]+=ha[i];grown[i]+=count[i];}
            }
        });
        check(near>10000 && missing==0 && wrong<near*.01f,
            $"The {near} trees of a land stand where their spots say, and {wrong} of them are different from afar   ·   {Seed}");
        // Across the borders of tiles too, which know nothing about each other.
        var all=trees.SelectMany((list,n)=>list.Select(t=>(Tile:tiles[n],Tree:t))).ToLookup(t=>t.Tile,t=>t.Tree);
        float tight=float.PositiveInfinity;
        foreach(var key in tiles)foreach(var next in new[]{key,key+Vector2I.Right,key+Vector2I.Down,key+Vector2I.One,key+new Vector2I(-1,1)})
            foreach(var a in all[key])foreach(var b in all[next])
                if(a!=b)tight=Min(tight,new Vector2(a.X-b.X,a.Z-b.Z).Length()-a.Girth-b.Girth);
        check(crowded==0 && tight>2.89f,$"{tight:0.00} m or more lie between any two trunks, and an animal fits between {crowded} fewer pairs of trunk and rock than it should   ·   {Seed}");
        check(inside==0,$"{inside} trunks or rocks stand on the greens of the {tops.Length} tops, corners included   ·   {Seed}");
        var density=Enumerable.Range(0,names.Length).Select(i=>grown[i]*1e4f/Math.Max(1,level[i])).ToArray();
        check(density[0] is >85 and <125 && density[1]>.75f*density[0] && density[1]<1.3f*density[0] &&
            density[2]>.8f*density[0] && density[3]>.6f*density[0] && density[4]>.35f*density[0] && density[4]<density[2],
            $"Trees per hectare of level ground: {string.Join(", ",names.Select((n,i)=>$"{density[i]:0} {n}"))}   ·   {Seed}");
        // Rows would show from above. Where trees stand in their tiles has to be even.
        var places=new int[8];
        foreach(var t in all.SelectMany(g=>g))places[(int)((t.X-Floor(t.X/Coast.Tile)*Coast.Tile)/Coast.Tile*8)]++;
        check(places.Min()>.6f*near/8 && places.Max()<1.4f*near/8,$"No eighth of a tile has fewer than {800f*places.Min()/near:0}% or more than {800f*places.Max()/near:0}% of its share of trees   ·   {Seed}");
    }

    // A tree on a mountain stays down for whoever comes later.
    async Task CheckFelling(Action<bool,string> check)
    {
        Rebuild(11209,true,"Grove",weights:Mix(50,50));SetPause(false);
        ClearPopulation();
        void MoveTo(Vector2 p){Walker.Position=Arriving(p);Walker.Velocity=Vector3.Zero;StreamWorld(true);}
        var start=Land.Landing;
        var top=Land.HeightsOf(Land.Home).Mountains.MaxBy(m=>m.Height).Green;
        Check(top);
        void Check(Vector2 at)
        {
            MoveTo(at);
            int same=0,other=0;
            foreach(var key in Land.Loaded)
            {
                var glance=Coast.Survey.Glance(Land,key);
                for(int slot=0;slot<Flora.TreeSlots;slot++)
                {
                    long id=Flora.TreeId(key,slot);
                    if(Trees.TreeAt(key,slot,Land.GroundAt(key.X*Coast.Tile,key.Y*Coast.Tile),out var t)?
                        Trees.HasTree(id) && Trees.TreePose(id)==t.Pose:!Trees.HasTree(id))same++;else other++;
                }
            }
            check(same>1000 && other==0,$"All {same} spots around a top hold in play what the rule says. {other} do not");
        }
        await Step(3);
        Trees.NearbyTrees(Walker.Position,90,nearbyTrees);
        long trunk=0;Patch tree=null;Vector2 stance=default;
        foreach(long id in nearbyTrees.OrderBy(i=>Trees.TreePose(i).Origin.DistanceTo(Walker.Position)))
        {
            tree=ForestTree(id);trunk=id;
            stance=Enumerable.Range(0,16).Select(i=>Xz(tree)+Vector2.Down.Rotated(i*Mathf.Tau/16)*1.7f)
                .FirstOrDefault(p=>ClearFor(me,p,.5f) && !Land.Steep(p,.5f) && Abs(Land.Height(p.X,p.Y)-Land.Height(tree.X,tree.Z))<.6f);
            if(stance!=default)break;
        }
        // What somebody has who joined before.
        MoveTo(start);await Step(2);
        var early=RecordFormat.Decode<DiskWorld>(RecordFormat.Encode(DiskImage()));
        MoveTo(stance);await Step(3);
        me.Bag["axe"]=1;BindSlot(6,"axe");SelectSlot(6);
        await AimAt(Surface(Xz(tree),1));
        var chop=new Operation("chop",tree.Id);
        bool cut=true;
        for(int i=0;i<4;i++)cut&=KitAction(me,chop,out _)==null;
        // Its place in the tile, not in the order of planting. A neighbor may never fall instead.
        bool Down()=>Trees.HasTree(trunk) && !Trees.Blocked(tree.X,tree.Z,.01f) && KitAction(me,chop,out _)!=null;
        bool Others()
        {
            Trees.NearbyTrees(Walker.Position,60,nearbyTrees);
            return nearbyTrees.Count>10 && nearbyTrees.All(id=>id!=trunk && Trees.Blocked(Trees.TreePose(id).Origin.X,Trees.TreePose(id).Origin.Z,.01f));
        }
        check(cut && Down() && Others(),"Four strokes fell a tree near the top and no other");
        MoveTo(start);await Step(2);
        bool gone=!Trees.HasTree(trunk);
        MoveTo(stance);await Step(2);
        check(gone && Down() && Others(),"It is still down after the tile was away");
        var saved=RecordFormat.Decode<DiskWorld>(RecordFormat.Encode(DiskImage()));
        var news=RecordFormat.Decode<Packet>(RecordFormat.Encode(new Packet("edit",Change:new Edit(early.State.Revision+1,Field:field))));
        Rebuild(saved.State);LoadDisk(saved);await Step(2);
        check(Down() && Others(),"It is still down in the saved world");

        // A guest who hears of it while the tile is away, and one who stands there.
        foreach(bool there in new[]{false,true})
        {
            Rebuild(early.State);LoadDisk(early);SetPause(false);
            if(there)MoveTo(stance);
            await Step(2);
            bool stood=!there || Trees.Blocked(tree.X,tree.Z,.01f);
            ProcessHost(news);
            if(!there)MoveTo(stance);
            await Step(2);
            check(stood && Down() && Others(),there?"A guest beside it sees it fall":"A guest who comes later finds it down");
        }
    }
}
