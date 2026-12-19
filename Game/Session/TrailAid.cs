using Godot;

public partial class Expedition {
    // Use the same deadline ordering for the field guide and the E interaction.
    // A wounded animal on the other side of a wall cannot block a nearby rescue.
    string FirstCasualty(bool withinReach) {
        string first=null;
        bool ready=false;
        double deadline=double.PositiveInfinity;
        foreach(var (id,w) in Danger.Wounds){
            if(w.Stage!="critical" || w.Until<=Seconds)continue;
            if(withinReach && Walker.Position.DistanceTo(AnimalPosition(id))>3.5f)continue;
            bool canHelp=withinReach && AidIssue(me,id)==null;
            if(ready && !canHelp || ready==canHelp && w.Until>=deadline)continue;
            first=id;ready=canHelp;deadline=w.Until;
        }
        return first;
    }

    internal DeathCache OwnGear(){
        DeathCache nearest=null;
        float range=float.PositiveInfinity;
        foreach(var c in Danger.Caches){
            if(c.Loose || c.Owner!=PlayerId)continue;
            float d=c.Pos.Vec().DistanceSquaredTo(Walker.Position);
            if(d>=range)continue;
            nearest=c;range=d;
        }
        return nearest;
    }

    // Stabilizing takes items from the helper's own bag, never a nearby chest.
    // Consider both ingredients if the player has neither. Harvested plants and
    // patches under buildings are excluded by the usual supply lookup.
    (string Goal,Vector2? Where) AidSupplies(DeathCache gear){
        Vector2 here=Flat(Walker.Position);
        var fiber=Have("reed")==0 ? AvailableSupply("reed") : null;
        var bloom=Have("bloom")==0 ? AvailableSupply("bloom") : null;
        float Distance(Patch p)=>p==null?float.PositiveInfinity:here.DistanceSquaredTo(Xz(p));
        var plantToGet=Distance(fiber)<Distance(bloom)?fiber:bloom;
        if(gear!=null && (Have("reed")==0 && gear.Items.ContainsKey("reed") ||
            Have("bloom")==0 && gear.Items.ContainsKey("bloom")) &&
            here.DistanceSquaredTo(Flat(gear.Pos.Vec()))<=Distance(plantToGet))
            return GearCue(gear);
        if(plantToGet==null)return (Have("reed")==0?"Find Fiber to treat":"Find a Sunbloom to treat",null);
        var at=Xz(plantToGet);
        string label=plantToGet.Kind=="reed"?"reeds":"a Sunbloom";
        if(Mounted && here.DistanceTo(at)<5)return ("E   Dismount by "+label,at);
        if(plant==plantToGet && !Mounted)return ("E   Gather "+label,at);
        return ("Find "+label+"   ·   "+BearingTo(at),at);
    }

    (string Goal,Vector2? Where) GearCue(DeathCache gear){
        var at=Flat(gear.Pos.Vec());
        if(Mounted && Flat(Walker.Position).DistanceTo(at)<5)return ("E   Dismount by your gear",at);
        if(recoveryTarget==gear.Id && !Mounted)return ("E   Recover your gear",at);
        return ("Reach your gear   ·   "+BearingTo(at),at);
    }

    // Keep both the tracker and the interaction from revealing a hidden patrol.
    string DiversionCue(string id){
        if(Flat(hunter.Position-AnimalPosition(id)).Length()>=8 || !ShowsHunter())return null;
        if(Hunt.Mode is "windup" or "lunge")return "Stay clear of the lunge";
        if(Hunt.Target==PlayerId)return "Lead it 8 m from "+AnimalName(id);
        if(Hunt.Target!=null && players.ContainsKey(Hunt.Target))return "Let your friend draw it away";
        if(Walker.Position.DistanceTo(hunter.Position)>24)return "Get within 24 m to whistle";
        if(WhistleCooldown>0)return $"Whistle in {Mathf.CeilToInt(WhistleCooldown)} s";
        return "Z   Draw the hunter away";
    }

    internal (string Heading,string Goal,Vector2? Where)? TrailAid(){
        if(!Survival || me==null || Danger==null || Mode!=Tool.Explore ||
            Danger.Wounds.Count==0 && Danger.Caches.Count==0)return null;
        foreach(var treatment in Danger.Aid)
            if(treatment.Player==PlayerId)return ("Treating "+AnimalName(treatment.Animal),"Stay close until stable",null);

        var gear=OwnGear();
        // If another wound has an earlier deadline but is out of reach, show
        // exactly which casualty a press of E would actually treat here.
        var selected=InjuryOf(recoveryTarget)?.Stage=="critical" && AidIssue(me,recoveryTarget)==null
            ? recoveryTarget : FirstCasualty(false);
        if(selected is {} id){
            var name=AnimalName(id);
            string title="Help "+name;
            var pos=AnimalPosition(id);
            var at=Flat(pos);
            foreach(var treatment in Danger.Aid)if(treatment.Animal==id)
                return (name+" has help","Guard your friend",at);
            if(DiversionCue(id) is {} diversion)return (title,diversion,at);
            if(Have("reed")==0 || Have("bloom")==0){
                var kit=AidSupplies(gear);
                return (title,kit.Goal,kit.Where);
            }
            if(Mounted && Flat(Walker.Position).DistanceTo(at)<5)return (title,"E   Dismount to treat",at);
            if(Mounted || Walker.Position.DistanceTo(pos)>3.5f)
                return (title,"Get beside "+name+"   ·   "+BearingTo(at),at);
            if(!Sight(me,pos+Vector3.Up*.78f))return (title,"Move around the obstruction",at);
            if(AidIssue(me,id)!=null)return (title,"Wait for a safe opening",at);
            if(recoveryTarget!=id)return (title,"Face "+name+" to treat",at);
            return (title,"E   Treat and stay close for 2 s",at);
        }

        Beast waiting=null;
        foreach(var animal in herd){
            var state=animal.State;
            var w=InjuryOf(state.Id);
            if(w==null || animal.Pos.DistanceTo(Flat(Walker.Position))>GroupRange)continue;
            if(w.Stage=="stable")return (animal.Name+" is stable","Guard until standing",animal.Pos);
            if(w.Stage=="wounded" && state.Leader==null)waiting??=animal;
        }
        if(gear!=null){
            var cue=GearCue(gear);
            return ("Dropped gear",cue.Goal,cue.Where);
        }
        if(waiting!=null && !Mounted){
            string hint=subject==waiting?"J   Lead home at a walk":"Face "+waiting.Name+" to lead home";
            return (waiting.Name+" can walk",hint,waiting.Pos);
        }
        return null;
    }
}
