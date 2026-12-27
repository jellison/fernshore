using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using static System.MathF;

// How much of the land each biome covers. The weights are relative and need not
// add up to 100. They hold over many continents, and a single one can differ.
// A new world copies this table and keeps its copy, so a change here reaches
// new worlds only.
public static class Biomes
{
    public static readonly Dictionary<Coast.Biome,int> Weights=new()
    {
        [Coast.Biome.Woodland]=50,
        [Coast.Biome.Mountains]=50
    };

    // A biome that is not listed has no land. The sea is where the land ends
    // and has no share.
    public static bool Valid(Dictionary<Coast.Biome,int> weights)=>weights!=null &&
        weights.All(w=>w.Key!=Coast.Biome.Ocean && Enum.IsDefined(w.Key) && w.Value>=0) && weights.Values.Any(w=>w>0);

    public static bool Same(Dictionary<Coast.Biome,int> a,Dictionary<Coast.Biome,int> b)=>
        a==b || a!=null && b!=null && a.Count==b.Count && a.All(w=>b.TryGetValue(w.Key,out int other) && other==w.Value);
}

// Biomes lie in cells about 1.8 km apart, with scattered middles and wandering
// borders. A cell knows the seed and the weights and nothing about continents.
public partial class Coast
{
    // Saves name these. The order decides which draw a biome gets, so add new
    // ones at the end.
    public enum Biome { Ocean, Woodland, Mountains }

    internal Dictionary<Biome,int> Weights { get; private set; }
    // Every biome that has land, with the running total of the weights.
    private (Biome Kind,double Until)[] _ladder;

    private const int BiomeSize=1800;
    private const float BiomeScatter=630, Wander=130, WanderSize=900, Ripple=23, RippleSize=260;
    // The search below sees every cell that could bring a border closer than
    // this, so depth stops here. Without another biome it is this everywhere.
    internal const float Deepest=850;
    // The most that depth can change per metre. Half the difference between two
    // distances changes by at most one. The slope of Noise is at most 3, on two
    // axes, so wandering adds up to 3*sqrt(2)*(130/900+23/260), which is .99.
    internal const float DepthSlope=2;

    private void WeighBiomes(Dictionary<Biome,int> weights)
    {
        if(!Biomes.Valid(weights))throw new ArgumentException("Invalid biome weights.",nameof(weights));
        Weights=new(weights);
        double total=0;
        _ladder=Enum.GetValues<Biome>().Where(b=>weights.GetValueOrDefault(b)>0)
            .Select(b=>(b,total+=weights[b])).ToArray();
    }

    // All 24 ways to hand four draws to a block of two by two cells.
    private static readonly int[][] Deals=(
        from a in Enumerable.Range(0,4) from b in Enumerable.Range(0,4) from c in Enumerable.Range(0,4)
        where a!=b && a!=c && b!=c select new[]{a,b,c,6-a-b-c}).ToArray();

    // The four cells of a block draw from the four quarters of the table. Even a
    // few continents then come close to the weights, and neighbors often differ.
    private Biome CellBiome(int i,int j)
    {
        var deal=Deals[(int)((Hash((i>>1)+1291,(j>>1)-733)+1)*12)];
        double draw=(deal[(i&1)+2*(j&1)]+(Hash(i-2203,j+377)+1)*.5)*.25*_ladder[^1].Until;
        foreach(var (kind,until) in _ladder)if(draw<until)return kind;
        return _ladder[^1].Kind;
    }

