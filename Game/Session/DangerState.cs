using System;
using System.Collections.Generic;
using System.Linq;

// Positions, committed headings, pending treatment and timers are authoritative.
// World seconds advance only while the coast has an active session.
public sealed class HunterState {
    public string Id {get;set;}=RecordFormat.Id();
    public Point Pos {get;set;}
    public string Mode {get;set;}="patrol";
    public string Target {get;set;}
    public float Angle {get;set;}
    public float Time {get;set;}
    public float Speed {get;set;}
    public Point? RoamGoal {get;set;}
    public int RoamStep {get;set;}
    public float PreyRest {get;set;}
    public float Lost {get;set;}
    public float Pursuit {get;set;}
    public float Blocked {get;set;}
    public int Misses {get;set;}
    public WildHealth Health {get;set;}=new();
    public bool Struck {get;set;}
    public Cell? Region {get;set;}
    public int Salt {get;set;}
    public bool Valid(bool continental=false)=>Health?.Valid()==true&&RecordFormat.IsId(Id)&&Pos.Valid(continental)&&float.IsFinite(Angle)
        &&Mode is "patrol" or "warning" or "chase" or "windup" or "lunge" or "recover" or "distracted"
        &&Time is >=-1 and <=90 && Speed is >=0 and <100
        &&(RoamGoal?.Valid(continental)??true) && RoamStep>=0
        &&PreyRest is >=0 and <=60 && Lost is >=0 and <100
        &&Pursuit is >=0 and <100 && Blocked is >=0 and <100 && Misses is >=0 and <10
        &&(Target==null||RecordFormat.IsId(Target));
}
public sealed class Wound {
    public string Stage {get;set;}="well";
    public float Hp {get;set;}=100;
    public double Until {get;set;}
    public double LastHit {get;set;}
    public string Cause {get;set;}
    public bool Down=>Stage is "critical" or "stable" or "dead";
    public bool Valid()=>Stage is "well" or "critical" or "stable" or "wounded" or "dead"
        &&Hp is >=0 and <=100 && double.IsFinite(Until) && double.IsFinite(LastHit)
        &&((Stage is "critical" or "dead")== (Hp==0));
}
public sealed record DeathCache(string Id,string Owner,Point Pos,Dictionary<string,int> Items,bool Loose=false);
public sealed record Treatment(string Player,string Animal,double Until);
public sealed record SoundCue(int Seq,string Kind,Point At,double AtTime);
public sealed class DangerState {
    public List<HunterState> Hunters {get;set;}=new();
    public Dictionary<string,Wound> Wounds {get;set;}=new();
    public List<DeathCache> Caches {get;set;}=new();
    public List<Treatment> Aid {get;set;}=new();
    public List<SoundCue> Sounds {get;set;}=new();
    public int Serial {get;set;}
    // Hunters are owned by the live scene. Attach them only to a snapshot.
    public DangerState With(List<HunterState> hunters)=>new(){
        Hunters=hunters,Wounds=Wounds,Caches=Caches,Aid=Aid,Sounds=Sounds,Serial=Serial};
    public bool Valid(SceneFrame f,bool continental=false){
        if(Hunters==null||Hunters.Count>RecordFormat.MaxAnimals||Hunters.Any(h=>h?.Valid(continental)!=true)||
            Hunters.DistinctBy(h=>h.Id).Count()!=Hunters.Count||Wounds==null||Caches==null||Aid==null||Sounds==null||Sounds.Count>16||Aid.Count>10)return false;
        foreach(var (id,w) in Wounds){
            if(w?.Valid()!=true)return false;
            var a=f.Herd.FirstOrDefault(b=>b.Id==id&&b.Trait!=null);
            if(a==null&&(f.Dino==null||id!=f.Dino.Id))return false;
            string rider=a==null?f.Dino.Rider:a.Rider, leader=a==null?f.Dino.Leader:a.Leader;
            if(w.Down && (leader!=null||rider!=null))return false;
            var gear=a==null?f.Dino.Pack:a.Pack;
            if(w.Stage=="dead"&&(gear?.Gear!=null||gear?.Items?.Count>0))return false;
        }
        var ids=new HashSet<string>();
        foreach(var c in Caches)
            if(c==null||!RecordFormat.IsId(c.Id)||!ids.Add(c.Id)||!RecordFormat.IsId(c.Owner)||
               !c.Pos.Valid(continental)||!CoastKit.ValidBag(c.Items)||!c.Items.Any(i=>i.Value>0)||
               c.Loose&&c.Items.Count!=1)return false;
        ids.Clear();
        return Aid.All(a=>a!=null&&RecordFormat.IsId(a.Player)&&ids.Add(a.Player)&&double.IsFinite(a.Until)
            &&RecordFormat.IsId(a.Animal)&&Wounds.GetValueOrDefault(a.Animal)?.Stage=="critical") &&
            Sounds.All(s=>s!=null && s.Kind!=null && s.At.Valid(continental)&&double.IsFinite(s.AtTime));
    }
}
