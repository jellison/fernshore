using System.Collections.Generic;
using Godot;
using System;
using System.Linq;
using static System.MathF;
using static CoastKit;

public partial class Expedition {
    Patch plant;
    Beast subject;
    public HerdPose Inspected=>subject?.State;
    public int TameCount=>herd.Count(b=>b.State.Trait!=null&&!Dead(b.State.Id));
    public string FieldGoal=>FieldAdvice().Goal;
    internal (string Heading,string Goal) FieldAdvice(){
        if(Survival)return SurvivalAdvice();
        bool hauling=TameCount>0||Have("axe")>0||Have("timber")>0;
        return (hauling?"The timber run":Mounted?"First crossing":"The meadow herd",SandboxGoal);
    }
    string SandboxGoal {
        get{
            if(Mounted)return "F   Pack    ·    E   Dismount";
            if(BagWeight>Cargo.Limit)return "Heavy load   ·   F   Move cargo";
            if(subject?.State.Trait!=null)return subject.State.Pack.Gear==null?"F   Fit "+subject.Name+" with gear":"Q   Ask "+subject.Name+" to follow or wait";
            var watching=subject??herd.Find(b=>b.Body.Position.DistanceSquaredTo(Walker.Position)<100 &&
                (b.State.Mood=="resting"||b.State.Visitor==PlayerId||b.State.BackOff));
            if(watching?.State.Mood=="resting")return "Stay near the sleeping Parasaur";
            if(watching?.State.Visitor==PlayerId)return "Let "+watching.Name+" come to you";
            if(watching?.State.BackOff==true)return "Step back and give it space";
            if(HeldItem=="pipe")return Have("dart")==0?"C   Make a sleep dart":"Aim for the body   ·   5–14 m";
            if(Stock.Delivered>=Cargo.Haul)return "Timber delivered   ·   Expand camp";
            if(Have("timber")>0)return AtStockpile?"Tab   Store your timber":"F   Load a pack or walk home";
            if(herd.Any(b=>b.State.Pack.Items.GetValueOrDefault("timber")>=Cargo.Haul)||
               brackenPack.Items.GetValueOrDefault("timber")>=Cargo.Haul)return AtStockpile?"F   Unload at the timber stack":"Lead the load south to camp";
            if(TameCount!=0){
                if(Have("axe")==0)return "C   Make a flint axe for timber";
                if(!herd.Any(b=>b.State.Pack.Gear!=null))return "F   Fit gear beside a tame";
                return Walker.Position.Z>-39?"Follow the trail north for timber":"Use E on fallen logs   ·   F   Load";
            }
            if(Have("bloom")==0)return "Gather yellow Sunblooms with E";
            if(Walker.Position.Z>-3)return "Follow the trail north past camp";
            return "Walk up and stop 4–6 m away";
        }
    }
    static readonly string[] directions={"N","NE","E","SE","S","SW","W","NW"};
    internal static string CompassPoint(int eighths)=>directions[(eighths%8+8)%8];
    string BearingTo(Vector2 at){
        var delta=at-Flat(Walker.Position);
        if(delta.LengthSquared()<1)return "here";
        return Mathf.RoundToInt(delta.Length())+" m "+CompassPoint(Mathf.RoundToInt(Vector2.Up.AngleTo(delta)*4/Mathf.Pi));
    }
    // Guide the player to supplies that are actually available. A cut trunk
    // or a patch hidden under a new building must never be a destination.
    string FindSupply(string kind,string action,bool shore=false){
        Patch closest=null;
        float best=float.PositiveInfinity;
        var here=Flat(Walker.Position);
        for(int i=0;i<patchArt.Count;i++){
            var p=field.Spots[i];
            if(p.Kind!=kind || shore&&!p.Shore || !patchArt[i].Visible || p.Ready>Seconds)continue;
            float d=Xz(p).DistanceSquaredTo(here);
            if(d>=best)continue;
            closest=p;best=d;
        }
        if(closest==null)return shore?"Look for fallen logs inland":action;
        return action+"   ·   "+BearingTo(Xz(closest));
    }
    (string,string) PipeAdvice()=>("Reed pipe",Have("dart")==0?"C   Make a sleep dart":$"Aim for the body   ·   {ShotMin}–{ShotMax} m");
    (string,string) WildAdvice(Beast beast){
        var a=beast.State;
        if(a.Mood=="resting"){
            string watch=a.Guard<WatchSeconds?$"Guard within 4 m   ·   {(int)a.Guard} / {WatchSeconds} s":
                Have("bloom")>0?"E   Feed one Sunbloom":"Gather a yellow Sunbloom";
            return ("Wakes in "+Mathf.CeilToInt(a.Timer)+" s",watch);
        }
        if(a.Visitor==PlayerId)return ("Building trust","Hold still until "+beast.Name+" eats");
        if(a.Visitor!=null)return ("Building trust","Give your friend room to feed");
        if(a.Trust==0 && HeldItem=="pipe")return PipeAdvice();
        if(a.Trust>0 || a.BackOff)return ("Trust   "+a.Trust+" / 3",a.BackOff?"Step back to 4–6 m":
            Have("bloom")==0?"Gather a yellow Sunbloom":a.Mood is "alert" or "flee"?"Give the herd time to settle":"Offer another Sunbloom with E");
        return ("The meadow herd",Have("bloom")>0?"Offer three Sunblooms, one at a time":"H then J   Sunblooms or sleep darts");
    }
    (string,string) ReturnAdvice(Beast b){
        const string title="Back to camp";
        if(NearestChestPosition is not {} chest){
            if(Mounted)return (title,"E   Dismount to build a chest");
            return (title,MenuTimber>=4?"B   Place a chest on dry ground":"A chest needs 4 timber in your bag");
        }
        if(Mounted)return (title,(NearbyChestCount>0?"E   Dismount by chest":"Ride to chest")+"   ·   "+BearingTo(chest));
        if(b.Body.Position.DistanceTo(Walker.Position)>PackReach && b.State.Leader!=PlayerId)
            return (title,"Approach "+b.Name+"   ·   "+BearingTo(b.Pos));
        if(NearbyChestCount>0 && b.Body.Position.DistanceTo(Walker.Position)<=PackReach){
            if(UnloadProblem(me,CompanionPack(b))==null)return (title,"F   Open pack and click Unload");
            if(b.Pos.DistanceTo(chest)<=StorageReach)return (title,"Make room in nearby chests");
        }
        string action=b.State.Pack.Gear=="saddle" && RideIssue(b.State)==null?"E   Ride to chest":
            b.State.Leader==PlayerId?"Lead "+b.Name+" to chest":"Q   Lead to chest";
        return (title,action+"   ·   "+BearingTo(chest));
    }
    string RideIssue(HerdPose a){
        if(Impaired(a.Id))return "Wait until the wound heals";
        if(BagWeight+Cargo.Weight(a.Pack.Items)>Cargo.Capacity("saddle",a))return "Lighten the load to ride";
        return null;
    }
    (string,string) SaddleAdvice(){
        const string title="A riding saddle";
        if(CraftCount("knife")==0)return (title,"C   Make a flint knife first");
        foreach(var (kind,amount) in PlanFor("saddle").Cost){
            int need=amount-CraftCount(kind);
            if(need>0)return (title,FindSupply(kind,$"E   Gather {need} more {Materials[kind].Label}",kind=="timber"));
        }
        return (title,"C   Double-click the saddle");
    }
    // These are suggestions derived from the live world, not saved objectives.
    // A player may befriend the herd before building, or skip a harness entirely.
    (string,string) SurvivalAdvice(){
        if(Mode!=Tool.Explore)return ("Building","B   Choose a tool   ·   Right click   Exit");
        var b=ActiveHerd;
        if(!Mounted){
            var wild=subject??herd.Find(t=>t.State.Trait==null &&
                (t.State.Visitor==PlayerId || t.State.Mood=="resting"&&t.Pos.DistanceTo(Flat(Walker.Position))<=18));
            if(wild!=null && wild.State.Trait==null)return WildAdvice(wild);
            if(HeldItem=="pipe" && subject==null && Have("dart")>0)return PipeAdvice();
        }
        var a=b?.State;
        bool available=a!=null && !Down(a.Id) && (a.Leader==null||a.Leader==PlayerId) && (a.Rider==null||Mounted);
        if(available && a.Pack.Items.GetValueOrDefault("timber")>0)
            return ReturnAdvice(b);
        if(Mounted)return ("On the trail",Have("timber")>0?"F   Transfer timber to the saddle":"E   Dismount to cut fallen logs");
        if(available && (subject==b || a.Leader==PlayerId || b.Body.Position.DistanceTo(Walker.Position)<=PackReach)){
            if(Have("saddle")>0 && a.Pack.Gear!="saddle")return ("Ready to ride","F   Fit the saddle on "+b.Name);
            if(a.Pack.Gear==null){
                if(Have("harness")>0)return ("Ready to haul","F   Fit the harness on "+b.Name);
                int fiber=PlanFor("harness").Cost["reed"];
                return ("Harness or saddle",CraftCount("reed")<fiber?
                    FindSupply("reed","E   Gather fiber from reeds"):$"C   Pack harness for {fiber} fiber");
            }
            if(Have("timber")>0)return ("The timber run","F   Open pack   ·   T   Load timber");
            if(a.Pack.Gear=="saddle"&&subject==b)return ("In the saddle",RideIssue(a)??"E   Mount "+b.Name+"   ·   F   Pack");
            if(a.Pack.Gear=="harness"&&subject==b)return ("On the trail","Q   Follow or wait   ·   F   Pack");
        }
        if(Have("axe")==0){
            if(CraftCount("axe")>0)return ("A flint axe","F   Take the axe from a chest");
            if(CraftCount("wood")==0)return ("A flint axe",FindSupply("wood","E   Gather driftwood"));
            if(CraftCount("stone")==0)return ("A flint axe",FindSupply("stone","E   Gather flint"));
            return ("A flint axe","C   Double-click the flint axe");
        }
        bool roof=Stock.Parts.Any(p=>p.Site.Kind is Piece.Shelter or Piece.Roof);
        var nearest=NearestChestPosition;
        bool chest=nearest.HasValue;
        if(!roof || !chest){
            if(!chest&&MenuTimber>=4)return ("Choose a campsite",MenuTimber>=8?
                "B   Shelter 8   ·   Chest 4 timber":"B   Place a chest on dry ground");
            if(!roof&&MenuTimber>=8)return ("A roof overhead","B   Shelter or build piece by piece");
            if(chest&&Have("timber")>0)return ("A roof overhead",NearbyChestCount==0?
                "Back to chest   ·   "+BearingTo(nearest.Value):"F   Open chest   ·   T   Store timber");
            return (chest?$"Shelter   {MenuTimber} / 8":"Shore timber",FindSupply("timber","E   Cut fallen logs",true));
        }
        if(TameCount==0){
            if(herd.All(t=>Dead(t.State.Id)))return ("The herd is gone","H   World & co-op   ·   Try another coast");
            if(Have("pipe")>0&&Have("dart")>0)return ("The meadow herd",SlotNumber("pipe") is int key?
                key+"   Ready pipe   ·   Keep a Sunbloom":"Tab   Drag the pipe to your hotbar");
            return ("The meadow herd",Have("bloom")>0?"Walk north   ·   Stop 4–6 m away":"H then J   Sunblooms or sleep darts");
        }
        if(available && a.Pack.Gear==null)return ("Harness or saddle","F   Equip a tame   ·   H then J   Notes");
        if(Stock.LargestHaul>=Cargo.Haul)return ("Timber run complete",$"Best delivery   ·   {Stock.LargestHaul} timber");
        if(available && a.Pack.Gear=="harness" && Have("saddle")==0 && a.Leader==null)return SaddleAdvice();
        return ("The timber run",Stock.LargestHaul>0?$"Best load   ·   {Stock.LargestHaul} / {Cargo.Haul} in one trip":$"Haul {Cargo.Haul} timber   ·   Take a harness north");
    }
    void ClearSelection(){plant=null;subject=null;recoveryTarget=null;}
    void CancelFeeding(){
        if(Mode!=Tool.Explore||Mounted)return;
        if(subject==null){Tell("Face a wild Parasaur");return;}
        Issue(new Operation("abandon",subject.State.Id,AimYaw:yaw));
    }
    bool CommandCompanion(){
        if(subject==null)return false;
        if(subject.State.Trait==null)return false;
        Issue(new Operation(subject.State.Leader==PlayerId?"stay":"lead",subject.State.Id));return true;
    }
    bool UseMeadow(){
        if(plant!=null)Issue(new Operation("gather",plant.Id));
        else if(subject?.State.Trait!=null)Issue(new Operation("mount",subject.State.Id));
        else if(subject!=null)Issue(new Operation("offer",subject.State.Id));
        else return false;
        return true;
    }
    bool TargetMeadow(Vector3 eye,Vector3 aim,float reach){
        if(Mode!=Tool.Explore)return false;
        float best=float.PositiveInfinity;
        bool Hits(Vector3 p,float radius,out float score) {
            var diff=p-eye;
            float t=diff.Dot(aim);
            float miss=diff.DistanceTo(aim*t);
            score=miss/radius+t*.028f;
            return t>0 && t<reach+radius+.32f && miss<radius && score<best;
        }
        for(int i=0;i<patchArt.Count;i++){
            var obj=patchArt[i];if(!obj.Visible)continue;
            var patch=field.Spots[i];
            var low=patch.Kind is "wood" or "stone" or "timber";
            var target=obj.Position+Vector3.Up*(low?.23f:.57f);
            if(obj.Position.DistanceTo(Walker.Position)>Reach || !Hits(target,patch.Kind=="timber"?1.19f:low?.74f:.89f,out float score))continue;
            if(!Sight(me,target))continue;
            plant=patch;best=score;
        }
        foreach(var b in herd){
            var a=b.State;
            if(Down(a.Id))continue;
            if(Walker.Position.DistanceTo(b.Body.Position)>17.6f)continue;
            var center=b.Body.Position+Vector3.Up*(a.Mood=="resting"?.91f:1.37f);
            var head=center-b.Body.Basis.Z*1.7f+Vector3.Up*(a.Mood switch {"graze" or "resting"=>-.45f,"alert"=>1.37f,_=>.68f});
            if(Hits(center,1.29f,out float score)||Hits(head,.87f,out score)){
                if(!Sight(me,center))continue;
                best=score;subject=b;plant=null;
            }
        }
        if(plant!=null){
            var item=Materials[plant.Kind];
            if(plant.Kind=="timber"){
                int count=TimberYield(plant);
                Hint=Have("axe")==0?(Known("axe")?"Windfall   ·   C   Make a flint axe":"Windfall   ·   Needs a flint axe"):
                    $"E   Cut {count} timber   ·   {Cargo.Kg(count*Cargo.Mass("timber"))}";
                Tip=Survival&&TameCount==0?"B   Build    ·    H then J   Field notes":"F   Load a nearby pack";return true;
            }
            Hint=plant.Kind=="poppy"&&Have("knife")==0?"Duskbell   ·   C   Make a flint knife":"E   Gather "+item.Label+"   × "+item.Yield;
            Tip="Tab   Inventory     ·     C   Crafting";return true;
        }
        if(subject==null)return false;
        var s=subject.State;
        if(!Survival && s.Trait==null && subject.Pos.DistanceTo(Flat(Walker.Position))>OfferMax && DinoDistance<4.4f && Have("pipe")==0){subject=null;return false;}
        float d=Flat(Walker.Position).DistanceTo(subject.Pos);
        if(s.Trait!=null){
            if(s.Rider!=null){Hint=subject.Name+" has a rider";return true;}
            Hint=s.Leader==PlayerId?"Q   Wait here":"Q   Follow me";
            float range=Walker.Position.DistanceTo(subject.Body.Position);
            if(range<=4.9f&&s.Pack.Gear=="saddle")Hint=(RideIssue(s)??"E   Ride")+"     ·     "+Hint;
            Tip=range>PackReach?"Approach for gear and cargo":"F   Gear and cargo";
            return true;
        }
        if(s.Mood=="resting"){
            Hint=d>WatchDistance?"Move within 4 m to keep watch":s.Guard<WatchSeconds?"Stay nearby   ·   Keep watch":
                Have("bloom")==0?"Gather a yellow Sunbloom":"E   Feed Sunbloom";
        }else{
            Hint=s.Mood switch {
                "approach"=>s.Visitor==PlayerId?"Stand still   ·   Let "+subject.Name+" approach":"A friend is offering food",
                "flee"=>"Give the herd room to settle",
                _ when s.BackOff||d<OfferMin=>"Step back to 4–6 m",
                "alert"=>"Wait for the head to lower",
                _ when d>OfferMax=>"Walk closer   ·   Stop 4–6 m away",
                _ when Have("bloom")==0=>"Find yellow Sunblooms to offer",
                _=>"E   Offer Sunbloom   ·   "+Have("bloom")+" left"
            };
            if(s.Trust>0||s.Visitor!=null)Tip="G   End feeding";
            else if(Have("pipe")>0&&Have("dart")>0)Tip=SlotNumber("pipe") is int key ? key+"   Ready reed pipe":"Tab   Drag the reed pipe onto your hotbar";
        }
        if(Tip.Length==0)Tip="H then J   Field notes";
        return true;
    }
}
