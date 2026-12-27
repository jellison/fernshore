using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
using Godot;

// One square of the population grid. Arithmetic floor keeps squares aligned
// west and north of the origin.
public readonly record struct Cell(int X,int Z) {
    [JsonIgnore] public Vector2 Corner=>new(X*Wildlife.Region,Z*Wildlife.Region);
    public static Cell At(Vector2 p)=>new(Mathf.FloorToInt(p.X/Wildlife.Region),Mathf.FloorToInt(p.Y/Wildlife.Region));
    public float Distance(Vector2 p)=>p.DistanceTo(p.Clamp(Corner,Corner+Vector2.One*Wildlife.Region));
    [JsonIgnore] public bool Valid=>Math.Abs(X)<=Coast.CoordinateLimit/Wildlife.Region+1 && Math.Abs(Z)<=Coast.CoordinateLimit/Wildlife.Region+1;
}

// A discovered region. Capacity is fixed when a region is first populated.
// The turn counter means that reloading cannot reroll a pending spawn.
public sealed class RegionState {
    public Cell At {get;set;}
    public int Capacity {get;set;}
    public bool Filling {get;set;}
    public double Next {get;set;}
    public int Turn {get;set;}
    [JsonIgnore] public int Threshold=>Wildlife.Threshold(Capacity);
    public bool Valid()=>At.Valid && Capacity is >=0 and <=1000 && double.IsFinite(Next) && Next>=0 && Turn>=0;
}

// Tuning for every wild animal. A new species or biome starts with a row here.
// How much land a biome covers is in Biomes.cs.
public static class Wildlife {
    public const int Region=512;
    // One loop per minute of play while a region is refilling.
    public const double Interval=60;
    // A region with no water holds one of these. Each is equally likely.
    public static readonly int[] Capacities={30,60,90};
    public static int Threshold(int capacity)=>(int)MathF.Round(capacity*2/3f);

    public enum Species { Parasaur, Utahraptor }
    // Chance is per loop and independent of every other row. Cover is negative
    // for animals that gather in the open and positive for dense forest.
    public sealed record Spawn(Species Kind,float Chance,int Least,int Most,float Cover);
    internal static readonly Dictionary<Coast.Biome,Spawn[]> Table=new() {
        [Coast.Biome.Ocean]=Array.Empty<Spawn>(),
        [Coast.Biome.Woodland]=new[] {
            new Spawn(Species.Parasaur,.04f,3,5,-1f),
            new Spawn(Species.Utahraptor,.02f,1,1,.5f)
        },
        // Nothing lives up there yet.
        [Coast.Biome.Mountains]=Array.Empty<Spawn>()
    };

    // Check every candidate in a fresh random order until one hits. A miss on
    // all of them is a normal result. The next loop tries again.
    public static Spawn Roll(IEnumerable<Spawn> candidates,Random rng){
        var order=candidates.ToArray();
        rng.Shuffle(order);
        foreach(var row in order)if(rng.NextSingle()<row.Chance)return row;
        return null;
    }

    // Sequential seeds give related first values from System.Random.
    // Scramble them so neighbouring regions and turns are independent.
    public static Random Dice(int seed,Cell at,int turn){
        ulong n=(uint)seed;
        foreach(int part in new[]{at.X,at.Z,turn}){
            n=(n^(uint)part)+0x9E3779B97F4A7C15;
            n=(n^(n>>30))*0xBF58476D1CE4E5B9;
            n=(n^(n>>27))*0x94D049BB133111EB;
            n^=n>>31;
        }
        return new Random((int)(n>>32));
    }
}
