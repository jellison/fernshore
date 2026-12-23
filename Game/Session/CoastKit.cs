using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

// A site is stored in world coordinates. Its recovery deadline is measured in
// simulated seconds so that stopping a server never replenishes the valley.
public record Patch(string Id,string Kind,float X,float Z,double Ready=0,
    [property: JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] bool Shore=false,
    [property: JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] int Cuts=0);
public record FieldData(Patch[] Spots,string[] Discoveries,Dictionary<string,double> Regrowth=null){
    // Partial hits on renewable timber sites beyond the opening area.
    public Dictionary<string,int> SiteCuts {get;init;}=new();
    // Seeded forest trees only need save data once struck.
    public Dictionary<long,int> Cuts {get;init;}=new();
}
public record Recipe(string Product,string Label,Dictionary<string,int> Cost);
public sealed class HerdPose {
    public string Id {get;set;}
    public WildHealth Health {get;set;}=new();
    public int Pattern {get;set;}
    public Point Pos {get;set;}
    public Point Home {get;set;}
    public Point Destination {get;set;}
    public float Angle {get;set;}
    public float Speed {get;set;}
    public int[] Wild {get;set;}
    public int[] Bonus {get;set;}=new int[3]; // Vitality, stamina, carrying power
    public string Mood {get;set;}="graze";
    public float Timer {get;set;}
    public float Guard {get;set;}
    public int Trust {get;set;}
    public int Quality {get;set;}=100;
    public string Trait {get;set;}
    public PackData Pack {get;set;}
    public string Rider {get;set;}
    public string Leader {get;set;}
    public string Visitor {get;set;}
    public bool BackOff {get;set;}
    public float Energy {get;set;}=1;
    public float Winded {get;set;}
    public int Turn {get;set;}
    // The region that counts this animal while it is wild, wherever it roams.
    public Cell? Region {get;set;}
    // Keeps two animals with the same coat from choosing identical walks.
    public int Salt {get;set;}
    // Index into CoastKit.Called, chosen when the animal first comes into
    // view. Without one, the coat supplies the name.
    public int? Call {get;set;}
    [System.Text.Json.Serialization.JsonIgnore] public string Name=>Call is {} i?CoastKit.Called[i]:CoastKit.Names[Pattern];
}

