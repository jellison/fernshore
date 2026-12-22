using Godot;
using System;
using System.Linq;
using System.Collections.Generic;
using static CoastKit;

public partial class Expedition {
    // The only session preference is the chest chosen by the player. Everything
    // else comes from real packs, positions and resource sites, even after a join.
    string trailChestId;
    internal bool TrackingCamp=>!Wilderness && trailChestId!=null && FindChest(trailChestId)!=null;
    internal readonly record struct TrailCue(string Heading,string Goal,Vector2? Where=null,int Load=-1);
    TrailCue Towards(string title,string action,Vector2 target,int load=-1)=>
        new(title,action+"   ·   "+BearingTo(target),target,load);

    Patch AvailableSupply(string kind,bool? shore=null){
        Patch closest=null;
        float best=float.PositiveInfinity;
        var here=Flat(Walker.Position);
        for(int i=0;i<patchArt.Count;i++){
            var p=field.Spots[i];
            if(p.Kind!=kind || shore.HasValue && p.Shore!=shore || !patchArt[i].Gatherable || p.Ready>Seconds)continue;
            float d=Xz(p).DistanceSquaredTo(here);
            if(d>=best)continue;
            closest=p;best=d;
        }
        return closest;
    }
    TrailCue Supply(string title,string action,string kind,bool? shore=null){
        var p=AvailableSupply(kind,shore);
        if(p==null && shore==true)p=AvailableSupply(kind,false);
        if(p!=null)return Towards(title,action,Xz(p));
        return new(title,kind=="timber"?"No trees ready   ·   Check storage":"No "+Materials[kind].Label+" ready");
    }

    bool CanGuide(Beast b)=>b!=null && b.State.Trait!=null && !Down(b.State.Id) && !Dead(b.State.Id)
        && (b.State.Leader==null || b.State.Leader==PlayerId) && (b.State.Rider==null || b.State.Rider==PlayerId);
    static int WoodLoad(Beast b)=>b?.State.Pack.Items.GetValueOrDefault("timber")??0;
    Beast TrailMate(){
        if(Mounted)return RideHerd(me);
        if(CanGuide(subject))return subject;
        // A loaded hauler gets priority over an empty animal in the same group.
        Beast follower=null;
        foreach(var b in herd){
            if(b.State.Leader!=PlayerId || !CanGuide(b))continue;
            if(follower==null || WoodLoad(b)>WoodLoad(follower))follower=b;
        }
        if(follower!=null)return follower;
        var active=ActiveHerd;
        return CanGuide(active)?active:null;
    }

    void ToggleBearing(){
        if(Wilderness)return;
        if(TrackingCamp){trailChestId=null;Tell("Following the trail");return;}
        var chosen=Focus?.Site.Kind==Piece.Chest?Focus:DeliveryChest(WoodLoad(TrailMate()));
        if(chosen==null){Tell("Build a chest to mark camp");return;}
        trailChestId=chosen.Id;
        Tell("Camp marked   ·   N   Resume the trail");
    }

    Segment DeliveryChest(int count){
        // Prefer one with enough room for this load. Combined storage in reach
        // is checked by the actual unload planner before using this fallback.
        Segment nearest=null,roomy=null;
        float near=float.PositiveInfinity,free=float.PositiveInfinity;
        var center=Flat(Walker.Position);
        foreach(var chest in Stock.Parts){
            if(chest.Site.Kind!=Piece.Chest)continue;
            float d=center.DistanceSquaredTo(chest.Site.Xz);
            if(d<near){nearest=chest;near=d;}
            if(d>=free || count>0 && ChestCapacity-Cargo.Weight(chest.Items)<count*Cargo.Mass("timber"))continue;
            roomy=chest;free=d;
        }
        return roomy??nearest;
    }

