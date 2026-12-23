using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static System.MathF;

// Wild populations on a continent. Every animal is a saved individual that
// counts toward the region it spawned in. Only those near a player have a body.
public partial class Expedition {
    // Animals wake beyond the end of the fog and settle again farther out, so
    // walking along the edge does not load and unload the same herd.
    const float WakeRange=128,SleepRange=160;
    // A region fills before its nearest edge can come into view.
    const float DiscoverRange=288;
    const float SpawnGap=120,BuildingGap=40,SiteGap=80;

    readonly Dictionary<Cell,RegionState> regions=new();
    readonly List<HerdPose> dormantHerd=new();
    readonly List<HunterState> dormantHunters=new();
    double nextCensus;
    int wildlifeTick;

    void ClearPopulation(){
        regions.Clear();dormantHerd.Clear();dormantHunters.Clear();
        nextCensus=0;wildlifeTick=0;
    }
    void RestorePopulation(RegionState[] saved){
        regions.Clear();
        foreach(var r in saved??Array.Empty<RegionState>())regions[r.At]=r;
    }

    // Runs before tiles stream so that a waking animal gets its own ground.
    void UpdateWildlife(bool immediate){
        if(IsGuest || !Land.Continental)return;
        if(!immediate && wildlifeTick++%6!=0)return;
        var viewers=players.Values.Select(u=>Flat(u.Body.Position)).ToArray();
        float Range(Vector2 p)=>viewers.Length==0?float.PositiveInfinity:viewers.Min(v=>v.DistanceTo(p));

        foreach(var v in viewers){
            var low=Cell.At(v-Vector2.One*DiscoverRange);
            var high=Cell.At(v+Vector2.One*DiscoverRange);
            for(int z=low.Z;z<=high.Z;z++)
            for(int x=low.X;x<=high.X;x++){
                var cell=new Cell(x,z);
                if(!cell.Valid || regions.ContainsKey(cell) || cell.Distance(v)>DiscoverRange)continue;
                Discover(cell);
                // Ordinary travel meets one new region at a time.
                if(!immediate)return;
            }
        }

        // Put distant wildlife away exactly as it stands. A tame keeps its body.
        foreach(var b in herd.ToArray())if(b.State.Trait==null && Range(b.Pos)>SleepRange){
            var a=b.State;
            if(a.Visitor!=null){a.Visitor=null;a.Mood="graze";a.Timer=12;}
            a.Speed=0;
            RemoveBeast(b);dormantHerd.Add(a);
        }
        foreach(var s in hunters.ToArray())if(Range(s.Pos)>SleepRange){
            s.State.Speed=0;
            RemoveHunter(s);dormantHunters.Add(s.State);
        }
        // Building a rigged animal takes a while. Spread a herd over a few steps.
        int budget=immediate?int.MaxValue:1;
        for(int i=0;i<dormantHerd.Count && budget>0;i++){
            var a=dormantHerd[i];
            if(Range(Flat(a.Pos.Vec()))>WakeRange)continue;
            dormantHerd.RemoveAt(i--);budget--;
            var spot=Footing(Flat(a.Pos.Vec()),DinoRadius+.1f);
            if(spot is {} p){
                if(a.Destination==a.Pos)a.Destination=new Point(Surface(p,.035f));
                a.Pos=new Point(Surface(p,.035f));
            }
            AddBeast(a);
        }
        for(int i=0;i<dormantHunters.Count && budget>0;i++){
            var h=dormantHunters[i];
            if(Range(Flat(h.Pos.Vec()))>WakeRange)continue;
            dormantHunters.RemoveAt(i--);budget--;
            if(Footing(Flat(h.Pos.Vec()),.6f) is {} p)h.Pos=new Point(Surface(p,.04f));
            AddHunter(h);
        }
    }

