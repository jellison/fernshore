using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class Expedition
{
    const int ViewRadius=4;
    readonly List<(Vector2I Center,int Radius)> _observers=new();
    readonly List<(Vector2I Center,int Radius)> _previous=new();
    readonly Queue<Vector2I> _pending=new();
    // Without a screen nobody sees the distance. Checks that are about it ask for it.
    internal static bool Watched=DisplayServer.GetName()!="headless";
    Vector3 _far=Vector3.Inf;
    // Whether some of the view lies on a land that is not ready.
    bool _unready;

    void StartStreaming(bool restoring)
    {
        _previous.Clear();
        _pending.Clear();
        _forage.Clear();
        settled.Clear();heldStrokes.Clear();arriving.Clear();loading.Clear();
        _unready=false;_far=Vector3.Inf;
        if(!Land.Continental)return;

        var env=(Godot.Environment)GetNode<WorldEnvironment>("SeaHaze").Environment.Duplicate();
        env.Sky=(Sky)env.Sky.Duplicate();
        var sky=(ShaderMaterial)env.Sky.SkyMaterial.Duplicate();
        sky.SetShaderParameter("open_sea",true);
        env.Sky.SkyMaterial=sky;
        Haze.Fill(env);
        Camera.Environment=env;
        Camera.Far=Haze.View;
        if(!Dedicated && Watched)Land.StartFar(Trees);

        // Saved positions may be on another continent. Restore edits into
        // the empty stream first and go straight to the live actors there.
        if(restoring)return;
        // The starter supplies are chosen in this area.
        // They need the real trunk footprints before OpenHabitat runs.
        var opening=new HashSet<Vector2I>();
        for(int z=-4;z<4;z++)
        for(int x=-4;x<4;x++)opening.Add(new(x,z));
        Trees.Foresee(opening,Seed,Land,!Dedicated);
        foreach(var key in opening)LoadGround(key);
    }

    void LoadGround(Vector2I key)
    {
        if(!Land.LoadTile(key,!Dedicated))return;
        Trees.Grow(key,Seed,Land,Stock.Parts,!Dedicated);
        // Supply candidates use the original forest even after a tree is cut.
        GrowForage(key);
        Trees.RestoreCuts(key,field?.Cuts);
        footing?.Forget(key);
    }

    void PrimeGround(Vector2 p)
    {
        if(!Land.Continental)return;
        var center=Coast.TileAt(p);
        // Joining or respawning may happen between two physics ticks.
        _previous.Clear();
        for(int z=-1;z<=1;z++)
        for(int x=-1;x<=1;x++)LoadGround(center+new Vector2I(x,z));
    }

    // Authority keeps collision around *every* actor with a body, including a
    // tame left behind. Distant wildlife has none and needs no ground.
    // Guests only need the view around their own character.
    void StreamWorld(bool immediate=false)
    {
        ApplyStrokes();
        UpdateWildlife(immediate);
        _observers.Clear();
        foreach(var player in players.Values)
            if(!IsGuest || player==me)
                _observers.Add((Coast.TileAt(Flat(player.Body.Position)),player==me?ViewRadius:2));
        if(!IsGuest)
        {
            foreach(var animal in herd)
                if(!Dead(animal.State.Id))_observers.Add((Coast.TileAt(animal.Pos),1));
            foreach(var s in hunters)_observers.Add((Coast.TileAt(s.Pos),1));
        }
        // Do not show a partial view after a respawn or an abrupt relocation.
        if(!Dedicated && (_previous.Count==0 || _previous[0].Center.DistanceSquaredTo(_observers[0].Center)>4))
            immediate=true;
        if(!_observers.SequenceEqual(_previous) || _unready && Engine.GetPhysicsFrames()%10==0)
        {
            PrepareLands();
            _unready=false;
            _previous.Clear();
            _previous.AddRange(_observers);
            var wanted=new Dictionary<Vector2I,int>();
            var retain=new HashSet<Vector2I>();
            foreach(var (center,radius) in _observers)
            {
                // Retain one extra ring for quick reversals near a boundary.
                for(int z=-radius-1;z<=radius+1;z++)
                for(int x=-radius-1;x<=radius+1;x++)
                {
                    var key=center+new Vector2I(x,z);
                    retain.Add(key);
                    int distance=Math.Max(Math.Abs(x),Math.Abs(z));
                    if(distance<=radius)wanted[key]=Math.Min(distance,wanted.GetValueOrDefault(key,int.MaxValue));
                }
            }
            // A tile looks a few metres past its border.
            foreach(var key in retain.ToArray())
            {
                if(Land.Ready((Vector2)key*Coast.Tile+Vector2.One*(Coast.Tile/2),Coast.Tile))continue;
                retain.Remove(key);
                _unready|=wanted.Remove(key);
            }
            _pending.Clear();
            foreach(var key in Land.Loaded.ToArray())
            {
                wanted.Remove(key);
                if(retain.Contains(key))continue;
                UnloadForage(key);
                Trees.Unload(key);
                Land.UnloadTile(key);
                footing.Forget(key);
            }
            Trees.Foresee(retain,Seed,Land,!Dedicated);
            foreach(var (key,distance) in wanted.OrderBy(pair=>pair.Value))
            {
                if(distance==0)LoadGround(key);
                else _pending.Enqueue(key);
            }
        }
        // Ordinary travel spreads the leading edge over successive ticks.
        // A load or reconnect fills the view before control is handed back.
        bool busy=!immediate && _pending.Count>0;
        if(immediate)while(_pending.TryDequeue(out var next))LoadGround(next);
        else if(NextTile(out var next))LoadGround(next);
        if(Dedicated)return;
        var eye=Walker.Position;
        Haze.Rise(Camera.Environment,eye.Y);
        Land.Far?.Update(Flat(eye),immediate && !(eye.DistanceTo(_far)<Coast.Tile*8),busy);
        _far=eye;
    }

    // The next tile to load. One that is still being worked out would stop the game until it
    // is done, so another one goes first. Nobody can reach the outer tiles for a while, and
    // the distance shows them. The inner ones cannot wait. If no tile is ready, the game waits
    // for one after a few ticks, or the edge would fall behind on a slow machine.
    const int Outer=3,Latest=3;
    int _passed;
    bool NextTile(out Vector2I next)
    {
        for(int n=_pending.Count;n>0;n--)
        {
            next=_pending.Dequeue();
            var tile=next;
            if(Trees.Grown(next) || _passed>=Latest || _observers.Exists(o=>Math.Max(Math.Abs(tile.X-o.Center.X),Math.Abs(tile.Y-o.Center.Y))<Outer))
            {
                _passed=0;
                return true;
            }
            _pending.Enqueue(next);
        }
        next=default;
        if(_pending.Count>0)_passed++;
        return false;
    }
}
