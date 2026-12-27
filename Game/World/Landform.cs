using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using static System.MathF;

// What is worked out for one land before anybody can stand on it. Every stage is
// finished before the next one reads it, and none of them changes afterwards.
// 1. Heights. How high every corner of the lattice stands, which land is mountain
//    after all, and the level green on each mountain top.
// 2. Ledges. The bare ground, metre by metre, and which parts of it hang together.
// 3. Landform. The ramps that join them.
// All of it follows from the seed alone, so it never matters who asks first.
public partial class Coast
{
    // The land a point lies on, by row and column, or null at sea. Channels keep the
    // lands apart, so whoever plans one never needs to know about another.
    internal Vector2I? LandAt(int x,int z)=>CoastalField(x,z,out var land)>0?land:null;
    // Nothing of a land lies outside this.
    internal Rect2I Bounds(Vector2I land)=>
        new(Middle(land.X,land.Y)-new Vector2I(Farthest,Farthest),new(2*Farthest,2*Farthest));

    /// <summary>One land as it is walked on: how high it stands and where its ramps are.</summary>
    internal sealed class Landform
    {
        internal readonly Heights Heights;
        internal readonly Ramp[] Ramps;
        internal readonly Area[] Areas;
        readonly Dictionary<Vector2I,ShelfPiece[]> _shelves;

        public Landform(Coast coast,Vector2I land,Heights heights,bool quiet,CancellationToken left)
        {
            Heights=heights;
            int processors=System.Environment.ProcessorCount;
            var workers=new ParallelOptions{CancellationToken=left,TaskScheduler=Crew.Far,MaxDegreeOfParallelism=Math.Max(1,quiet?processors/2:processors-1)};
            using var maps=new Maps();
            var ground=new Ledges(coast,land,heights,workers,maps);
            var plan=new Plan(coast,ground,new Cliffs(coast,ground,maps),workers,maps);
            Ramps=plan.Ramps;Areas=plan.Areas;
            var missed=Areas.Where(a=>!a.Reached && a.Size>=SmallestArea).Select(a=>a.Size).ToArray();
            if(missed.Length>0)GD.PushWarning($"No ramp reaches {missed.Length} areas of the land {land} of seed {coast._seed}, the largest {missed.Max():0} m²");
            _shelves=plan.Pieces.SelectMany(piece=>piece.Tiles().Select(tile=>(tile,piece)))
                .GroupBy(p=>p.tile,p=>p.piece).ToDictionary(g=>g.Key,g=>g.ToArray());
        }
        // The ramps that change the ground at a point.
        internal ReadOnlySpan<ShelfPiece> ShelvesAt(int x,int z)=>
            _shelves.TryGetValue(SampleTile(x,z),out var here)?here:default(ReadOnlySpan<ShelfPiece>);
    }

    // A corner of the lattice, or what the coast does there.
    // Sheer is one beside a mountain that rises from low ground at once, and zero elsewhere.
    internal readonly record struct Corner(float Height,float Climb,float Stretch,float Sheer);
    private readonly record struct Coastal(float X,float Z,float Inland,float Climb);
    // The middle of a saddle in lattice units from the low corner of a cell, its
    // height, and the face it lies on.
    internal readonly record struct Saddle(int Face,float Level,float X,float Z);
    internal sealed record Cell(Corner A,Corner B,Corner C,Corner D,Saddle[] Passes); // corners 00 10 01 11
}