    // What the land at this place is, or would be if it lies under water.
    // Coordinates are those of the seed, before the start is moved to the origin.
    // Depth is half the difference between the distances to the nearest cell and
    // to the nearest one of another biome, like the channels between continents.
    // This is only a first draft. A mountain that turns out too low becomes woodland,
    // and extent knows on which piece of a land that happened.
    private Biome LandBiome(int x,int z,out float depth)=>LandBiome(x,z,null,0,out depth,out _);
    private Biome LandBiome(int x,int z,Extent extent,int piece,out float depth,out Vector2I cell)
    {
        float fx=Wander*Noise(x/WanderSize+37,z/WanderSize-52)+Ripple*Noise(x/RippleSize-19,z/RippleSize+71);
        float fz=Wander*Noise(x/WanderSize-83,z/WanderSize+24)+Ripple*Noise(x/RippleSize+46,z/RippleSize-95);
        // Whole cells stay integers, so distances are as exact far out as here.
        int i=(int)Math.Floor(x/(double)BiomeSize),j=(int)Math.Floor(z/(double)BiomeSize);
        fx+=x-i*BiomeSize;fz+=z-j*BiomeSize;
        int stepX=(int)Floor(fx/BiomeSize),stepZ=(int)Floor(fz/BiomeSize);
        i+=stepX;j+=stepZ;fx-=stepX*BiomeSize;fz-=stepZ*BiomeSize;
        float nearest=float.PositiveInfinity,other=float.PositiveInfinity;
        var biome=Biome.Ocean;
        cell=default;
        for(int dj=-2;dj<=2;dj++)
        for(int di=-2;di<=2;di++)
        {
            float dx=(di+.5f)*BiomeSize+BiomeScatter*Hash(i+di+4007,j+dj+59)-fx;
            float dz=(dj+.5f)*BiomeSize+BiomeScatter*Hash(i+di-61,j+dj-5003)-fz;
            float d=dx*dx+dz*dz;
            if(d>=other)continue;
            var kind=CellBiome(i+di,j+dj);
            if(extent!=null)kind=extent.Final(piece,new(i+di,j+dj),kind);
            if(d<nearest)
            {
                if(kind!=biome)other=nearest;
                nearest=d;biome=kind;cell=new(i+di,j+dj);
            }
            else if(kind!=biome)other=d;
        }
        depth=Min(Deepest,(Sqrt(other)-Sqrt(nearest))*.5f);
        return biome;
    }

    /// <summary>The biome at a place and how far inside it that is. Depth ignores the
    /// sea, so it runs on without a jump under a shoreline.</summary>
    internal Biome BiomeAt(int x,int z,out float depth)
    {
        bool sea=CoastalField(x,z,out var land)<=0;
        var kind=BiomeOn(land,x,z,out depth);
        return sea?Biome.Ocean:kind;
    }
    internal Biome BiomeAt(int x,int z)=>CoastalField(x,z)<=0?Biome.Ocean:BiomeAt(x,z,out _);
    private bool HasMountains=>Weights.GetValueOrDefault(Biome.Mountains)>0;

    // Mountains have no animals, so a new world starts in woodland with room
    // around it. The points stand close enough together that depth rules out
    // another biome anywhere between them.
    internal const int WoodsAroundStart=300;
    private bool DeepInWoods(Vector2I p)
    {
        const int step=30;
        const float gap=step*.7072f;
        const int count=(int)((WoodsAroundStart+gap)/step)+1;
        for(int j=-count;j<=count;j++)
        for(int i=-count;i<=count;i++)
        {
            if((i*i+j*j)*step*step>(WoodsAroundStart+gap)*(WoodsAroundStart+gap))continue;
            if(LandBiome(p.X+i*step,p.Y+j*step,out float depth)!=Biome.Woodland || depth<gap*DepthSlope)return false;
        }
        return true;
    }
    // A quick look at every cell that can reach the continent around a core.
    private bool WoodsNear(Vector2I core)
    {
        int i=(int)Math.Floor(core.X/(double)BiomeSize),j=(int)Math.Floor(core.Y/(double)BiomeSize);
        for(int dj=-3;dj<=3;dj++)
        for(int di=-3;di<=3;di++)
            if(CellBiome(i+di,j+dj)==Biome.Woodland)return true;
        return false;
    }
}
