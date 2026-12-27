using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static System.MathF;

// Animals without a body, filed by the region they stand in. A long journey
// leaves thousands behind, and only the few around a player ever matter.
sealed class Dormant<T>:IEnumerable<T> where T:class {
    readonly Func<T,Point> where;
    readonly Func<T,Cell?> home;
    readonly Dictionary<Cell,List<T>> cells=new();
    // How many count toward each region, wherever they stand.
    public readonly Dictionary<Cell,int> Homes=new();
    public int Count {get;private set;}
    public Dormant(Func<T,Point> at,Func<T,Cell?> region){where=at;home=region;}
    void Tally(T a,int change){
        Count+=change;
        if(home(a) is {} cell)Homes[cell]=Homes.GetValueOrDefault(cell)+change;
    }
    Vector2 Place(T a)=>new(where(a).X,where(a).Z);
    public void Add(T a){
        var cell=Cell.At(Place(a));
        if(!cells.TryGetValue(cell,out var here))cells[cell]=here=new();
        here.Add(a);Tally(a,1);
    }
    public bool Remove(T a){
        if(!cells.TryGetValue(Cell.At(Place(a)),out var here) || !here.Remove(a))return false;
        Tally(a,-1);return true;
    }
    public void RemoveAll(Predicate<T> match){foreach(var a in this.Where(a=>match(a)).ToList())Remove(a);}
    public void Clear(){cells.Clear();Homes.Clear();Count=0;}
    public List<T> Near(Vector2 p,float range){
        var found=new List<T>();
        var low=Cell.At(p-Vector2.One*range);
        var high=Cell.At(p+Vector2.One*range);
        for(int z=low.Z;z<=high.Z;z++)
        for(int x=low.X;x<=high.X;x++)
            if(cells.TryGetValue(new(x,z),out var here))
                foreach(var a in here)if(Place(a).DistanceTo(p)<=range)found.Add(a);
        return found;
    }
    public IEnumerator<T> GetEnumerator()=>cells.Values.SelectMany(l=>l).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator()=>GetEnumerator();
}

// Wild populations on a continent. Every animal is a saved individual that
// counts toward the region it spawned in. Only those near a player have a body.
public partial class Expedition {
    // Animals wake beyond the end of the fog and settle again farther out, so
    // walking along the edge does not load and unload the same herd.
    const float WakeRange=128,SleepRange=160;
    // A region fills before its nearest edge can come into view.
    const float DiscoverRange=288;
    const float SpawnGap=120,BuildingGap=40;
    // Space between gathering places, and from a new group's center to the
    // next animal. A group is at most 28 m across, so two never merge.
    const float SiteGap=48,GroupGap=36;