    // Spawn sites are chosen before their trees exist. The first time an animal
    // wakes, step it out of any trunk. Later, somebody may have built there.
    Vector2? Footing(Vector2 near,float radius){
        for(int i=0;i<1600;i++){
            var p=near+Vector2.FromAngle(i*2.399963f)*(.7f*Sqrt(i));
            for(int z=-1;z<=1;z+=2)
            for(int x=-1;x<=1;x+=2)LoadGround(Coast.TileAt(p+new Vector2(x,z)*radius));
            float h=Land.Height(p.X,p.Y);
            if(h<.6f || Trees.Blocked(p.X,p.Y,radius) || !Stock.Passable(p,radius) || Occupied(p,radius))continue;
            // An animal that is already standing safely stays exactly there.
            if(i>0 && (Abs(Land.Height(p.X+radius,p.Y)-h)>.6f*radius || Abs(Land.Height(p.X,p.Y+radius)-h)>.6f*radius))continue;
            return i==0?null:p;
        }
        return null;
    }

    readonly record struct SpawnSite(Vector2 At,Coast.Biome Biome,float Cover);
    // Gentle, dry gathering places. They depend only on the untouched ground,
    // so a herd that returns to a region can use the same clearings.
    List<SpawnSite> SpawnSites(Cell cell){
        var rng=Wildlife.Dice(Seed^0x51735,cell,0);
        var sites=new List<SpawnSite>();
        for(int i=0;i<220 && sites.Count<16;i++){
            var p=cell.Corner+new Vector2(8+rng.NextSingle()*(Wildlife.Region-16),8+rng.NextSingle()*(Wildlife.Region-16));
            if(sites.Exists(s=>s.At.DistanceTo(p)<SiteGap) || !SpawnGround(p))continue;
            float cover=0;
            for(int j=0;j<6;j++){
                var q=p+Vector2.FromAngle(j*Tau/6)*8;
                cover+=Trees.Cover(q.X,q.Y)/6;
            }
            sites.Add(new(p,Land.BiomeAt(Mathf.RoundToInt(p.X),Mathf.RoundToInt(p.Y)),cover));
        }
        return sites;
    }
    bool SpawnGround(Vector2 p){
        float h=Land.WorldHeight(p.X,p.Y,true);
        return h>=1.2f && Abs(Land.WorldHeight(p.X+3,p.Y,true)-h)<1.2f && Abs(Land.WorldHeight(p.X,p.Y+3,true)-h)<1.2f;
    }

    // The first visit runs the ordinary loop back to back until it is full.
    void Discover(Cell cell){
        const int side=8;
        int land=0;
        for(int z=0;z<side;z++)
        for(int x=0;x<side;x++){
            var p=cell.Corner+new Vector2(x+.5f,z+.5f)*(Wildlife.Region/side);
            if(Land.BiomeAt((int)p.X,(int)p.Y)!=Coast.Biome.Ocean)land++;
        }
        var size=Wildlife.Capacities[Wildlife.Dice(Seed^0x2A6D,cell,0).Next(Wildlife.Capacities.Length)];
        // Open water supports nothing. A thin coast gets its share.
        var region=new RegionState{At=cell,Capacity=Mathf.RoundToInt(size*land/(float)(side*side))};
        regions.Add(cell,region);
        int count=0;
        var sites=region.Capacity>0?SpawnSites(cell):null;
        for(int i=0;i<4000 && count<region.Capacity;i++)count+=SpawnLoop(region,count,sites);
        // Anything that had no room to spawn arrives later like any other.
        region.Filling=count<region.Capacity;
        region.Next=Seconds+Wildlife.Interval;
        if(count>0)GD.Print($"REGION {cell.X},{cell.Z} capacity={region.Capacity} wildlife={count}");
    }

    void TickPopulations(){
        if(!Land.Continental || Seconds<nextCensus)return;
        nextCensus=Seconds+1;
        var counts=Census();
        foreach(var region in regions.Values){
            int count=counts.GetValueOrDefault(region.At);
            if(!region.Filling){
                if(count>=region.Threshold)continue;
                region.Filling=true;
                region.Next=Seconds+Wildlife.Interval;
            }else if(count>=region.Capacity)region.Filling=false;
            else if(Seconds>=region.Next){
                region.Next=Seconds+Wildlife.Interval;
                SpawnLoop(region,count,SpawnSites(region.At));
            }
        }
    }
    // Everything still wild counts, awake or not. A tame has left the region.
    Dictionary<Cell,int> Census(){
        var counts=new Dictionary<Cell,int>();
        void Count(Cell? at){if(at is {} cell)counts[cell]=counts.GetValueOrDefault(cell)+1;}
        foreach(var b in herd)if(b.State.Trait==null)Count(b.State.Region);
        foreach(var a in dormantHerd)Count(a.Region);
        foreach(var s in hunters)Count(s.State.Region);
        foreach(var h in dormantHunters)Count(h.Region);
        return counts;
    }