    TrailCue ReturnToCamp(Beast b,int count,Segment chosen=null){
        var dest=chosen??DeliveryChest(count);
        string label=count>0?b.Name+"   ·   "+count+" timber":"Back to camp";
        if(dest==null){
            if(Mounted)return new(label,"E   Dismount to build storage");
            return new(label,MenuTimber>=4?"Hammer   Chest for 4 timber":
                count+Have("timber")>=4?"F   Take timber to build a chest":"A chest needs 4 timber");
        }
        var at=dest.Site.Xz;
        if(count==0)return Towards(label,"Chest   ·   N   Resume trail",at);
        if(Mounted)return Towards(label,Supplies(dest,Flat(Walker.Position))?"E   Dismount":"Ride to camp",at,count);
        if(b.State.Leader!=PlayerId && !Accessible(me,CompanionPack(b)))
            return Towards(label,"Approach "+b.Name,b.Pos,count);
        if(b.State.Leader!=PlayerId && !Supplies(dest,b.Pos))return Towards(label,"J   Lead to camp",at,count);
        if(Supplies(dest,Flat(Walker.Position))){
            if(!Accessible(me,CompanionPack(b)))return Towards(label,"Approach "+b.Name,b.Pos,count);
            if(!Supplies(dest,b.Pos))return Towards(label,"Bring pack to chest",at,count);
            if(UnloadProblem(me,CompanionPack(b))!=null)return new(label,"Make room in storage",at,count);
            return new(label,"Face "+b.Name+"   ·   T   Unload",b.Pos,count);
        }
        return Towards(label,"Lead to camp",at,count);
    }

    TrailCue OnTrail(Beast b){
        var a=b.State;
        int load=WoodLoad(b);
        int space=(Cargo.Capacity(a.Pack.Gear,a)-Cargo.Weight(a.Pack.Items))/Cargo.Mass("timber");
        bool harness=a.Pack.Gear=="harness";
        var logs=AvailableSupply("timber",false);
        int next=logs==null?0:TimberYield(logs);
        // Saddle capacity is usually less than a full inland run. Never
        // encourage another cut if the equipped pack cannot carry the bundle.
        string title=harness?$"{b.Name}   ·   {load} / {Cargo.Haul}":$"{b.Name}   ·   {load} timber";
        int meter=harness?load:-1;
        if(Have("timber")>0){
            if(space==0)return new(title,"F   Make room in the pack",b.Pos,meter);
            if(Mounted)return new(title,"T   Stow timber in the saddle",null,meter);
            if(!Accessible(me,CompanionPack(b)))return Towards(title,"Approach "+b.Name,b.Pos,meter);
            return new(title,"Face "+b.Name+"   ·   T   Load timber",b.Pos,meter);
        }
        if(load>0){
            if(Mounted && NearbyChestCount>0)
                return new(title,"E   Dismount to unload",NearestChestPosition,meter);
            if(!Mounted && Accessible(me,CompanionPack(b)) && UnloadProblem(me,CompanionPack(b))==null)
                return new(title,"Face "+b.Name+"   ·   T   Unload",b.Pos,meter);
            if(load>=Cargo.Haul || logs==null || space<next || a.Leader!=PlayerId&&!Mounted)
                return ReturnToCamp(b,load,FindChest(trailChestId));
        }
        if(logs==null)return new(title,"No inland trees ready   ·   N   Camp",null,meter);
        if(space<next)return new(title,"F   Make room for 6 timber",b.Pos,meter);
        if(!Mounted && a.Leader!=PlayerId){
            if(!harness){
                if(b.Body.Position.DistanceTo(Walker.Position)>4.9f)return Towards("Ready to ride","Approach "+b.Name,b.Pos);
                return new("Ready to ride",RideIssue(a)??"E   Ride   ·   F   Open pack",b.Pos);
            }
            return Towards("Ready to haul","J   Call "+b.Name,b.Pos);
        }
        if(!Mounted && Have("axe")==0)return AxeAdvice();
        var target=Xz(logs);
        if(Mounted && Flat(Walker.Position).DistanceTo(target)<6)return new(title,"E   Dismount to chop trees",target,meter);
        return Towards(title,Mounted?"Ride to trees":"Next tree",target,meter);
    }

    TrailCue AxeAdvice(){
        const string title="A flint axe";
        if(CraftCount("axe")>0)return new(title,"F   Take the axe from a chest");
        if(CraftCount("wood")==0)return Supply(title,"E   Driftwood","wood");
        if(CraftCount("stone")==0)return Supply(title,"E   Flint","stone");
        return new(title,"C   Double-click the flint axe");
    }

