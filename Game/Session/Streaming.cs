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

    void StartStreaming(bool restoring)
    {
        _previous.Clear();
        _pending.Clear();
        _forage.Clear();
        if(!Land.Continental)return;

        // Hide the far edge before the closest possible unload line, with
        // clearance for the third-person camera and a tile being prepared.
        var env=(Godot.Environment)GetNode<WorldEnvironment>("SeaHaze").Environment.Duplicate();
        env.Sky=(Sky)env.Sky.Duplicate();
        var sky=(ShaderMaterial)env.Sky.SkyMaterial.Duplicate();
        sky.SetShaderParameter("open_sea",true);
        env.Sky.SkyMaterial=sky;
        env.FogSkyAffect=0;
        env.FogSunScatter=0;
        env.FogMode=Godot.Environment.FogModeEnum.Depth;
        env.FogDepthBegin=12;
        env.FogDepthEnd=112;
        env.FogDensity=1;
        Camera.Environment=env;
        Camera.Far=118;
        if(Coast.Mountainous)OpenPeaks(env,sky);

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
        if(!Coast.Mountainous || !IsTesting)UpdateWildlife(immediate);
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
        if(!_observers.SequenceEqual(_previous))
        {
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
        int budget=immediate?int.MaxValue:1;
        while(budget-->0 && _pending.TryDequeue(out var next))LoadGround(next);
        if(!Dedicated && _pending.Count==0)Land.Detailed(_observers[0].Center,ViewRadius);
        if(Coast.Mountainous && !Dedicated)ShowPeaks(false);
    }
}