    // One pass of the loop. Returns how many animals joined the region.
    int SpawnLoop(RegionState region,int count,List<SpawnSite> sites){
        var rng=Wildlife.Dice(Seed,region.At,++region.Turn);
        var row=Wildlife.Roll(sites.Select(s=>s.Biome).Distinct().SelectMany(b=>Wildlife.Table[b]),rng);
        if(row==null)return 0;
        // A new group keeps to itself and appears where nobody could see it.
        var open=sites.Where(s=>Wildlife.Table[s.Biome].Contains(row) && SpawnClear(s.At,12) &&
            !WildNear(s.At,SiteGap*.5f)).ToList();
        if(open.Count==0)return 0;
        var site=open.MaxBy(s=>row.Cover*s.Cover+rng.NextSingle());
        int size=Math.Min(rng.Next(row.Least,row.Most+1),region.Capacity-count);
        var placed=new List<Vector2>();
        for(int i=0;i<60 && placed.Count<size;i++){
            var p=placed.Count==0?site.At:site.At+Vector2.FromAngle(rng.NextSingle()*Tau)*(5+9*rng.NextSingle());
            if(placed.Exists(q=>q.DistanceTo(p)<5) || !SpawnGround(p) || !SpawnClear(p,0))continue;
            placed.Add(p);
            Spawn(row.Kind,region.At,p,rng);
        }
        return placed.Count;
    }
    bool SpawnClear(Vector2 p,float margin)=>
        players.Values.All(u=>Flat(u.Body.Position).DistanceTo(p)>=SpawnGap+margin) &&
        !Stock.Parts.Any(part=>part.Site.Xz.DistanceTo(p)<BuildingGap+margin);
    bool WildNear(Vector2 p,float range)=>
        herd.Exists(b=>b.State.Trait==null && b.Pos.DistanceTo(p)<range) || hunters.Exists(s=>s.Pos.DistanceTo(p)<range) ||
        dormantHerd.Exists(a=>Flat(a.Pos.Vec()).DistanceTo(p)<range) || dormantHunters.Exists(h=>Flat(h.Pos.Vec()).DistanceTo(p)<range);

    void Spawn(Wildlife.Species kind,Cell region,Vector2 p,Random rng){
        float angle=rng.NextSingle()*Tau-PI;
        int salt=rng.Next();
        if(kind==Wildlife.Species.Utahraptor){
            dormantHunters.Add(new HunterState{Pos=new Point(Surface(p,.04f)),Angle=angle,Region=region,Salt=salt});
            return;
        }
        var a=NewGrazer(p,rng.Next(CoastKit.Names.Length),angle,rng,region,salt);
        // Prefer a name nobody is using yet. Names repeat only once all are taken.
        var used=herd.Select(b=>b.State).Concat(dormantHerd).CountBy(o=>o.Name).ToDictionary();
        var order=Enumerable.Range(0,CoastKit.Called.Length).ToArray();
        rng.Shuffle(order);
        a.Call=order.MinBy(i=>used.GetValueOrDefault(CoastKit.Called[i]));
        dormantHerd.Add(a);
    }
    HerdPose NewGrazer(Vector2 p,int pattern,float angle,Random rng,Cell? region=null,int salt=0){
        var here=new Point(Surface(p,.035f));
        return new HerdPose{Pack=new(),Id=RecordFormat.Id(),Pattern=pattern,Pos=here,Home=here,Destination=here,
            Angle=angle,Timer=7+13*rng.NextSingle(),Wild=new[]{rng.Next(3,11),rng.Next(3,11),rng.Next(3,11)},
            Region=region,Salt=salt};
    }
}
