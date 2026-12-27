using Godot;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;

public partial class Expedition
{
    static Dictionary<Coast.Biome,int> Mix(int woodland,int mountains)=>
        new(){[Coast.Biome.Woodland]=woodland,[Coast.Biome.Mountains]=mountains};

    // The land of a seed without a world around it. The caller frees it.
    static Coast Charted(int seed,Dictionary<Coast.Biome,int> weights)
    {
        var land=new Coast();
        land.Generate(seed,Coast.Layout.Continent,weights,true);
        return land;
    }
    // At least a twentieth of a continent, or it hardly counts.
    static bool HoldsBoth((int Woods,int Heights) cover)=>Math.Min(cover.Woods,cover.Heights)*20>=cover.Woods+cover.Heights;
    // How many points of the nine continents around the first are woodland and
    // how many are mountains, for each continent on its own. Or of a single one.
    static (int Woods,int Heights)[] LandCover(Coast land,Vector2I? only=null)
    {
        const int step=90,reach=1980;
        var middles=(from j in Enumerable.Range(-2,5) from i in Enumerable.Range(-2,5)
            let key=new Vector2I(i,j)+(only??default)
            select (At:land.Middle(key.X,key.Y),Inner:only!=null?key==only:Math.Abs(i)<2 && Math.Abs(j)<2)).ToArray();
        return middles.Where(m=>m.Inner).Select(m=>
        {
            int woods=0,heights=0;
            for(int z=-reach;z<=reach;z+=step)
            for(int x=-reach;x<=reach;x+=step)
            {
                var p=m.At+new Vector2I(x,z);
                if(x*x+z*z>reach*reach || middles.Any(o=>o.At!=m.At && o.At.DistanceSquaredTo(p)<x*x+z*z))continue;
                var biome=land.BiomeAt(p.X,p.Y);
                if(biome==Coast.Biome.Woodland)woods++;
                else if(biome==Coast.Biome.Mountains)heights++;
            }
            return (woods,heights);
        }).ToArray();
    }
    // The nearest dry mountain within a range of the start, or infinity.
    static float NearestMountain(Coast land,int range)
    {
        float nearest=float.PositiveInfinity;
        var start=(Vector2I)land.Landing;
        for(int z=-range;z<=range;z+=6)
        for(int x=-range;x<=range;x+=6)
            if(x*x+z*z<=range*range && land.BiomeAt(start.X+x,start.Y+z)==Coast.Biome.Mountains)
                nearest=Math.Min(nearest,MathF.Sqrt(x*x+z*z));
        return nearest;
    }

    // Biomes are only settled once the heights of a land are known, which takes a moment
    // each. The lands do not depend on each other.
    static void Chart(IEnumerable<Coast> lands,int reach)=>Parallel.ForEach(
        from land in lands from j in Enumerable.Range(-reach,2*reach+1) from i in Enumerable.Range(-reach,2*reach+1)
            select (land,new Vector2I(i,j)),
        p=>p.land.HeightsOf(p.Item2));