public static class CoastKit {
    public static readonly string[] Names={"Ochre","Tide","Birch","Sorrel"};
    // Append only. Saves refer to these by position.
    public static readonly string[] Called={"Ochre","Tide","Birch","Sorrel","Alder","Aster","Barley","Bramble","Briar","Brook",
        "Burdock","Cinder","Clover","Copper","Cricket","Dapple","Dusk","Elder","Ember","Finch","Flax","Gorse","Hazel","Heather",
        "Juniper","Larch","Lichen","Maple","Mallow","Marsh","Moss","Nettle","Pebble","Plover","Quill","Reed","Rowan","Rush",
        "Rusty","Sedge","Slate","Sparrow","Tansy","Teal","Thistle","Umber","Willow","Yarrow"};
    public static readonly Dictionary<string,(string Label,int Yield)> Materials=new() {
        ["bloom"]=("Sunbloom",3),["reed"]=("Fiber",3),["stone"]=("Flint",2),
        ["wood"]=("Driftwood",2),["poppy"]=("Duskbell",2),["timber"]=("Timber",6)
    };
    public static readonly Dictionary<string,Recipe> Plans=new(){
        ["spear"]=new("spear","Flint spear",new(){{"stone",1},{"wood",1},{"reed",1}}),
        ["pipe"]=new("pipe","Reed pipe",new(){{"reed",2},{"wood",1}}),
        ["dart"]=new("dart","Sleep dart",new(){{"poppy",1},{"reed",1}}),
        ["harness"]=new("harness","Pack harness",new(){{"reed",3}}),
        ["saddle"]=new("saddle","Parasaur saddle",new(){{"wood",2},{"reed",3}}),
        ["axe"]=new("axe","Flint axe",new(){{"stone",1},{"wood",1}}),
        ["hammer"]=new("hammer","Stone hammer",new(){{"stone",1},{"wood",1}}),
        ["hoe"]=new("hoe","Flint hoe",new(){{"stone",1},{"wood",1}})
    };
    public static readonly Recipe ShoreSaddle=Plans["saddle"] with {
        Cost=new(){{"wood",2},{"reed",6},{"timber",2}}
    };
    public const float OfferMin=3.8f,OfferMax=6.5f,WatchSeconds=8,WatchDistance=4.3f,Rest=40,
        ShotMin=5,ShotMax=14,Regrow=150,Reach=3.8f;
    public static bool ValidBag(Dictionary<string,int> bag)=>bag!=null && bag.Count<=Materials.Count+Plans.Count &&
        bag.All(pair=>(Materials.ContainsKey(pair.Key)||Plans.ContainsKey(pair.Key))
            && pair.Value>=0 && pair.Value<=Cargo.MaxStack);
    public static bool ValidField(FieldData f,bool continental=false)=>f?.Spots is {Length:>=5 and <=128} && f.Discoveries is {Length:<=6}
        && (f.Regrowth==null || continental && f.Regrowth.All(p=>RecordFormat.IsId(p.Key)&&double.IsFinite(p.Value)&&p.Value>=0))
        && f.Cuts!=null && (continental || f.Cuts.Count<=4096)
        && f.Cuts.All(t=>Flora.ValidTreeId(t.Key,continental) && t.Value is >=1 and <=4)
        && f.SiteCuts!=null && (continental || f.SiteCuts.Count==0)
        && f.SiteCuts.All(t=>RecordFormat.IsId(t.Key) && t.Value is >=1 and <4)
        && f.Spots.All(s=>s!=null&&RecordFormat.IsId(s.Id)&&s.Kind!=null&&Materials.ContainsKey(s.Kind)
            && (s.Cuts is >=0 and <4) && ((!s.Shore&&s.Cuts==0)||s.Kind=="timber") && Math.Abs(s.X)<110&&Math.Abs(s.Z)<110&&double.IsFinite(s.Ready)&&s.Ready>=0)
        && f.Spots.DistinctBy(s=>s.Id).Count()==f.Spots.Length &&
        f.Discoveries.All(k=>k!=null&&Materials.ContainsKey(k)) && f.Discoveries.Distinct().Count()==f.Discoveries.Length;
    public static bool ValidHerd(HerdPose[] herd,HashSet<string> users,bool continental=false){
        if(herd==null || herd.Length>RecordFormat.MaxAnimals)return false;
        foreach(var a in herd){
            if(a?.Health?.Valid()!=true||!RecordFormat.IsId(a.Id)||!a.Pos.Valid(continental)||!a.Home.Valid(continental)||!a.Destination.Valid(continental)||
                a.Pattern is <0 or >3 || a.Call is {} call && (call<0 || call>=Called.Length) || !float.IsFinite(a.Angle)||!(a.Speed is >=0 and <100)
                || !(a.Timer is >=0 and <=1000) || !(a.Guard is >=0 and <=WatchSeconds)
                || !(a.Energy is >=0 and <=1) || !(a.Winded is >=0 and <=10)
                || a.Trust is <0 or >3 || a.Quality is <0 or >100 || a.Turn<0
                || a.Wild?.Length!=3 || a.Wild.Any(n=>n<1||n>30)
                || a.Bonus?.Length!=3 || a.Bonus.Any(n=>n<0||n>6)
                || a.Leader!=null&&!users.Contains(a.Leader) || a.Visitor!=null&&!users.Contains(a.Visitor))return false;
            if(a.Trait==null) {
                if(a.Leader!=null || a.Bonus.Any(n=>n!=0) || a.Trust>=3
                    || a.Mood is not ("graze" or "roam" or "alert" or "flee" or "approach" or "resting")
                    || (a.Mood=="approach")!=(a.Visitor!=null))return false;
            } else if(a.Trait is not ("Contented" or "Resilient") || a.Visitor!=null || a.Trust!=3 ||
                    a.Mood!=(a.Leader==null?"wait":"follow") || a.Bonus.Sum()!=BonusCount(a.Quality))return false;
        }
        return herd.DistinctBy(a=>a.Id).Count()==herd.Length;
    }
    public static int BonusCount(int quality)=>Math.Max(1,(quality*6+50)/100);
    public static float RestRate(string trait)=>trait=="Contented"?.38f:.19f;
    public static float FatigueTime(string trait)=>trait=="Resilient"?1.25f:3.5f;
}
