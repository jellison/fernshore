using System;
using System.Threading.Tasks;
using Godot;

public partial class Expedition {
    public async Task<int> CheckTrailAid(){
        if(!IsTesting)throw new InvalidOperationException("Use a disposable coast");
        int n=0;
        void Check(bool test,string label){Expect(test,label);n++;}
        Rebuild(417,true);SetPause(false);await Step(4);
        var first=herd[0];
        var second=herd[1];
        string a=first.State.Id,b=second.State.Id;
        var bag=me.Bag;
        void Stand(Vector2 at){
            Walker.Position=Surface(at,.04f);Walker.Velocity=Vector3.Zero;
        }
        void MoveHunter(Vector2 at){
            hunter.Position=Surface(at,.04f);hunter.Velocity=Vector3.Zero;
            Hunt.Pos=new(hunter.Position);State("distracted",60);
        }
        Wound Stage(Beast beast,Vector2 at,int remaining){
            PlaceTestAnimal(beast,at);
            var wound=new Wound{Hp=0,Stage="critical",Until=Seconds+remaining};
            return Danger.Wounds[beast.State.Id]=wound;
        }
        string CueText()=>TrailAid()?.Goal??"";
        Check(TrailAid()==null,"Uninjured travelers have no emergency marker");
        Stand(new(0,2));MoveHunter(new(0,-40));
        var later=Stage(first,new(-2.4f,2),120);
        var sooner=Stage(second,new(2.4f,2),80);
        bag["bloom"]=1;await Step(4);
        var reeds=AvailableSupply("reed");
        Check(TrailAid()?.Where==Xz(reeds) && CueText().Contains("reeds"),
            "Missing Fiber points to the nearest available reeds");
        int index=Array.IndexOf(field.Spots,reeds);
        field.Spots[index]=reeds with {Ready=Seconds+30};RefreshVisibility();
        Check(TrailAid()?.Where==Xz(AvailableSupply("reed")) && TrailAid()?.Where!=Xz(reeds),
            "A depleted rescue supply redirects to the next patch");
        bag["reed"]=1;bag.Remove("bloom");
        Check(TrailAid()?.Where==Xz(AvailableSupply("bloom")) && CueText().Contains("Sunbloom"),
            "With Fiber in hand the trail leads to a Sunbloom");
        bag["bloom"]=1;Target();
        Check(TrailAid()?.Where==second.Pos && recoveryTarget==b && CueText().StartsWith("E "),
            "The nearest deadline wins over insertion order for both the hint and E");
        MoveHunter(new(5,2));Target();
        Check(CueText().StartsWith("Z ") && AidIssue(me,b)!=null,"A nearby disclosed threat requires a diversion");
        me.NextCall=Seconds+3;
        Check(!CueText().StartsWith("Z "),"A whistle on cooldown is never offered");
        me.NextCall=0;State("patrol");SetCamera(Mathf.Pi/2,-.1f);Target();
        Check(!HunterVisible(hunters[0]) && !CueText().Contains("hunter") && !CueText().StartsWith("Z ") &&
            !Hint.StartsWith("Z ") && !Hint.Contains("Utahraptor"),
            "An unseen patrol has no whistle hint");
        MoveHunter(new(0,-40));Target();
        Tap(Key.E);await Step(3);
        Check(Danger.Aid.Exists(t=>t.Animal==b && t.Player==PlayerId) &&
            TrailAid()?.Heading=="Treating "+second.Name && Have("bloom")==1 && Have("reed")==1,
            "The current helper sees the active treatment before any payment");
        await Step(124);
        Check(sooner.Stage=="stable" && later.Stage=="critical" && Have("bloom")==0 && Have("reed")==0 &&
            TrailAid()?.Heading=="Help "+first.Name,"One paid rescue returns attention to the remaining casualty");
        Danger.Wounds.Remove(a);
        Check(TrailAid()?.Heading==second.Name+" is stable","A stabilized tame gets a guard cue");
        sooner.Until=Seconds+.02;await Step(5);await AimAt(second.Body.Position+Vector3.Up*1.37f);
        Check(sooner.Stage=="wounded" && CueText().StartsWith("J "),"A recovering tame can walk home");
        Tap(Key.J);await Step(4);
        Check(second.State.Leader==PlayerId && TrailAid()==null && second.State.Pack.Items["timber"]==8,
            "The resumed trip keeps the pack and clears the recovery goal");

        var loose=new DeathCache(RecordFormat.Id(),PlayerId,new(Walker.Position),new(){{"wood",1}},true);
        var cache=new DeathCache(RecordFormat.Id(),PlayerId,new(Surface(new(0,9))),new(){{"bloom",1}});
        Danger.Caches.Add(loose);Danger.Caches.Add(cache);
        Check(TrailAid()?.Where==Flat(cache.Pos.Vec()) && !CueText().StartsWith("E "),
            "A dropped pouch cannot replace the player's gear marker");
        Stand(new(0,7));await Step(4);
        Check(recoveryTarget==cache.Id && CueText().StartsWith("E "),"Recovery is offered within reach of the gear cache");
        Tap(Key.E);await Step(4);
        Check(TrailAid()==null && Have("bloom")==1,"Retrieving gear restores the normal field guidance");

        Rebuild(417,true);SetPause(false);await Step(4);
        me.Bag["timber"]=4;me.Bag["reed"]=1;me.Bag["bloom"]=1;
        FixtureEquip("hammer");
        string error=Execute(me,new Operation("place",X:-1,Z:-1),out _);
        if(error!=null)throw new InvalidOperationException(error);
        Tap(Key.Q);
        MoveHunter(new(0,-40));Stand(new(-1,.55f));
        Stage(herd[0],new(-1,-2.55f),50);await Step(5);
        Check(CueText().Contains("obstruction") && AidIssue(me,herd[0].State.Id)!=null,
            "A wall blocks treatment even inside the rescue radius");
        Stage(herd[1],new(1.65f,.55f),100);await Step(5);
        Check(recoveryTarget==herd[1].State.Id && AidIssue(me,recoveryTarget)==null &&
            TrailAid()?.Where==herd[1].Pos && CueText().StartsWith("E "),
            "An inaccessible earlier wound does not block a reachable rescue");
        return n;
    }
}
