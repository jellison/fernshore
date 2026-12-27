using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static System.MathF;

public partial class Expedition
{
    // The mountains of a whole land and their borders, on the ground that players get.
    // Piece says which ground hangs together for a dinosaur. Returns how many there are.
    int CheckTops(LandMap map,int[] piece,Action<bool,string> check)
    {
        var mountains=Land.HeightsOf(Land.Home).Mountains;
        // What every fourth metre is, for the borders and for whatever has no top.
        const int mesh=4;
        int side=map.Side/mesh;
        var kind=new Coast.Biome[side*side];
        Parallel.For(0,side,j=>{for(int i=0;i<side;i++)
        {
            int n=j*mesh*map.Side+i*mesh;
            if(map.Real[n]>0){var p=map.At(n);kind[j*side+i]=Land.BiomeAt((int)p.X,(int)p.Y);}
        }});
        int Metre(int n)=>n/side*mesh*map.Side+n%side*mesh;
        bool Is(int n)=>kind[n]==Coast.Biome.Mountains;
        float whole=Math.Max(1,kind.Count(k=>k==Coast.Biome.Mountains));
        if(mountains.Length==0){check(!kind.Contains(Coast.Biome.Mountains),$"A land without a mountain worth the name is all woodland   ·   {Seed}");return 0;}

        // Whoever wades ashore gets to these.
        var shore=new HashSet<int>();
        for(int n=0;n<piece.Length;n++)if(piece[n]!=0 && map.Real[n] is >0 and <.5f)shore.Add(piece[n]);
        var seen=new bool[kind.Length];
        List<int> Around(int from)
        {
            var found=new List<int>{from};
            seen[from]=true;
            for(int n=0;n<found.Count;n++)foreach(int to in new[]{found[n]-1,found[n]+1,found[n]-side,found[n]+side})
                if(to>=0 && to<kind.Length && !seen[to] && Is(to)){seen[to]=true;found.Add(to);}
            return found;
        }
        foreach(var top in mountains)
        {
            int half=(int)(Coast.GreenSide/2);
            float low=1e9f,high=-1e9f,steep=0;
            for(int z=-half;z<=half;z++)for(int x=-half;x<=half;x++)
            {
                int n=map.Near(top.Green+new Vector2(x,z));
                low=Min(low,map.Real[n]);high=Max(high,map.Real[n]);steep=Max(steep,map.Grade(n));
            }
            int at=map.Near(top.Green);
            var spot=top.Green-map.At(0);
            var all=Around((int)(spot.Y/mesh)*side+(int)(spot.X/mesh));
            float peak=all.Max(n=>map.Real[Metre(n)]);
            check(shore.Contains(piece[at]) && high-low<1 && steep<.25f,
                $"A dinosaur gets from the shore to the top at {top.Height:0} m, and 30 by 30 m there differ by {high-low:0.0} m   ·   {Seed}");
            check(top.Height>=Coast.LowestTop && peak<top.Height+8,$"Nothing on that mountain of {all.Count*mesh*mesh/10000} hectares lies more than {peak-top.Height:0} m higher   ·   {Seed}");
        }
        // A bay can cut the foot off a mountain. Nothing else may be left without a top.
        int left=Enumerable.Range(0,kind.Length).Count(n=>Is(n) && !seen[n]);
        check(left<whole*.01f+20,$"{100*left/whole:0.0}% of the mountain land here has no top of its own   ·   {Seed}");

        // Where two biomes meet there is nothing but ordinary ground.
        var border=new List<int>();
        for(int j=1;j<side;j++)for(int i=1;i<side;i++)
        {
            int n=j*side+i;
            if(kind[n]!=0 && (kind[n-1]!=0 && kind[n-1]!=kind[n] || kind[n-side]!=0 && kind[n-side]!=kind[n]))border.Add(n);
        }
        // Every tile is cut from the land by itself. Its edges have to meet those beside it,
        // on the tops and all along the border.
        float gap=0;
        var tiles=mountains.SelectMany(m=>Enumerable.Range(0,9).Select(i=>Coast.TileAt(m.Green)+new Vector2I(i%3-1,i/3-1)))
            .Concat(border.Select(n=>Coast.TileAt(map.At(Metre(n)))).Distinct().Take(60)).Distinct().ToArray();
        Parallel.ForEach(tiles,key=>{
            var here=new Coast.Survey(Land,key);
            var east=new Coast.Survey(Land,key+Vector2I.Right);var south=new Coast.Survey(Land,key+Vector2I.Down);
            float most=0;
            for(int i=0;i<=Coast.Tile;i++)
            {
                int x=(key.X+1)*Coast.Tile,z=(key.Y+1)*Coast.Tile,a=key.X*Coast.Tile+i,b=key.Y*Coast.Tile+i;
                most=Max(most,Max(Abs(here[x,b]-east[x,b]),Abs(here[a,z]-south[a,z])));
            }
            lock(tiles)gap=Max(gap,most);
        });
        check(gap==0,$"{tiles.Length} tiles on the tops and the border meet the next ones to the last bit   ·   {Seed}");
        if(border.Count==0)return mountains.Length;
        // A cliff may follow it for a hundred metres, as it may follow anything, but no wall
        // shuts one biome off from the other.
        var open=border.Where(n=>piece[Metre(n)]!=0).Select(n=>map.At(Metre(n))).ToArray();
        float wall=0,jump=0;
        foreach(int n in border)
        {
            var p=map.At(Metre(n));
            wall=Max(wall,open.Min(q=>q.DistanceTo(p)));
            for(int z=-4;z<4;z++)for(int x=-4;x<4;x++)jump=Max(jump,map.Grade(map.Near(p)+z*map.Side+x));
        }
        // Faces are no steeper here than anywhere.
        float most=0;
        for(int n=0;n<map.Real.Length-map.Side-1;n++)if(map.Real[n]>4 && (n+1)%map.Side!=0)most=Max(most,map.Grade(n));
        check(open.Length>border.Count*.7f && wall<50 && jump<=most,
            $"One can stand on {100*open.Length/border.Count}% of the {border.Count*mesh} m where woodland and mountains meet, never more than {wall:0} m from the rest, and the ground rises by {jump:0.0} m per metre at most   ·   {Seed}");
        return mountains.Length;
    }