    public async Task<int> CheckBiomes(bool sample=false)
    {
        if(!IsTesting)throw new InvalidOperationException();
        int checks=0;
        void Check(bool ok,string message){Expect(ok,message);checks++;}
        var even=Mix(50,50);

        Check(Biomes.Weights[Coast.Biome.Woodland]==50 && Biomes.Weights[Coast.Biome.Mountains]==50 && Biomes.Weights.Count==2 && Biomes.Valid(Biomes.Weights) &&
            Enum.GetValues<Coast.Biome>().All(Wildlife.Table.ContainsKey),"The table gives woodland and mountains 50 each, and every biome says what lives there");
        Check(Biomes.Valid(Mix(1,7)) && Biomes.Valid(new(){[Coast.Biome.Mountains]=3}) && Biomes.Valid(Mix(int.MaxValue,int.MaxValue)) &&
            !Biomes.Valid(null) && !Biomes.Valid(new()) && !Biomes.Valid(Mix(0,0)) && !Biomes.Valid(Mix(60,-1)) &&
            !Biomes.Valid(new(){[Coast.Biome.Woodland]=50,[Coast.Biome.Ocean]=50}) && !Biomes.Valid(new(){[Coast.Biome.Woodland]=50,[(Coast.Biome)9]=0}),
            "Weights need not add up to 100. Missing, negative, unknown and all-zero ones are refused");

        // Shares, starts and depth over many seeds, from the generator alone.
        var rng=new Random(90210);
        // A sample is enough to notice a mistake. The share of so few seeds is less exact.
        var seeds=new[]{417,-72977,11209,932,8017,0,int.MinValue,int.MaxValue}.Concat(Enumerable.Range(0,sample?28:112).Select(_=>rng.Next(1,1000000000))).ToArray();
        var watch=Stopwatch.StartNew();
        var spread=new List<float>();
        long woods=0,heights=0;
        int continents=0,both=0,homes=0,moved=0,farthest=0,misplaced=0,flips=0;
        float closest=float.PositiveInfinity,steepest=0,widest=0,deepest=0;
        var tops=new List<float>();
        int turned=0,bare=0;
        foreach(int seed in seeds)
        {
            var land=Charted(seed,even);
            Chart(new[]{land},1);
            var cover=LandCover(land);
            for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++)
            {
                var high=land.HeightsOf(new(i,j));
                tops.AddRange(high.Mountains.Select(m=>m.Height));
                turned+=high.Extent.Turned;
                if(high.Mountains.Length==0)bare++;
            }
            int w=cover.Sum(c=>c.Woods),h=cover.Sum(c=>c.Heights);
            woods+=w;heights+=h;spread.Add(h/(float)(w+h));
            continents+=cover.Length;
            both+=cover.Count(HoldsBoth);
            if(HoldsBoth(LandCover(land,land.Home)[0]))homes++;
            var start=(Vector2I)land.Landing;
            if(land.Home!=default){moved++;farthest=Math.Max(farthest,Math.Max(Math.Abs(land.Home.X),Math.Abs(land.Home.Y)));}
            var sea=(Vector2I)(land.Landing+land.Seaward*45);
            if(land.BiomeAt(start.X,start.Y)!=Coast.Biome.Woodland || land.BiomeAt(sea.X,sea.Y)!=Coast.Biome.Ocean ||
                start.DistanceTo(land.Middle(land.Home.X,land.Home.Y))>1980)misplaced++;
            closest=Math.Min(closest,NearestMountain(land,480));
            // Metre by metre along four lines, over land and sea.
            foreach(var way in new[]{Vector2I.Right,Vector2I.Down,Vector2I.One,new Vector2I(1,-1)})
            {
                var p=start-way*1500;
                var kind=land.BiomeAt(p.X,p.Y,out float depth);
                float length=((Vector2)way).Length();
                for(int i=0;i<3000;i++)
                {
                    p+=way;
                    var next=land.BiomeAt(p.X,p.Y,out float now);
                    // A mountain can turn back into woodland on one island and stay on the
                    // next. Somewhere at sea between them the depth then jumps.
                    if(next!=Coast.Biome.Ocean || kind!=Coast.Biome.Ocean)steepest=Math.Max(steepest,Math.Abs(now-depth)/length);
                    deepest=Math.Max(deepest,now);
                    // On a border both sides have to be close to zero.
                    if(next!=kind && next!=Coast.Biome.Ocean && kind!=Coast.Biome.Ocean){flips++;widest=Math.Max(widest,(now+depth)/length);}
                    if(now<0)throw new InvalidOperationException("Negative depth on "+seed);
                    kind=next;depth=now;
                }
            }
            land.Free();
        }
        float share=heights/(float)(woods+heights);
        GD.Print($"BIOMES seeds={seeds.Length} mountains={share:P1} per seed {spread.Min():P0} to {spread.Max():P0} both={both}/{continents} at the start={homes}/{seeds.Length} moved={moved} rings={farthest} nearest={closest:0} slope={steepest:0.000} deepest={deepest:0} in {watch.ElapsedMilliseconds} ms");
        tops.Sort();
        GD.Print($"TOPS mountains={tops.Count} min={tops[0]:0} median={tops[tops.Count/2]:0} max={tops[^1]:0} below 200 m={tops.Count(t=>t<200)} above 400 m={tops.Count(t=>t>400)} lands without={bare}/{seeds.Length*9} parts turned back={turned}");
        Check(tops[0]>=Coast.LowestTop && tops[tops.Count/2] is >250 and <350 && tops[^1]<550,
            $"{tops.Count} mountains on {seeds.Length*9} lands are {tops[0]:0} to {tops[^1]:0} m high, half of them above {tops[tops.Count/2]:0} m. {turned} parts of the map were too small for one and are woodland again");
        Check(share is >.47f and <.53f,$"Mountains cover {share:P1} of the land over {seeds.Length} seeds at even weights");
        Check(spread.Min()>.25f && spread.Max()<.75f,$"Nine continents of one seed already hold {spread.Min():P0} to {spread.Max():P0} mountains");
        Check(both>continents*.9f && homes>=seeds.Length*.9f,$"{both} of {continents} continents hold both biomes, and so do {homes} of {seeds.Length} that worlds start on");
        Check(misplaced==0 && closest>=Coast.WoodsAroundStart,$"Every start lies in woodland by the sea, {closest:0} m or more from a mountain");
        Check(moved<seeds.Length/4 && farthest<=3,$"{moved} of {seeds.Length} worlds start on another continent, at most {farthest} away");
        Check(steepest<=Coast.DepthSlope && steepest>.9f && deepest<=Coast.Deepest,$"Depth changes by at most {steepest:0.00} m per metre and never jumps");
        Check(flips>(sample?50:100) && widest<=Coast.DepthSlope,$"Depth falls to zero on both sides of all {flips} borders crossed");

