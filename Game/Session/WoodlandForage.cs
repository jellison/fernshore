using Godot;
using System;
using System.Collections.Generic;

public partial class Expedition
{
    // The opening glade keeps its saved supply and encounter layout. Outside
    // it the authority and guest derive the same sites independently. Only
    // partial chops and outstanding regrowth deadlines need to travel in the shared FieldData.
    readonly Dictionary<Vector2I,List<(Patch Spot,ForageArt Art)>> _forage=new();
    static readonly string[] ForageKinds={"wood","stone","reed","bloom","poppy","timber"};

    void GrowForage(Vector2I key)
    {
        var rng=new Random(unchecked(Seed^0x771EF^key.X*10619863^key.Y*90406429));
        var sites=new List<(Patch Spot,ForageArt Art)>();
        for(int i=0;i<3;i++)
        {
            string kind=ForageKinds[rng.Next(ForageKinds.Length)];
            for(int attempt=0;attempt<10;attempt++)
            {
                // Keep the entire footprint inside its tile. Neighbouring
                // obstacles and other supply rolls cannot affect the result.
                var p=new Vector2(key.X*Coast.Tile+4+rng.NextSingle()*24,key.Y*Coast.Tile+4+rng.NextSingle()*24);
                if(Coast.Mountainous && Land.WorldHeight(p.X,p.Y,true)>Coast.TreeLine*.8f || Math.Abs(p.X)<110 && Math.Abs(p.Y)<110 || Land.WorldHeight(p.X,p.Y,true)<.75f ||
                    Trees.Blocked(p.X,p.Y,kind=="timber"?1.55f:.75f) || Trees.Stony(p.X,p.Y,.35f) ||
                    !Land.SupplyGround(p.X,p.Y,kind=="timber") ||
                    sites.Exists(q=>Xz(q.Spot).DistanceSquaredTo(p)<16))continue;
                string id=$"{Seed:x8}{key.X:x8}{key.Y:x8}{i:x8}";
                var spot=new Patch(id,kind,p.X,p.Y);
                ForageArt art=null;
                if(!Dedicated)
                {
                    art=ForageArt.Create(kind,i,false,kind=="timber"?Trees.TimberMesh(i):null);
                    island.AddChild(art);
                    SeatPatch(spot,art,i);
                    art.Display(Spent(spot),Covered(spot));
                }
                sites.Add((spot,art));
                break;
            }
        }
        if(sites.Count>0)_forage.Add(key,sites);
    }

    void UnloadForage(Vector2I key)
    {
        if(!_forage.Remove(key,out var sites))return;
        foreach(var (_,art) in sites)art?.QueueFree();
    }

    Patch SupplyState(Patch spot)=>field.SiteCuts.TryGetValue(spot.Id,out int cuts)?spot with {Cuts=cuts}:spot;

    void HarvestSupply(Patch patch)
    {
        if(patch.Kind=="timber" && patch.Cuts<3)
            field.SiteCuts[patch.Id]=patch.Cuts+1;
        else
        {
            field.SiteCuts.Remove(patch.Id);
            var timers=field.Regrowth??new Dictionary<string,double>();
            foreach(var (id,deadline) in timers)if(deadline<=Seconds)timers.Remove(id);
            timers[patch.Id]=Seconds+CoastKit.Regrow;
            field=field with {Regrowth=timers};
        }
        if(!Dedicated && _forage.TryGetValue(Coast.TileAt(Xz(patch)),out var sites))
            foreach(var (spot,art) in sites)if(spot.Id==patch.Id)SupplyImpact(spot,art,Spent(patch));
    }

    void SupplyImpact(Patch patch,ForageArt art,bool spent)
    {
        if(spent && patch.Kind=="timber")Trees.Fall(art.Mesh,art.Transform);
        if(clippings.Count<8 && art.Position.DistanceSquaredTo(Walker.Position)<24*24)
            clippings.Add(new Cuttings(island,art.Transform,patch.Kind,0));
    }

    Patch NearbySupply(Member u,string id)
    {
        var center=Coast.TileAt(Flat(u.Body.Position));
        for(int z=-1;z<=1;z++)
        for(int x=-1;x<=1;x++)
            if(_forage.TryGetValue(center+new Vector2I(x,z),out var sites))
                foreach(var (spot,_) in sites)if(spot.Id==id)return SupplyState(spot);
        return null;
    }
}