    // A player walks up a mountain with ordinary input and a tame behind. The sample does
    // the last cliffs below the top, the whole check the way from the landing.
    async Task CheckAscent(bool sample,Action<bool,string> check)
    {
        // The smallest mountain of these lands, and still 160 m high.
        Rebuild(16,true,"Ledger",weights:Mix(50,50));SetPause(false);
        ClearPopulation();
        foreach(var b in herd.ToArray())RemoveBeast(b);
        foreach(var s in hunters.ToArray())RemoveHunter(s);
        for(int z=-12;z<=12;z++)for(int x=-12;x<=12;x++)regions[new(x,z)]=new RegionState{At=new(x,z)};
        Land.Await(new[]{Land.Landing},0);
        var top=Land.HeightsOf(Land.Home).Mountains.MaxBy(m=>m.Height);
        var all=Land.Bounds(Land.Home);
        const int window=18;
        var map=sample?new WalkMap(Land,Trees,Seed,Coast.TileAt(top.Green)-Vector2I.One*(window/2),window,DinoRadius)
            :new WalkMap(Land,Trees,Seed,Coast.TileAt(all.Position),all.Size.X/Coast.Tile+1,DinoRadius);
        var goal=top.Green;
        var far=map.Around(goal);
        var start=Land.Landing;
        if(sample)
        {
            int low=Enumerable.Range(0,far.Length).Where(n=>far[n]>0 && n%5==0).MinBy(n=>Land.WorldHeight(map.At(n).X,map.At(n).Y,true));
            start=map.At(low);
        }
        var way=map.Down(far,start);
        check(way!=null,$"There is a way for a dinosaur between the trunks and rocks from {(sample?"the foot of the last cliffs":"the landing")} to a top at {top.Height:0} m");
        float length=way.Zip(way.Skip(1),(a,b)=>a.DistanceTo(b)).Sum(),from=Land.WorldHeight(start.X,start.Y,true),gap=0;
        Walker.Position=Arriving(start);Walker.Velocity=Vector3.Zero;StreamWorld(true);
        me.Hp=100;Stamina=1;await Step(3);
        var beside=Enumerable.Range(4,90).Select(i=>start+Vector2.FromAngle(i*2.4f)*(1.6f+i*.09f)).First(q=>map.Open[map.Near(q)] && far[map.Near(q)]>0);
        AddBeast(NewGrazer(beside,0,0,new Random(5)));
        var tame=herd[^1];
        FinishTame(tame,"Contented");
        tame.State.Leader=PlayerId;tame.State.Mood="follow";
        await Step(20);
        string trouble=null;
        // A stretch at a time, because no walk may take longer than two minutes.
        for(int n=0;n<way.Count-1 && trouble==null;n+=500)
        {
            var walk=WalkWay(map,Walker,way.GetRange(n,Math.Min(501,way.Count-n)));
            while(!walk.IsCompleted){await Step();gap=Max(gap,tame.Pos.DistanceTo(Flat(Walker.Position)));}
            trouble=await walk;
        }
        for(int t=0;t<600 && tame.Pos.DistanceTo(Flat(Walker.Position))>5;t++)await Step();
        bool together=tame.Pos.DistanceTo(Flat(Walker.Position))<=5 && Abs(tame.Body.Position.Y-Walker.Position.Y)<2.5f;
        if(trouble!=null || !together)GD.Print($"NOTE  a tame led up a mountain is at {tame.Pos}. {trouble??FollowProblem(tame.State.Id)}");
        check(trouble==null && together && gap<20 && Walker.Position.Y>top.Height-2,
            $"A tame follows a player {length:0} m from {from:0} m up to the top at {Walker.Position.Y:0} m and is never more than {gap:0} m behind");
        RemoveBeast(tame);
    }
}