        // Other weights. One number moves the whole share.
        float Part(int woodland,int mountains)
        {
            int w=0,h=0;
            foreach(int seed in seeds.Take(sample?12:30))
            {
                var land=Charted(seed,Mix(woodland,mountains));
                Chart(new[]{land},1);
                foreach(var c in LandCover(land)){w+=c.Woods;h+=c.Heights;}
                land.Free();
            }
            return h/(float)(w+h);
        }
        float quarter=Part(150,50),most=Part(50,200),none=Part(50,0),all=Part(0,7);
        Check(quarter is >.20f and <.30f && most is >.75f and <.85f,$"Weights of 150 to 50 give {quarter:P0} mountains, and 50 to 200 give {most:P0}");
        Check(none==0 && all==1,"A weight of zero leaves no trace of a biome");
        bool flat=true,first=true;
        foreach(int seed in seeds.Take(sample?6:30))
        foreach(var weights in new[]{Mix(50,0),Mix(0,50)})
        {
            var land=Charted(seed,weights);
            // All round one distant place, because every land has to settle its heights first.
            int x=rng.Next(-60000,60000),z=rng.Next(-60000,60000);
            for(int i=0;i<200;i++){land.BiomeAt(x+rng.Next(-2000,2000),z+rng.Next(-2000,2000),out float depth);flat&=depth==Coast.Deepest;}
            first&=land.Home==default && land.BiomeAt((int)land.Landing.X,(int)land.Landing.Y)==(weights[Coast.Biome.Woodland]>0?Coast.Biome.Woodland:Coast.Biome.Mountains);
            land.Free();
        }
        Check(flat && first,"A world of one biome has the same depth everywhere and starts on the best beach of the first continent");

        // Woodland so rare that the start has to be looked for.
        watch.Restart();
        int found=0,farOff=0;
        foreach(int seed in seeds.Take(20))
        {
            var land=Charted(seed,Mix(1,99));
            if(land.BiomeAt((int)land.Landing.X,(int)land.Landing.Y)==Coast.Biome.Woodland && NearestMountain(land,Coast.WoodsAroundStart)==float.PositiveInfinity)found++;
            farOff=Math.Max(farOff,Math.Max(Math.Abs(land.Home.X),Math.Abs(land.Home.Y)));
            land.Free();
        }
        long each=watch.ElapsedMilliseconds/20;
        Check(found==20 && each<2000,$"With 1% woodland all 20 worlds still start in it, up to {farOff} continents away, {each} ms each");

        // A whole world on each side of the scale, and one that starts elsewhere.
        int wanderer=seeds.First(s=>{var land=Charted(s,even);bool away=land.Home!=default;land.Free();return away;});
        foreach(var (seed,weights,label) in new[]{(11209,Mix(1,0),"all woodland"),(11209,Mix(0,1),"all mountains"),(wanderer,even,"a start on another continent")})
        {
            Rebuild(seed,true,"Range",weights:weights);SetPause(false);await Step(6);
            var saved=RecordFormat.Decode<DiskWorld>(RecordFormat.Encode(DiskImage()));
            bool ready=Walker.IsOnFloor() && Flat(Walker.Position).DistanceTo(Land.Landing)<.5f && WildernessReach(out _) && RecordFormat.Valid(saved.State);
            Rebuild(saved.State);LoadDisk(saved);await Step(2);
            Check(ready && Walker.IsOnFloor() && Biomes.Same(Land.Weights,weights) && Flat(Walker.Position).DistanceTo(Land.Landing)<.5f,$"A world with {label} opens, can be walked, and opens again");
        }

