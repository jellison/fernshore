using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

public partial class Expedition {
    // Sample the actual surface and collision data. A dry spawn alone is not
    // enough if a pack animal could never carry logs back from the forest.
    private bool WildernessReach(out int loads,out int grazers){
        const int edge=110, side=2*edge+1;
        var height=new float[side,side];
        var closed=new bool[side,side];
        var reached=new bool[side,side];
        int open=0;
        for(int z=0;z<side;z++)for(int x=0;x<side;x++){
            var h=height[x,z]=Land.Height(x-edge,z-edge);
            if(!float.IsFinite(h) || h < -9 || h>=95)
                throw new InvalidOperationException($"Unplayable height on {Seed} at {x-edge}, {z-edge}: {h}");
            closed[x,z]=h<=0 || Trees.Blocked(x-edge,z-edge,DinoRadius+.13f);
            if(!closed[x,z])open++;
        }
        var queue=new Queue<(int X,int Z)>();
        int visited=0;
        void Enter(int x,int z,float prior){
            if(x<0 || z<0 || x>=side || z>=side || closed[x,z] || Math.Abs(height[x,z]-prior)>.93f)return;
            reached[x,z]=closed[x,z]=true;
            queue.Enqueue((x,z));visited++;
        }
        var start=Land.Landing;
        Enter(Mathf.RoundToInt(start.X)+edge,Mathf.RoundToInt(start.Y)+edge,Land.Height(start.X,start.Y));
        while(queue.TryDequeue(out var cell)){
            var (x,z)=cell;
            float h=height[x,z];
            Enter(x-1,z,h);Enter(x+1,z,h);Enter(x,z-1,h);Enter(x,z+1,h);
        }
        bool Access(Vector2 p){
            int x=Mathf.RoundToInt(p.X)+edge,z=Mathf.RoundToInt(p.Y)+edge;
            for(int j=Math.Max(0,z-2);j<=Math.Min(side-1,z+2);j++)
            for(int i=Math.Max(0,x-2);i<=Math.Min(side-1,x+2);i++)
                if(reached[i,j] && p.DistanceSquaredTo(new Vector2(i-edge,j-edge))<=9)return true;
            return false;
        }
        loads=field.Spots.Count(p=>p.Kind=="timber" && !p.Shore && Access(Xz(p)));
        grazers=herd.Count(b=>Access(b.Pos));
        return visited>open*.65f && loads>=4 && grazers>=1;
    }

