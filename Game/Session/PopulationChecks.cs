using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class Expedition {
    // Wild populations from the odds in the table to a saved, half-empty region.
    public async Task<int> CheckPopulation(){
        if(!IsTesting)throw new InvalidOperationException();
        int n=0;
        void Check(bool ok,string title){Expect(ok,title);n++;}
        IEnumerable<(string Id,Vector2 At,Cell? Region)> Wild()=>
            RecordHerd().Where(a=>a.Trait==null).Select(a=>(a.Id,Flat(a.Pos.Vec()),a.Region))
                .Concat(RecordHunters().Select(h=>(h.Id,Flat(h.Pos.Vec()),h.Region)));
        void MoveTo(Vector2 p){
            Walker.Position=Surface(p,.04f);Walker.Velocity=Vector3.Zero;StreamWorld(true);
        }
        // Skip only the clock. The loop, its odds and the placement are real.
        void Minutes(int count){
            for(int i=0;i<count;i++){Seconds+=60;TickPopulations();}
        }
        DiskWorld Copy()=>RecordFormat.Decode<DiskWorld>(RecordFormat.Encode(DiskImage()));

        var woods=Wildlife.Table[Coast.Biome.Woodland];
        Check(woods.Length==2 && woods.Single(s=>s.Kind==Wildlife.Species.Parasaur) is {Chance:.04f,Least:3,Most:5} &&
            woods.Single(s=>s.Kind==Wildlife.Species.Utahraptor) is {Chance:.02f,Least:1,Most:1} &&
            Wildlife.Table[Coast.Biome.Ocean].Length==0,"Woodland lists 4% Parasaur groups of 3 to 5 and 2% lone Utahraptors");
        Check(Wildlife.Capacities.SequenceEqual(new[]{5,10,15}) &&
            Wildlife.Capacities.Select(Wildlife.Threshold).SequenceEqual(new[]{3,7,10}),
            "Quiet, normal and busy regions refill below 3, 7 and 10 animals");
        const int rolls=200000;
        int grazers=0,raptors=0;
        for(int i=0;i<rolls;i++){
            var hit=Wildlife.Roll(woods,Wildlife.Dice(11209,new(i%400,i/400),1));
            if(hit?.Kind==Wildlife.Species.Parasaur)grazers++;
            else if(hit!=null)raptors++;
        }
        GD.Print($"ODDS parasaur={100f*grazers/rolls:F2}% utahraptor={100f*raptors/rolls:F2}% nothing={100f*(rolls-grazers-raptors)/rolls:F2}%");
        // Order is random, so each row loses half of the overlap to the other.
        Check(Math.Abs(grazers/(float)rolls-.0396f)<.002f && Math.Abs(raptors/(float)rolls-.0196f)<.0015f,
            "Rolls are independent and most loops spawn nothing");
        Check(Cell.At(new(-1,-513))==new Cell(-1,-2) && Cell.At(new(511,512))==new Cell(0,1) &&
            new Cell(-1,0).Distance(new(10,10))==10,"Regions tile the map west and north of the origin");

        // Fill several regions as a traveler would, then audit every one.
        Rebuild(11209,true,"Wildlife");SetPause(false);await Step(4);
        var start=Flat(Walker.Position);
        var watch=System.Diagnostics.Stopwatch.StartNew();
        double slowest=0;
        for(int i=0;i<24;i++){
            var p=start+new Vector2(-1800+i%6*512,-1024+i/6*512);
            double before=watch.Elapsed.TotalMilliseconds;
            Walker.Position=Surface(p,.04f);UpdateWildlife(true);
            slowest=Math.Max(slowest,watch.Elapsed.TotalMilliseconds-before);
        }
        GD.Print($"SURVEY {regions.Count} regions, {Wild().Count()} animals, slowest arrival {slowest:F0} ms");
        var counts=Census();
        foreach(var r in regions.Values)GD.Print($"  {r.At.X,3},{r.At.Z,3} {counts.GetValueOrDefault(r.At)}/{r.Capacity} after {r.Turn} loops");
        Check(regions.Values.All(r=>counts.GetValueOrDefault(r.At)<=r.Capacity) && regions.Values.Any(r=>r.Capacity==0) &&
            regions.Values.Count(r=>r.Capacity>=5)>=10 && regions.Values.Select(r=>r.Capacity).Distinct().Count()>=3,
            "No region holds more than its capacity and open sea holds nothing");
        Check(regions.Values.Count(r=>r.Filling)<=regions.Count/10 && regions.Values.All(r=>!r.Filling || counts.GetValueOrDefault(r.At)<r.Capacity),
            "Nearly every region is full on the first visit");
        Check(RecordHunters().Count>1 && RecordHerd().Length>RecordHunters().Count,"The survey found several hunters among more grazers");
        Check(Wild().All(a=>a.Region is {} cell && cell.Distance(a.At)<16 && Dry(a.At)),
            "Every animal starts on dry ground in the region that counts it");
        Check(RecordFormat.Valid(Snapshot(true)) && RecordHerd().Select(a=>a.Name).Distinct().Count()>=Math.Min(40,RecordHerd().Length),
            "The population makes a valid save and shares few names");

        // Distant wildlife has no body. Walking up wakes the same individuals.
        MoveTo(start);await Step(20);
        var group=dormantHerd.Where(a=>a.Region is {} c && dormantHerd.Count(b=>b.Region==c)>=3)
            .MinBy(a=>Flat(a.Pos.Vec()).DistanceTo(start));
        var den=Flat(group.Pos.Vec());
        string id=group.Id;
        var all=Wild().Select(a=>a.Id).Order().ToArray();
        Check(herd.All(b=>b.Pos.DistanceTo(Flat(Walker.Position))<=SleepRange) && !herd.Exists(b=>b.State.Id==id),
            "Only wildlife near a player has a body");
        MoveTo(den+Vector2.Right*20);await Step(30);
        var woken=herd.Find(b=>b.State.Id==id);
        Check(woken!=null && woken.Body.IsOnFloor() && woken.Pos.DistanceTo(den)<12 && !Trees.Blocked(woken.Pos.X,woken.Pos.Y,.6f),
            "Walking up to a region finds that animal standing on real ground");
        // It roams from its present position and still counts for its own region.
        var home=woken.State.Region;
        var stray=Enumerable.Range(1,400).Select(i=>den+Vector2.FromAngle(i*2.4f)*(20+i*.2f)).First(p=>SpawnGround(p) && ClearFootprint(p,null,.9f));
        woken.Body.Position=Surface(stray,.04f);woken.State.Pos=new Point(woken.Body.Position);
        MoveTo(start);await Step(10);
        var asleep=dormantHerd.Find(a=>a.Id==id);
        Check(asleep!=null && Flat(asleep.Pos.Vec()).DistanceTo(stray)<1.5f && asleep.Region==home &&
            Wild().Select(a=>a.Id).Order().SequenceEqual(all),"Leaving freezes it where it stood and loses nobody");
        var still=asleep.Pos;
        await Step(120);
        Check(asleep.Pos==still,"Wildlife holds still while every player is away");

        // Healthy regions do not refill. Nothing regrows on a second visit.
        var turns=regions.Values.ToDictionary(r=>r.At,r=>r.Turn);
        foreach(var r in regions.Values)r.Filling=false;
        var full=regions.Values.First(r=>r.Capacity>=10 && Census().GetValueOrDefault(r.At)==r.Capacity &&
            dormantHerd.Count(a=>a.Region==r.At)>r.Capacity-r.Threshold && SpawnSites(r.At).Count>6);
        void Remove(int count){
            for(int i=0;i<count;i++)dormantHerd.Remove(dormantHerd.First(a=>a.Region==full.At));
        }
        Remove(full.Capacity-full.Threshold);
        Minutes(300);
        Check(regions.Values.All(r=>r.Turn==turns[r.At]) && Census()[full.At]==full.Threshold,
            "A region at its threshold is healthy and stays quiet for five hours");
        Remove(1);
        Seconds+=2;TickPopulations();
        Check(full.Filling && full.Turn==turns[full.At],"One below the threshold starts the timer without spawning at once");
        Seconds+=57;TickPopulations();
        Check(full.Turn==turns[full.At],"No roll before a full minute");
        Seconds+=2;TickPopulations();Seconds+=20;TickPopulations();
        Check(full.Turn==turns[full.At]+1,"Exactly one loop runs per minute");

        // A reload continues the same sequence. It cannot fish for a raptor.
        var saved=Copy();
        string Outcome(){
            int spawned=Census()[full.At],minutes=0;
            while(Census()[full.At]==spawned && minutes<600){Minutes(1);minutes++;}
            var added=Wild().Where(a=>a.Region==full.At && !saved.State.Frame.Herd.Any(b=>b.Id==a.Id) &&
                !saved.State.Frame.Danger.Hunters.Any(b=>b.Id==a.Id)).OrderBy(a=>a.At.X).Select(a=>a.At).ToArray();
            return minutes+" "+string.Join(' ',added);
        }
        string first=Outcome();
        Rebuild(saved.State);LoadDisk(saved);SetPause(false);full=regions[full.At];
        Check(first==Outcome(),"Reloading repeats the pending spawn: "+first.Split(' ')[0]+" minutes");
        int guard=0;
        while(full.Filling && guard++<2000)Minutes(1);
        Check(!full.Filling && Census()[full.At]==full.Capacity,$"The region refills to {full.Capacity} and stops after about {guard} more minutes");
        int done=full.Turn;
        Minutes(60);
        Check(full.Turn==done,"A full region stops rolling");

        // Taming is the ordinary way for an animal to leave its region.
        var tame=dormantHerd.First(a=>a.Region==full.At);
        int wild=Census()[full.At];
        tame.Trait="Contented";tame.Mood="follow";
        dormantHerd.Remove(tame);AddBeast(tame);
        Check(Census()[full.At]==wild-1,"A tamed animal leaves the wild count");
        MoveTo(start);await Step(8);
        Check(herd.Exists(b=>b.State.Id==tame.Id),"A tame left behind keeps its body");

        // New arrivals keep away from people and buildings.
        var sites=SpawnSites(full.At);
        MoveTo(sites[0].At);
        var lodge=sites.First(s=>s.At.DistanceTo(sites[0].At)>SpawnGap+30).At;
        for(int i=0;i<12;i++)LoadGround(Coast.TileAt(lodge)+new Vector2I(i%4-1,i/4-1));
        ShapeLand(new(lodge.X,lodge.Y,Land.Height(lodge.X,lodge.Y)));
        var hut=Enumerable.Range(0,400).Select(i=>Stock.Snap(lodge+Vector2.FromAngle(i*2.4f)*(.7f*MathF.Sqrt(i)),false,Piece.Chest))
            .First(s=>Stock.Check(s,1000)==null);
        Stock.Exchange(hut.Cost);
        Check(Stock.Place(hut)!=null,"A camp stands in a gathering place");
        dormantHerd.RemoveAll(a=>a.Region==full.At);dormantHunters.RemoveAll(h=>h.Region==full.At);
        foreach(var b in herd.Where(b=>b.State.Trait==null).ToArray())RemoveBeast(b);
        foreach(var s in hunters.ToArray())RemoveHunter(s);
        var known=Wild().Select(a=>a.Id).ToHashSet();
        guard=0;
        do{Minutes(1);}while(full.Filling && guard++<3000);
        var fresh=Wild().Where(a=>!known.Contains(a.Id) && a.Region==full.At).ToArray();
        Check(fresh.Length>=full.Capacity-3 && fresh.All(a=>a.At.DistanceTo(Flat(Walker.Position))>=SpawnGap && a.At.DistanceTo(hut.Xz)>=BuildingGap),
            $"All {fresh.Length} new arrivals spawn at least 120 m from the player and 40 m from a building");

        // Two hunters at once act independently.
        Rebuild(11209,true,"Pair");StageWildlife();SetPause(false);await Step(4);
        var here=Flat(Walker.Position);
        foreach(var b in herd)b.Body.Position=Surface(here+new Vector2(60,60)+Vector2.One*b.State.Pattern*4,.04f);
        AddHunter(new HunterState{Pos=new Point(Surface(here+new Vector2(14,10),.04f)),Salt=99});
        hunters[0].Body.Position=Surface(here+new Vector2(-14,8),.04f);
        foreach(var s in hunters)State(s,"distracted",30);
        await Step(2);
        Tap(Key.Z);await Step(2);
        Check(hunters.Count==2 && hunters.All(s=>s.State.Mode=="chase" && s.State.Target==PlayerId),"A whistle draws every hunter in earshot");
        State(hunters[1],"windup",Windup);
        Check(hunters[0].State.Mode=="chase" && Threat==hunters.MinBy(s=>s.Pos.DistanceTo(Flat(Walker.Position))).State,
            "Each hunter keeps its own mode and the panel follows the nearest one");
        for(int i=0;i<900 && me.Deaths==0;i++)await Step();
        Check(me.Deaths==1 && hunters.All(s=>s.State.Target!=PlayerId),"Both hunters let go when the player falls");
        Check(hunters[0].Pos.DistanceTo(hunters[1].Pos)>.9f && RecordFormat.Valid(Snapshot(true)),"Hunters do not stand inside one another");

        // A tame left out of view is safe, even with a hunter beside it.
        Rebuild(11209,true,"Outpost");StageWildlife();SetPause(false);await Step(4);
        here=Flat(Walker.Position);
        var outpost=Enumerable.Range(0,64).Select(i=>here+Vector2.FromAngle(i*Mathf.Tau/64)*125)
            .First(p=>{for(int i=0;i<9;i++)LoadGround(Coast.TileAt(p)+new Vector2I(i%3-1,i/3-1));
                return ClearFootprint(p,null,1.1f) && ClearFootprint(p+new Vector2(0,7),null,1.1f) && SpawnGround(p) && SpawnGround(p+new Vector2(0,7));});
        var parked=herd[0];
        parked.Body.Position=Surface(outpost,.04f);parked.State.Pos=new Point(parked.Body.Position);
        parked.State.Trait="Contented";parked.State.Mood="wait";
        parked.State.Trust=3;parked.State.Bonus=new[]{2,2,2};
        hunter.Position=Surface(outpost+new Vector2(0,7),.04f);
        Hunt.Pos=new Point(hunter.Position);Hunt.Angle=0;State("patrol");
        await Step(240);
        Check(Hunt.Mode=="patrol" && Hunt.Target==null && !Danger.Wounds.ContainsKey(parked.State.Id) && hunters.Count==1,
            "A tame parked out of view is safe from a hunter seven metres away");
        // The host tells each guest about every tame but only nearby wildlife.
        var visitor=MakeVisitor(RecordFormat.Id());
        visitor.Body.Position=Surface(here,.04f);
        AddBeast(NewGrazer(here+Vector2.Right*400,1,0,new Random(1)));
        Check(RecordHerd(visitor).Length==herd.Count-1 && RecordHerd(visitor).Any(a=>a.Id==parked.State.Id) &&
            RecordFormat.Valid(CaptureFrame(viewer:visitor),true,true) && Snapshot(viewer:visitor).Regions==null,
            "A guest hears about all tames and only the wildlife around them");
        return n;
    }
}
