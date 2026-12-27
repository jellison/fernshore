using Godot;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

// Which lands are ready to be walked on. Planning one takes a second or more, so
// everyone who will need a land says so early with Prepare and stays off it until
// Ready says yes. A natural height is never wrong. Whoever asks for one too soon has
// to wait for the plan, and that is counted, because it stops the game.
public partial class Coast
{
    // One plan at a time, or several would share the processors and all come late.
    private static readonly TaskScheduler Turns=new ConcurrentExclusiveSchedulerPair().ExclusiveScheduler;
    private readonly ConcurrentDictionary<Vector2I,Lazy<Heights>> _heights=new();
    private readonly ConcurrentDictionary<Vector2I,Lazy<Task<Landform>>> _plans=new();
    private readonly CancellationTokenSource _left=new();
    private static int _waits;
    /// <summary>How often a query had to wait for a land that was not ready, in any world so far.</summary>
    internal static int Waits=>_waits;

    // The last few lands of any world. Leaving a world and coming back, or visiting a
    // friend and returning, then takes no planning. What a land looks like depends on
    // nothing but its key.
    private const int Kept=8;
    private static readonly List<(string Key,Landform Land)> _recentLands=new();

    /// <summary>Starts work on the lands near a point. Asking again costs nothing.</summary>
    internal void Prepare(Vector2 p,float reach=0)
    {
        if(!Continental)return;
        Maps.Tidy();
        foreach(var land in LandsNear(p,reach))PlanOf(land,true);
    }

    /// <summary>Whether the ground this close to a point can be asked for without waiting.</summary>
    internal bool Ready(Vector2 p,float reach=0)
    {
        if(!Continental)return true;
        foreach(var land in LandsNear(p,reach))
        {
            if(!_plans.TryGetValue(land,out var plan) || !plan.Value.IsCompleted)return false;
            // A plan that failed must be heard of, or everything there would wait for ever.
            plan.Value.GetAwaiter().GetResult();
        }
        return true;
    }

    /// <summary>
    /// Prepares the lands near all these points and stays until they are ready. Only for
    /// moments when nobody is playing yet, such as opening a world.
    /// </summary>
    internal void Await(IEnumerable<Vector2> spots,float reach=0)
    {
        if(!Continental)return;
        using var rush=Crew.Rush();
        var plans=spots.SelectMany(p=>LandsNear(p,reach)).Distinct().Select(land=>PlanOf(land,false)).ToArray();
        foreach(var plan in plans)plan.GetAwaiter().GetResult();
    }

    // Every land that could come this close to a point. A core lies at most 1,040 m from
    // its place in the staggered rows.
    private IEnumerable<Vector2I> LandsNear(Vector2 p,float reach)
    {
        float far=reach+Farthest,x=p.X+_origin.X,z=p.Y+_origin.Y;
        for(int j=(int)MathF.Ceiling((z-far-1040)/Region);j<=(z+far+1040)/Region;j++)
        for(int i=(int)MathF.Ceiling((x-far-1040-RowShift(j))/Region);i<=(x+far+1040-RowShift(j))/Region;i++)
            if(((Vector2)Core(i,j)).DistanceSquaredTo(new(x,z))<far*far)yield return new(i,j);
    }

    // Both are asked for every single height. Look before making anything for the garbage
    // collector to clean up.
    internal Heights HeightsOf(Vector2I land)=>_heights.TryGetValue(land,out var made)?made.Value:
        _heights.GetOrAdd(land,key=>new(()=>new Heights(this,key))).Value;
    // Quiet work leaves processors to the game that goes on meanwhile.
    private Task<Landform> PlanOf(Vector2I land,bool quiet)=>_plans.TryGetValue(land,out var made)?made.Value:NewPlan(land,quiet);
    private Task<Landform> NewPlan(Vector2I land,bool quiet)=>_plans.GetOrAdd(land,key=>new(()=>{
        string name=NameOf(key);
        lock(_recentLands)
        {
            int n=_recentLands.FindIndex(r=>r.Key==name);
            if(n>=0)
            {
                var known=_recentLands[n].Land;
                _heights.TryAdd(key,new(known.Heights));
                return Task.FromResult(known);
            }
        }
        return Task.Factory.StartNew(()=>{
            if(quiet)Thread.CurrentThread.Priority=ThreadPriority.BelowNormal;
            var made=new Landform(this,key,HeightsOf(key),quiet,_left.Token);
            lock(_recentLands)
            {
                if(_recentLands.Count==Kept)_recentLands.RemoveAt(0);
                _recentLands.Add((name,made));
            }
            return made;
        },_left.Token,TaskCreationOptions.None,Turns);
    })).Value;
    private string NameOf(Vector2I land)=>
        $"{_seed} {land} {_origin} {string.Join(" ",Weights.OrderBy(w=>w.Key).Select(w=>$"{w.Key}={w.Value}"))}";

    internal Landform LandformOf(Vector2I land)
    {
        var plan=PlanOf(land,false);
        if(!plan.IsCompleted)
        {
            Interlocked.Increment(ref _waits);
            GD.PushWarning($"Waited for the land {land} of seed {_seed}");
        }
        return plan.GetAwaiter().GetResult();
    }

    // The ground as it looks from afar, without its ramps. Every land can say this
    // within moments, so it needs no plan.
    internal float DistantHeight(int x,int z)
    {
        float inland=CoastalField(x,z,out var land);
        return BareLand(x,z,inland,inland>Shore?HeightsOf(land):null,out _);
    }

    // Another world does not need the lands of this one.
    public override void _ExitTree()=>_left.Cancel();
}
