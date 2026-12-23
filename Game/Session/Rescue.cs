using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using static System.MathF;

public partial class Expedition {
    void DodgeKey(){
        var move=Input.GetVector("walk_a","walk_d","walk_w","walk_s");
        var dir=move.LengthSquared()<.01f ? -Facing : Facing*(-move.Y)+Facing.Cross(Vector3.Up)*move.X;
        Issue(new Operation("dodge",X:dir.X,Z:dir.Z));
    }
    void StopAid(string id)=>Danger.Aid.RemoveAll(t=>t.Player==id);
    void TellPerson(Member u,string text){
        if(u==me)Tell(text,3);
    }
    void DropBag(string owner,Vector3 p,Dictionary<string,int> bag){
        var goods=bag.Where(pair=>pair.Value>0).ToDictionary(pair=>pair.Key,pair=>pair.Value);
        if(goods.Count>0)Danger.Caches.Add(new(RecordFormat.Id(),owner,new Point(Surface(Flat(p))),goods));
        bag.Clear();
    }
    void AfterDeath(){
        StopFlight();
        Hud.CloseBuild();Hud.CloseInventory();ResetTool(Tool.Explore);lookBack=false;
        pitch=-.075f;yaw=LandingYaw;
        Tell("Back at camp   ·   Recover any dropped gear at the marker",6);
    }
    void FallenPlayer(Member u){
        StopAid(u.Id);
        DropBag(u.Id,u.Body.Position,u.Bag);
        if(LeaderId==u.Id){LeaderId=null;ResetFollower(DinoId);}
        foreach(var b in herd)if(b.State.Leader==u.Id){b.State.Leader=null;b.State.Mood="wait";ResetFollower(b.State.Id);}
        u.Body.Position=Surface(Land.Landing,.04f);u.Body.Velocity=Vector3.Zero;
        u.Hp=100;u.Energy=1;u.Tired=false;u.StepEnd=0;u.Deaths++;u.Control=new();
        EnsureSpace(u);
        if(me==u)AfterDeath();
        foreach(var s in hunters)if(s.State.Target==u.Id)State(s,"distracted",7);
        autosave=30;
    }
    void LoseTame(string id,string cause){
        var w=InjuryOf(id);
        if(w==null||w.Stage=="dead")return;
        var c=FindPack(id);
        w.Stage="dead";w.Cause=cause;w.Hp=0;w.Until=0;
        Danger.Aid.RemoveAll(t=>t.Animal==id);
        // Gear and cargo are physical goods, never a way to restore the animal.
        if(c.Pack.Gear!=null){
            if(Cargo.HasRoom(c.Pack.Items,c.Pack.Gear,1))Cargo.Add(c.Pack.Items,c.Pack.Gear,1);
            else DropBag(id,c.Body.Position,new(){{c.Pack.Gear,1}});
            c.Pack.Gear=null;
        }
        DropBag(id,c.Body.Position,c.Pack.Items);
        foreach(var s in hunters)if(s.State.Target==id)State(s,"distracted",7);
        ApplyCasualties();
        if(!Dedicated)Tell(AnimalName(id)+" died   ·   "+cause,7);
        Cue("cry",c.Body.Position);
        autosave=30;
    }
    void Collapse(Stalker attacker,string id,Wound w){
        var c=FindPack(id);
        if(c.Rider!=null&&players.TryGetValue(c.Rider,out var rider)){
            if(Seat(rider,false)!=null){
                ReleaseSeat(rider);rider.Body.Position=c.Body.Position;Seating();EnsureSpace(rider);
            }
        }
        if(!Survival && id==DinoId){LeaderId=null;ResetFollower(DinoId);angleGlide=0;}
        else {
            var b=herd.Find(b=>b.State.Id==id);
            b.State.Leader=null;b.State.Mood="wait";ResetFollower(b.State.Id);b.State.Speed=0;
        }
        c.Body.Velocity=Vector3.Zero;
        w.Stage="critical";w.Until=Seconds+BleedTime;w.Hp=0;
        Cue("collapse",c.Body.Position);
        if(!Dedicated)Tell(AnimalName(id)+" is down   ·   Z   Draw the hunter away",4);
        State(attacker,"recover",9);
        autosave=30;
    }
    void Bite(Stalker attacker,string id){
        if(players.TryGetValue(id,out var u)){
            u.LastHurt=Seconds;u.Hp=Max(0,u.Hp-55);StopAid(u.Id);
            Cue("hurt",u.Body.Position);
            if(u.Hp<=0)FallenPlayer(u);
            return;
        }
        var c=FindPack(id);
        if(c.Body==null||Dead(id))return;
        if(!Danger.Wounds.TryGetValue(id,out var w))Danger.Wounds[id]=w=new();
        w.LastHit=Seconds;
        if(w.Stage=="critical"){
            w.Until-=35;
            if(w.Until<=Seconds)LoseTame(id,"A second strike");
            else{
                State(attacker,"distracted",7);Cue("cry",c.Body.Position);
                if(!Dedicated)Tell(AnimalName(id)+" hurt again   ·   Lost 35 seconds",4);
            }
        }else if(w.Stage is "stable" or "wounded")LoseTame(id,"Struck during recovery");
        else{
            int vitality=c.Animal==null?6:c.Animal.Wild[0]+c.Animal.Bonus[0];
            w.Hp=Max(0,w.Hp-Max(28,40-vitality*.8f));
            if(w.Hp==0)Collapse(attacker,id,w);
            else Cue("cry",c.Body.Position);
        }
    }
    // The hunter that has to move before anyone can treat this animal.
    Stalker HunterNear(string id)=>hunters.Where(s=>s.Pos.DistanceTo(Flat(AnimalPosition(id)))<8)
        .MinBy(s=>s.Pos.DistanceTo(Flat(AnimalPosition(id))));
    string AidIssue(Member u,string id){
        var w=InjuryOf(id);
        if(w?.Stage!="critical"||Seconds>=w.Until)return "No active bleeding to treat";
        var pos=AnimalPosition(id);
        if(Riding(u)||u.Body.Position.DistanceTo(pos)>3.5f||!Sight(u,pos+Vector3.Up*.78f))
            return "Stand beside "+AnimalName(id);
        if(HunterNear(id)!=null)return "Z   Draw the Utahraptor at least 8 m away";
        if(u.Bag.GetValueOrDefault("reed")<1||u.Bag.GetValueOrDefault("bloom")<1)
            return "Treatment needs 1 Fiber and 1 Sunbloom";
        return null;
    }
    void Triage(float dt){
        foreach(var u in players.Values)if(u.Hp<100&&Seconds-u.LastHurt>=10&&!Threatened(u))
            u.Hp=Min(100,u.Hp+dt*(Stock.Sheltered(Flat(u.Body.Position))?7:2.5f));
        foreach(var (id,w) in Danger.Wounds){
            if(w.Stage=="dead")continue;
            if(w.Stage=="critical"){
                if(Seconds>=w.Until)LoseTame(id,"Blood loss");
                continue;
            }
            var at=AnimalPosition(id);
            if(!players.Values.Any(p=>p.Body.Position.DistanceSquaredTo(at)<WatchRadius*WatchRadius))continue;
            if(w.Stage=="stable"&&Seconds>=w.Until){
                w.Stage="wounded";w.Until=Seconds+45;w.Hp=25;
                if(!Dedicated)Tell(AnimalName(id)+" can walk again   ·   J   Lead home",4);
            }else if(w.Stage=="wounded"&&Seconds>=w.Until){
                w.Stage="well";w.Until=0;w.Hp=Max(w.Hp,55);
            }
            if(w.Stage!="stable"&&w.Hp<100&&!Hunted(id)&&Seconds-w.LastHit>10)
                w.Hp=Min(w.Stage=="wounded"?55:100,w.Hp+dt*(Stock.Sheltered(Flat(at))?5:1.6f));
        }
        // Expiry wins ties. Re-check range and payment every step. Two helpers
        // can start, but the first completion removes the only payable wound.
        for(int i=0;i<Danger.Aid.Count;){
            var t=Danger.Aid[i];
            if(!players.TryGetValue(t.Player,out var helper)){Danger.Aid.RemoveAt(i);continue;}
            var issue=AidIssue(helper,t.Animal);
            if(issue!=null){Danger.Aid.RemoveAt(i);TellPerson(helper,issue);continue;}
            if(Seconds<t.Until){i++;continue;}
            var w=InjuryOf(t.Animal);
            Cargo.Add(helper.Bag,"reed",-1);Cargo.Add(helper.Bag,"bloom",-1);
            w.Stage="stable";w.Until=Seconds+9;w.Hp=12;
            Danger.Aid.RemoveAll(a=>a.Animal==t.Animal);
            Cue("rescue",AnimalPosition(t.Animal));autosave=30;
            if(!Dedicated)Tell(AnimalName(t.Animal)+" stabilized   ·   Guard the recovery",4);
        }
    }
    string RiskAction(Member u,Operation op,out string note){
        note=null;
        switch(op.Op){
            case "lure":
                if(Seconds<u.NextCall)return "Give your voice a moment";
                // Every hunter in earshot comes, except one that is already leaping.
                var called=hunters.Where(s=>s.Body.Position.DistanceTo(u.Body.Position)<=24).ToArray();
                if(called.Length==0)return "The hunter is out of earshot";
                if(called.All(s=>s.Committed))return "It has committed   ·   Dodge now";
                u.NextCall=Seconds+5;
                Cue("lure",u.Body.Position);
                foreach(var s in called.Where(s=>!s.Committed)){
                    s.State.Target=u.Id;s.State.Pursuit=0;s.State.Lost=0;s.State.Misses=0;
                    State(s,"chase");s.Remember(u.Body.Position);
                }
                note="You have its attention   ·   Lead it away";return null;
            case "dodge":
                if(Seconds<u.NextDodge||u.Energy<.18f)return "Recover before dodging";
                if(!u.Body.IsOnFloor())return "Find your footing";
                var d=new Vector3(op.X,0,op.Z);
                if(d.LengthSquared()<.01f||d.LengthSquared()>1.1f)return "Choose a direction";
                StopAid(u.Id);
                u.Evasion=d.Normalized()*(Overloaded(u)?6.5f:10);
                u.StepEnd=Seconds+.205;u.NextDodge=Seconds+1.05;u.Energy-=.18f;
                Cue("dodge",u.Body.Position);return null;
            case "treat":
                var problem=AidIssue(u,op.Id);
                if(problem!=null)return problem;
                if(Danger.Aid.Any(t=>t.Player==u.Id))return "Already treating";
                Danger.Aid.Add(new(u.Id,op.Id,Seconds+2));return null;
            case "recover":
                var cache=Danger.Caches.Find(c=>c.Id==op.Id);
                if(cache==null)return "That cache has been taken";
                var p=Surface(Flat(cache.Pos.Vec()),cache.Loose?.25f:.45f);
                if(u.Body.Position.DistanceTo(p)>3.5f||!Sight(u,p))return cache.Loose?"Move closer to the pouch":"Stand beside the gear cache";
                string label=cache.Loose?Cargo.Label(cache.Items.First().Key):null;
                int moved=0;
                foreach(var (key,n) in cache.Items.ToArray()){
                    int count=Math.Min(n,Cargo.MaxStack-u.Bag.GetValueOrDefault(key));
                    if(count==0)continue;
                    Cargo.Add(u.Bag,key,count);Cargo.Add(cache.Items,key,-count);moved+=count;
                }
                if(moved==0)return "Make room in your inventory";
                if(cache.Items.Count==0)Danger.Caches.Remove(cache);
                note=cache.Items.Count!=0?"Some items remain   ·   Stack limit":
                    cache.Loose?"Picked up "+label+"   × "+moved:"Gear recovered";
                return null;
        }
        return "Unknown action";
    }
    string recoveryTarget;
    bool TargetRecovery(){
        if(Mode!=Tool.Explore)return false;
        if(FirstCasualty(true) is {} id){
            string issue=AidIssue(me,id);
            Hint=issue??"E   Stabilize "+AnimalName(id);
            Tip="Stay close for 2 seconds    ·    1 Fiber + 1 Sunbloom";
            recoveryTarget=id;
            if(issue==null)return true;
        }
        if(TargetDrop())return true;
        foreach(var c in Danger.Caches.Where(c=>!c.Loose).OrderBy(c=>c.Pos.Vec().DistanceSquaredTo(Walker.Position))){
            var pos=Surface(Flat(c.Pos.Vec()),.45f);
            if(Walker.Position.DistanceTo(pos)>3.5f||!Sight(me,pos))continue;
            recoveryTarget=c.Id;Hint="E   Recover gear";Tip=Cargo.Kg(Cargo.Weight(c.Items))+"   ·   All available items";return true;
        }
        if(recoveryTarget==null)return false;
        // Allow gathering missing supplies on the same patch as a casualty.
        if(TargetMeadow(Camera.Position,-Camera.Basis.Z,6)&&plant!=null){recoveryTarget=null;return true;}
        subject=null;
        Hint=Survival && HunterNear(recoveryTarget)!=null ?
            DiversionCue(recoveryTarget)??"Wait for a safe opening" : AidIssue(me,recoveryTarget);
        return true;
    }
    bool UseRecovery(){
        if(recoveryTarget==null)return false;
        Issue(new Operation(AnimalName(recoveryTarget)==null?"recover":"treat",recoveryTarget));
        return true;
    }
}