        // The number changes in a later version. Worlds made before keep theirs.
        int[] Map()=>Enumerable.Range(0,6400).Select(i=>(int)Land.BiomeAt((i%80-40)*200,(i/80-40)*200)).ToArray();
        Rebuild(wanderer,true,"Range");
        var before=Map();
        var place=(Land.Landing,Land.Seaward,Land.Home);
        string disk=RecordFormat.Encode(DiskImage());
        string welcome=RecordFormat.Encode(new Packet("welcome",State:Snapshot(viewer:MakeVisitor(RecordFormat.Id()))));
        var table=new Dictionary<Coast.Biome,int>(Biomes.Weights);
        try
        {
            Biomes.Weights[Coast.Biome.Mountains]=450;
            Rebuild(wanderer,true,"Range");
            Check(Land.Weights[Coast.Biome.Mountains]==450 && !Map().SequenceEqual(before),"A new world takes the changed table");
            var old=RecordFormat.Decode<DiskWorld>(disk);
            Rebuild(old.State);LoadDisk(old);
            Check(RecordFormat.Valid(Snapshot(true)) && Biomes.Same(Snapshot(true).Biomes,even) && Map().SequenceEqual(before) && (Land.Landing,Land.Seaward,Land.Home)==place,
                "An older world keeps its weights, its land and its start, and saves them again");
            var guest=RecordFormat.Decode<Packet>(welcome).State;
            Rebuild(guest);
            Check(RecordFormat.Valid(guest) && Map().SequenceEqual(before) && (Land.Landing,Land.Seaward,Land.Home)==place,"A guest builds the land of the host from the welcome, whatever its own table says");
        }
        finally{foreach(var (biome,weight) in table)Biomes.Weights[biome]=weight;}
        bool Throws(CoastState state){try{Rebuild(state);}catch(System.IO.InvalidDataException){return true;}return false;}
        Check(Throws(RecordFormat.Decode<DiskWorld>(disk).State with {Biomes=null}),"A continent without weights is never rebuilt from the table");
        await CheckHighGround(Check);
        return checks;
    }

    // Ground and buildings up to the limit. Nothing a player can do up there may
    // leave a save that is refused.
    async Task CheckHighGround(Action<bool,string> check)
    {
        foreach(bool continent in new[]{true,false})
        {
            Rebuild(417,true,continent?"Range":null);SetPause(false);await Step(4);
            float top=Coast.Ceiling(continent);
            var spot=Flat(Walker.Position)+new Vector2(0,continent?-4:4);
            foreach(var b in herd.ToArray())RemoveBeast(b);
            // A floor lies a little above its ground and a chest a little above that,
            // so here the floor still fits and the chest does not.
            float ground=top-.1f;
            Land.Level(spot,14,ground);Trees.GroundChanged(p=>Flat(p).DistanceTo(spot)<16);
            Walker.Position=Arriving(spot);Walker.Velocity=Vector3.Zero;await Step(20);
            bool stands=Walker.IsOnFloor() && Math.Abs(Walker.Position.Y-ground)<.05f;
            var floor=Stock.Snap(spot+new Vector2(5,0),false,Piece.Floor);
            Stock.Exchange(floor.Cost);
            bool built=Stock.Place(floor)!=null;
            var chest=Stock.Snap(floor.Xz,false,Piece.Chest);
            check(stands && built && RecordFormat.Valid(Snapshot(true)) && Stock.Check(chest,1000)=="Too high to build" && Stock.Place(chest)==null,
                $"Just below {top} m on a {(continent?"continent":"classic coast")} a player stands and builds, and the piece a save would refuse is refused first");
            Walker.Position+=Vector3.Up*6;
            bool aloft=RecordFormat.Valid(Snapshot(true));
            var at=spot+new Vector2(-4,0);
            string Hoe(float h)=>Execute(me,new Operation("level",X:at.X,Z:at.Y,Height:h),out _);
            me.Bag["hoe"]=1;BindSlot(6,"hoe");SelectSlot(6);
            check(aloft && Hoe(top+1)=="Choose a nearer height" && Hoe(top-1)==null && Hoe(top)==null && RecordFormat.Valid(Snapshot(true)) &&
                !Coast.ValidEdits(new(){[0]=top+1},continent) && Coast.ValidEdits(new(){[0]=top},continent),
                $"The hoe works up to {top} m there and no higher");
        }
    }
}