    readonly Dictionary<Cell,RegionState> regions=new();
    readonly Dormant<HerdPose> dormantHerd=new(a=>a.Pos,a=>a.Region);
    readonly Dormant<HunterState> dormantHunters=new(h=>h.Pos,h=>h.Region);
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
                if(cell.Valid && !regions.ContainsKey(cell) && cell.Distance(v)<=DiscoverRange && Surveyed(cell))Discover(cell);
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
        // Everything in range wakes in this one update, so a herd never appears
        // piece by piece. This happens beyond the end of the fog.
        foreach(var v in viewers)foreach(var a in dormantHerd.Near(v,WakeRange)){
            if(!Settled(Flat(a.Pos.Vec())))continue;
            dormantHerd.Remove(a);
            var spot=Footing(Flat(a.Pos.Vec()),DinoRadius+.1f);
            if(spot is {} p){
                if(a.Destination==a.Pos)a.Destination=new Point(Surface(p,.035f));
                a.Pos=new Point(Surface(p,.035f));
            }
            // Nobody has met this one before, so it can take a free name.
            if(a.Region!=null)a.Call??=FreeName(a);
            AddBeast(a);
        }
        foreach(var v in viewers)foreach(var h in dormantHunters.Near(v,WakeRange)){
            if(!Settled(Flat(h.Pos.Vec())))continue;
            dormantHunters.Remove(h);
            if(Footing(Flat(h.Pos.Vec()),.6f) is {} p)h.Pos=new Point(Surface(p,.04f));
            AddHunter(h);
        }
    }
    // Avoid every tame in the world, then the wildlife in view. A name repeats
    // only once all 48 are in use around the party.
    int FreeName(HerdPose a){
        var used=herd.GroupBy(b=>b.Name).ToDictionary(g=>g.Key,g=>g.Sum(b=>b.State.Trait!=null?100:1));
        var order=Enumerable.Range(0,CoastKit.Called.Length).ToArray();
        new Random(a.Salt).Shuffle(order);
        return order.MinBy(i=>used.GetValueOrDefault(CoastKit.Called[i]));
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
            // An animal that is already standing safely stays exactly there. One
            // beside a face may keep its place, but nothing stays on the face.
            if(i>0?Land.Steep(p,radius,.6f):Land.Steep(p,.3f,1))continue;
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
        for(int i=0;i<600 && sites.Count<64;i++){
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
    // Everything that can live here. Where that is nothing, nothing may spawn.
    Wildlife.Spawn[] Residents(Vector2 p)=>Wildlife.Table[Land.BiomeAt(Mathf.RoundToInt(p.X),Mathf.RoundToInt(p.Y))];
    bool SpawnGround(Vector2 p){
        if(Residents(p).Length==0)return false;
        float h=Land.WorldHeight(p.X,p.Y,true);
        if(h<1.2f)return false;
        for(int i=0;i<4;i++){
            var q=p+Vector2.FromAngle(i*Tau/4)*3;
            if(Abs(Land.WorldHeight(q.X,q.Y,true)-h)>=1.2f)return false;
        }
        // Corners between those four may still hold the end of a face.
        return !Land.NearFace(p.X,p.Y,DinoRadius+.5f);
    }

    // The number of animals is settled once and saved, so the ground has to be there first.
    bool Surveyed(Cell cell)=>Land.Ready(cell.Corner+Vector2.One*(Wildlife.Region/2),Wildlife.Region*.75f);

    // The first visit runs the ordinary loop back to back until it is full.
    void Discover(Cell cell){
        const int side=8;
        int land=0;
        for(int z=0;z<side;z++)
        for(int x=0;x<side;x++){
            var p=cell.Corner+new Vector2(x+.5f,z+.5f)*(Wildlife.Region/side);
            if(Residents(p).Length>0)land++;
        }
        var size=Wildlife.Capacities[Wildlife.Dice(Seed^0x2A6D,cell,0).Next(Wildlife.Capacities.Length)];
        // Open water and empty biomes support nothing. A region that is partly
        // either gets its share, so the rest of it is no more crowded.
        var region=new RegionState{At=cell,Capacity=Mathf.RoundToInt(size*land/(float)(side*side))};
        regions.Add(cell,region);
        int count=0;
        var sites=region.Capacity>0?SpawnSites(cell):null;
        // The sites depend only on the untouched ground. A strip too thin for
        // even one would look for it again every minute and never find it.
        if(sites?.Count==0)region.Capacity=0;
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
                // A land nobody has been to since the world was opened waits for somebody
                // to come near. Planning it now would hold up the lands that players are
                // on their way to. Each region keeps its own minute meanwhile, so they do
                // not all refill at once when the land is ready.
                if(!Surveyed(region.At))continue;
                SpawnLoop(region,count,SpawnSites(region.At));
            }
        }
    }
    // Everything still wild counts, awake or not. A tame has left the region.
    Dictionary<Cell,int> Census(){
        var counts=new Dictionary<Cell,int>(dormantHerd.Homes);
        foreach(var (cell,n) in dormantHunters.Homes)counts[cell]=counts.GetValueOrDefault(cell)+n;
        void Count(Cell? at){if(at is {} cell)counts[cell]=counts.GetValueOrDefault(cell)+1;}
        foreach(var b in herd)if(b.State.Trait==null)Count(b.State.Region);
        foreach(var s in hunters)Count(s.State.Region);
        return counts;
    }

    // One pass of the loop. Returns how many animals joined the region.
    int SpawnLoop(RegionState region,int count,List<SpawnSite> sites){
        var rng=Wildlife.Dice(Seed,region.At,++region.Turn);
        var row=Wildlife.Roll(sites.Select(s=>s.Biome).Distinct().SelectMany(b=>Wildlife.Table[b]),rng);
        if(row==null)return 0;
        // A new group keeps to itself and appears where nobody could see it.
        var open=sites.Where(s=>Wildlife.Table[s.Biome].Contains(row) && SpawnClear(s.At,12) &&
            !WildNear(s.At,GroupGap)).ToList();
        if(open.Count==0)return 0;
        var site=open.MaxBy(s=>row.Cover*s.Cover+rng.NextSingle());
        int size=Math.Min(rng.Next(row.Least,row.Most+1),region.Capacity-count);
        var placed=new List<Vector2>();
        for(int i=0;i<60 && placed.Count<size;i++){
            var p=placed.Count==0?site.At:site.At+Vector2.FromAngle(rng.NextSingle()*Tau)*(5+9*rng.NextSingle());
            // Whole centimetres keep a save short.
            p=p.Snapped(.01f);
            if(placed.Exists(q=>q.DistanceTo(p)<5) || !SpawnGround(p) || !SpawnClear(p,0) ||
                !Residents(p).Contains(row))continue;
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
        dormantHerd.Near(p,range).Count>0 || dormantHunters.Near(p,range).Count>0;

    void Spawn(Wildlife.Species kind,Cell region,Vector2 p,Random rng){
        float angle=rng.NextSingle()*Tau-PI;
        int salt=rng.Next();
        if(kind==Wildlife.Species.Utahraptor){
            dormantHunters.Add(new HunterState{Pos=new Point(Surface(p,.04f)),Angle=angle,Region=region,Salt=salt});
            return;
        }
        var a=NewGrazer(p,rng.Next(CoastKit.Names.Length),angle,rng,region,salt);
        dormantHerd.Add(a);
    }
    HerdPose NewGrazer(Vector2 p,int pattern,float angle,Random rng,Cell? region=null,int salt=0){
        var here=new Point(Surface(p,.035f));
        return new HerdPose{Pack=new(),Id=RecordFormat.Id(),Pattern=pattern,Pos=here,Home=here,Destination=here,
            Angle=angle,Timer=7+13*rng.NextSingle(),Wild=new[]{rng.Next(3,11),rng.Next(3,11),rng.Next(3,11)},
            Region=region,Salt=salt};
    }
}