    internal TrailCue SurvivalAdvice(){
        if(Wilderness)return new("","");
        if(Mode==Tool.Level)return new("Leveling","Drag to flatten     ·     Q   Put away");
        if(HeldItem=="hammer")return new("Building","Right click   Pieces     ·     Q   Put away");
        var b=TrailMate();
        var a=b?.State;
        if(TrackingCamp){
            var chest=FindChest(trailChestId);
            if(Have("timber")==0)return ReturnToCamp(b,WoodLoad(b),chest);
            // N is an explicit request for a route, even if a bundle is still
            // in the player's hands. Do not advertise T unload while it loads.
            if(!Supplies(chest,Flat(Walker.Position)) || a?.Pack.Gear==null)
                return Towards("Back to camp","Chest   ·   N   Resume trail",chest.Site.Xz);
        }
        if(!Mounted){
            var wild=subject??herd.Find(t=>t.State.Trait==null &&
                (t.State.Visitor==PlayerId || t.State.Mood=="resting"&&t.Pos.DistanceTo(Flat(Walker.Position))<=18));
            if(wild!=null && wild.State.Trait==null){
                var advice=WildAdvice(wild);
                if(Have("bloom")==0 && (wild.State.Trust>0 || wild.State.Mood=="resting" && wild.State.Guard>=WatchSeconds))
                    return Supply(advice.Item1,"E   Sunbloom","bloom");
                return new(advice.Item1,advice.Item2);
            }
            if(HeldItem=="pipe" && subject==null && Have("dart")>0){
                var pipe=PipeAdvice();return new(pipe.Item1,pipe.Item2);
            }
        }
        bool nearby=b!=null && (Mounted || subject==b || a.Leader==PlayerId || Walker.Position.DistanceTo(b.Body.Position)<=PackReach);
        if(nearby && !Mounted && a.Pack.Gear==null){
            if(Have("saddle")>0)return new("Ready to ride","F   Fit the saddle on "+b.Name,b.Pos);
            if(Have("harness")>0)return new("Ready to haul","F   Fit the harness on "+b.Name,b.Pos);
            if(CraftCount("reed")<PlanFor("harness").Cost["reed"])return Supply("Harness or saddle","E   Reed fiber","reed");
            return new("Harness or saddle","C   Craft a pack harness");
        }
        if(nearby && a.Pack.Gear!=null && (WoodLoad(b)>0 || Have("timber")>0))return OnTrail(b);
        if(!Mounted && Have("axe")==0)return AxeAdvice();
        var nearest=NearestChestPosition;
        bool roof=Stock.Parts.Any(p=>p.Site.Kind is Piece.Shelter or Piece.Roof);
        if(!Mounted && (!roof || nearest==null) && (b==null || a.Leader!=PlayerId)){
            if(nearest==null && MenuTimber>=4)return new("Choose a campsite","Hammer   Chest on dry ground");
            if(!roof && MenuTimber>=8)return new("A roof overhead","Hammer   Choose a shelter or pieces");
            if(nearest!=null && Have("timber")>0)return NearbyChestCount==0?
                Towards("A roof overhead","Return to chest",nearest.Value):new("A roof overhead","F   Open chest   ·   T   Store timber",nearest);
            return Supply(nearest!=null?$"Shelter   {MenuTimber} / 8":"Shore timber","Equip axe   ·   Left click","timber",true);
        }
        if(TameCount==0){
            if(herd.All(t=>Dead(t.State.Id)))return new("The herd is gone","H   World & co-op   ·   Another coast");
            if(Have("pipe")>0&&Have("dart")>0)return new("The meadow herd",SlotNumber("pipe") is int key?
                key+"   Ready pipe   ·   Keep a Sunbloom":"Tab   Drag the pipe to your hotbar");
            if(Have("bloom")==0)return Supply("The meadow herd","E   Sunbloom","bloom");
            return new("The meadow herd","Walk north   ·   Stop 4–6 m away");
        }
        if(Stock.LargestHaul>=Cargo.Haul && !Mounted && (NearbyChestCount>0 || !nearby))
            return new("Timber run complete",$"Best delivery   ·   {Stock.LargestHaul} timber",null,Stock.LargestHaul);
        if(b!=null && !nearby)return Towards("The timber run","Find "+b.Name,b.Pos);
        if(a?.Pack.Gear!=null){
            if(!Mounted && a.Pack.Gear!="saddle" && Have("saddle")>0 && subject==b)
                return new("Ready to ride","F   Fit the saddle on "+b.Name,b.Pos);
            return OnTrail(b);
        }
        return new("The timber run","Equip a tame   ·   H then J   Notes");
    }
}