    public async Task<int> CheckWilderness(int samples=6){
        if(!IsTesting || samples<1)throw new InvalidOperationException("Use a disposable world and at least one seed.");
        int n=0;
        void Check(bool ok,string title){Expect(ok,title+"   ·   "+Seed);n++;}
        int[] edges={417,932,0,int.MinValue,int.MaxValue,-72977};
        var starts=new List<Vector2>();
        var herds=new List<Vector2>();
        var hunts=new List<Vector2>();
        var woods=new List<Vector2>();
        var relief=new List<float[]>();
        var rng=new System.Random(5027);
        float[] Heights(){
            var a=new List<float>();
            for(int z=-100;z<=100;z+=10)for(int x=-100;x<=100;x+=10)a.Add(Land.Height(x,z));
            return a.ToArray();
        }
        // World, character and item identifiers are intentionally new each
        // time. Geography, the rolled herd, resource positions and initial clearings repeat.
        string Geography()=>RecordFormat.Encode(new {
            Start=new[]{Land.Landing.X,Land.Landing.Y},Heights=Heights(),
            Trunks=Enumerable.Range(-100,201).SelectMany(x=>Enumerable.Range(-50,101)
                .Select(z=>Trees.Blocked(x,2*z,.85f))).ToArray(),
            Herd=herd.Select(b=>new{b.State.Home,b.State.Wild,b.State.Pattern}).ToArray(),
            Clearings=spawnSamples.Select(p=>new[]{p.X,p.Y}).ToArray(),
            Patches=field.Spots.Select(p=>new{p.Kind,p.X,p.Z,p.Shore}).ToArray()
        });
        SetPause(false);
        string firstMap=null,firstWorld=null;
        for(int trial=0;trial<samples;trial++){
            int seed=trial<edges.Length?edges[trial]:(int)rng.NextInt64(int.MinValue,(long)int.MaxValue+1);
            Rebuild(seed,true,"Willow");
            if(trial==0){firstMap=Geography();firstWorld=WorldId;}
            var here=Land.Landing;
            Patch Closest(string kind)=>field.Spots.Where(p=>p.Kind==kind && (kind!="timber"||p.Shore))
                .MinBy(p=>Xz(p).DistanceTo(here));
            var firstWood=field.Spots.Where(p=>p.Kind=="timber"&&!p.Shore).MinBy(p=>Xz(p).DistanceTo(here));
            starts.Add(here);herds.Add(herd[0].Pos);hunts.Add(spawnSamples[0]);woods.Add(Xz(firstWood));
            var heights=Heights();relief.Add(heights);
            var fresh=Snapshot(true);
            Check(Wilderness && Survival && Land.Wilderness && Flat(Walker.Position).DistanceTo(here)<.05f &&
                Dry(here) && !Trees.Blocked(here.X,here.Y,1f) && me.Bag.Count==0 && Stock.Parts.Count==0 &&
                fresh.Seed==seed && fresh.WorldName=="Willow" && fresh.Version==RecordFormat.ShoreVersion &&
                RecordFormat.Valid(fresh),"Fresh dry landing, empty gear, valid named world with its original seed");
            var forward=Flat(Facing);
            float Ahead(int meters){
                var p=here+forward*meters;
                return Land.Height(p.X,p.Y);
            }
            int beach=Enumerable.Range(1,40).FirstOrDefault(i=>Ahead(i)<=0);
            bool level=Enumerable.Range(0,32).All(i=>{
                var edge=here+Vector2.FromAngle(i*Mathf.Tau/32)*9;
                return Math.Abs(Land.Height(edge.X,edge.Y)-Ahead(0))<.1f && !Trees.Blocked(edge.X,edge.Y,1f);
            });
            Check(level && beach is >=27 and <=34 && ClearStride(here,here+forward*beach,null,.55f)
                && Enumerable.Range(40,15).All(i=>Ahead(i)<-.5f),
                $"Level camp faces a clear walk of {beach} m to the shoreline");
            bool connected=WildernessReach(out int loads,out int grazers);
            Check(heights.Max()-heights.Min()>2 && connected,
                $"Pack-width paths lead to {grazers} grazers and {loads} heavy loads from the landing");
            Check(spawnSamples.All(p=>Dry(p) && p.DistanceTo(here)>28 && !Trees.Blocked(p.X,p.Y,.53f)) &&
                herd.All(b=>b.State.Trait==null && b.Pos.DistanceTo(here)>12 && Dry(b.Pos) &&
                    !Trees.Blocked(b.Pos.X,b.Pos.Y,DinoRadius)) &&
                herd.Min(b=>b.Pos.DistanceTo(here))<45,"Hunter starts clear of the arrival area and wild grazers have room");
            int Spare(string kind)=>field.Spots.Where(p=>p.Kind==kind).Sum(p=>kind=="timber"?TimberYield(p):CoastKit.Materials[kind].Yield)
                - CoastKit.Plans.Keys.Sum(plan=>PlanFor(plan).Cost.GetValueOrDefault(kind));
            int baseCost=new Site(here,false,Piece.Chest).Cost+new Site(here,false,Piece.Shelter).Cost;
            Check(Xz(Closest("wood")).DistanceTo(here)<CoastKit.Reach && Xz(Closest("stone")).DistanceTo(here)<CoastKit.Reach &&
                Xz(Closest("timber")).DistanceTo(here)<12 && CoastKit.Materials.Keys.All(k=>Spare(k)>=0) &&
                Spare("bloom")>=4 && Spare("timber")>=baseCost+Cargo.Haul &&
                field.Spots.All(p=>Dry(Xz(p))&&Harvestable(p)) && patchArt.All(p=>p.Gatherable),
                "Available materials cover tools, taming, shelter, storage, saddle and a full delivery");
            await Step(6);
            Check(Walker.IsOnFloor() && Health==100 && Hunt.Target!=PlayerId && !Mounted && TameCount==0 &&
                Flat(Walker.Position).DistanceTo(here)<.45f,"Player lands safely before any commands");
            if(trial>=2)continue;
            // Use real look, movement, gather and craft inputs. Nothing is
            // inserted into the bag or into the world by this route.
            async Task Gather(Patch p){
                var at=Xz(p);
                if(Flat(Walker.Position).DistanceTo(at)>3.5f)await Walk(at.MoveToward(here,2f));
                await AimAt(Surface(at,.23f));
                if(plant?.Id!=p.Id)throw new InvalidOperationException($"Cannot aim at {p.Kind} on {seed} from {Walker.Position} toward {at}.");
                if(p.Kind=="timber"){
                    BindSlot(7,"axe");SelectSlot(7);await Step(3);
                    Click();await Step(20);
                }else{Tap(Key.E);await Step(3);}
            }
            await Gather(Closest("wood"));await Gather(Closest("stone"));
            Craft("axe");await Step(3);
            Check(Have("axe")==1 && Known("axe"),"Looking at nearby driftwood and flint, gathering and crafting yields a flint axe");
            await Gather(Closest("timber"));
            Check(Have("timber")==4 && BagWeight<=Cargo.Limit,"Walking to the nearest shore tree yields a portable bundle");
            await Walk(here);
            Craft("hammer");BindSlot(0,"hammer");Tap(Key.Key1);
            Check(Have("hammer")==1 && HeldItem=="hammer" && SlotItem(0)=="hammer",
                "The same handful of wood and flint also makes an equippable hammer");
            var site=Enumerable.Range(0,8).Select(i=>Stock.Snap(here+Vector2.FromAngle(i*Mathf.Tau/8)*4,false,Piece.Chest))
                .First(s=>Stock.Check(s,BuildBudget(me,s))==null);
            Issue(new Operation("place",X:site.Xz.X,Z:site.Xz.Y,Kind:Piece.Chest));await Step(3);
            Check(Have("timber")==0 && Stock.Parts.Count==1 && Stock.Parts[0].Site==site && RecordFormat.Valid(Snapshot(true)),
                "Harvested timber can fund a chest on buildable ground near the actual landing");
        }
        if(samples>=6){
            float Spread(List<Vector2> points)=>points.Max(a=>points.Max(b=>a.DistanceTo(b)));
            Check(Spread(starts)>10 && Spread(herds)>12 && Spread(hunts)>20 && Spread(woods)>12 &&
                relief.Skip(1).All(a=>a.Zip(relief[0],(x,y)=>Math.Abs(x-y)).Average()>.5f),
                "Different seeds move landforms, arrivals, herd, timber and hunting grounds");
        }
        Rebuild(edges[0],true,"Rowan");
        Check(firstWorld!=WorldId && Geography()==firstMap && Stock.Parts.Count==0 && Have("axe")==0,
            "Repeating the seed recreates the landscape and population without sharing progress");
        await Step(3);
        return n;
    }
}
