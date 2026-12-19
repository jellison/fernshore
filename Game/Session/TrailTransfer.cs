using System.Collections.Generic;

public partial class Expedition {
    // T in Explore never guesses a nearby pack. The inspected animal (or the
    // current mount) is the only candidate, independent of inventory selection.
    string lastTrailLoad;
    double trailLoadedAt;
    public string TrailTransferHint=>TrailAction(out _,out _,out _);
    string TrailAction(out Carrier pack,out int load,out int unload){
        pack=default;load=unload=0;
        if(!Survival || me==null || IsPaused || Dedicated || Connecting || shuttingDown ||
           Mode!=Tool.Explore || Hud.SatchelOpen || Hud.BuildOpen)return null;
        var b=Mounted?RideHerd(me):subject;
        if(b==null || b.State.Trait==null)return null;
        var a=b.State;
        if(Down(a.Id) || a.Rider!=null && a.Rider!=PlayerId || a.Leader!=null && a.Leader!=PlayerId ||
           FollowProblem(a.Id)!=null)return null;
        pack=FindPack(a.Id);
        if(pack.Body!=b.Body || pack.Pack==null)return null;
        int timber=pack.Pack.Items.GetValueOrDefault("timber");
        bool carrying=Have("timber")>0;
        if(!carrying && (timber==0 || NearbyChestCount==0))return null;
        if(!Accessible(me,pack))return "Move closer to the pack";
        if(carrying){
            if(pack.Pack.Gear==null)return "F   Fit a harness or saddle";
            load=TransferLimit(me,pack,"timber",true);
            return load==0?"Pack full   ·   F   Manage cargo":$"T   Load {load} timber";
        }
        // Avoid reversing a just-completed load on a double tap at camp.
        if(lastTrailLoad==a.Id && Seconds-trailLoadedAt is >=0 and <.3)return null;
        if(Mounted)return "Dismount to unload";
        if(UnloadProblem(me,pack)!=null){
            var pos=Flat(pack.Body.Position);
            return RecipeChests.Exists(chest=>Supplies(chest,pos))?
                "Make room in nearby chests":"Bring the pack closer to storage";
        }
        unload=timber;
        return $"T   Unload {timber} to storage";
    }

    // Both actions use the normal server-checked transfers, including stack
    // stamps, receipt replay protection, chest limits and the best haul record.
    public bool TrailTransfer(){
        var hint=TrailAction(out var pack,out int load,out int unload);
        if(hint==null)return false;
        if(load>0){
            lastTrailLoad=pack.Id;
            trailLoadedAt=Seconds;
            Issue(new Operation("transfer",pack.Id,Item:"timber",Incoming:true,Count:load,
                Expected:StackStamp(me,pack,"timber")));
        }else if(unload>0)Issue(new Operation("unload",pack.Id,Count:unload));
        else Tell(hint);
        return true;
    }
}
