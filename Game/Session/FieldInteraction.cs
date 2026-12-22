using System.Collections.Generic;
using Godot;
using System;
using System.Linq;
using static System.MathF;
using static CoastKit;

public partial class Expedition {
    Patch plant;
    readonly System.Collections.Generic.List<long> nearbyTrees=new();
    Beast subject;
    public HerdPose Inspected=>subject?.State;
    public int TameCount=>herd.Count(b=>b.State.Trait!=null&&!Dead(b.State.Id));
    public string FieldGoal=>FieldAdvice().Goal;
    internal (string Heading,string Goal) FieldAdvice(){
        if(Survival){var trail=SurvivalAdvice();return (trail.Heading,trail.Goal);}
        bool hauling=TameCount>0||Have("axe")>0||Have("timber")>0;
        return (hauling?"The timber run":Mounted?"First crossing":"The meadow herd",SandboxGoal);
    }
    string SandboxGoal {
        get{
            if(Mounted)return "F   Pack    ·    E   Dismount";
            if(BagWeight>Cargo.Limit)return "Heavy load   ·   F   Move cargo";
            if(subject?.State.Trait!=null)return subject.State.Pack.Gear==null?"F   Fit "+subject.Name+" with gear":"J   Ask "+subject.Name+" to follow or wait";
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
                return Walker.Position.Z>-39?"Follow the trail north for timber":"Left-click with axe   ·   F   Load";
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
        if(a.Trust==0 && Have("bloom")>0){
            var gap=Flat(Walker.Position).DistanceTo(beast.Pos);
            if(gap<OfferMin || gap>OfferMax)return ("The meadow herd","Stop 4–6 m away   ·   "+Mathf.RoundToInt(gap)+" m now");
            return ("The meadow herd","E   Offer a Sunbloom and stand still");
        }
        if(a.Trust>0 || a.BackOff)return ("Trust   "+a.Trust+" / 3",a.BackOff?"Step back to 4–6 m":
            Have("bloom")==0?"Gather a yellow Sunbloom":a.Mood is "alert" or "flee"?"Give the herd time to settle":"Offer another Sunbloom with E");
        return ("The meadow herd",Have("bloom")>0?"Offer three Sunblooms, one at a time":"H then J   Sunblooms or sleep darts");
    }
    string RideIssue(HerdPose a){
        if(Impaired(a.Id))return "Wait until the wound heals";
        if(BagWeight+Cargo.Weight(a.Pack.Items)>Cargo.Capacity("saddle",a))return "Lighten the load to ride";
        return null;
    }
    void ClearSelection(){plant=null;subject=null;recoveryTarget=null;}
    void CancelFeeding(){
        if(Mode!=Tool.Explore||Mounted)return;
        if(subject==null){Tell("Face a wild Parasaur");return;}
        Issue(new Operation("abandon",subject.State.Id,AimYaw:yaw));
    }
    bool CommandCompanion(){
        // Building targets ground rather than animals. Resolve an explicit
        // whistle against the same head and torso bounds as ordinary play.
        var target=subject;
        if(Mode!=Tool.Explore){
            var origin=Camera.Position;var dir=-Camera.Basis.Z;
            using var ray=PhysicsRayQueryParameters3D.Create(origin,origin+dir*17,23u);
            var hit=GetWorld3D().DirectSpaceState.IntersectRay(ray);
            float reach=hit.Count>0?origin.DistanceTo((Vector3)hit["position"])+.05f:17.05f;
            TargetMeadow(origin,dir,reach,true);
            target=subject;subject=null;
        }
        if(target?.State.Trait==null)return false;
        Issue(new Operation(target.State.Leader==PlayerId?"stay":"lead",target.State.Id));return true;
    }
    bool UseMeadow(){
        if(plant?.Kind=="timber")return true;
        if(plant!=null)Issue(new Operation("gather",plant.Id));
        else if(subject?.State.Trait!=null)Issue(new Operation("mount",subject.State.Id));
        else if(subject!=null)Issue(new Operation("offer",subject.State.Id));
        else return false;
        return true;
    }
    bool TargetMeadow(Vector3 eye,Vector3 aim,float reach,bool whistle=false){
        if(!whistle&&Mode!=Tool.Explore)return false;
        float best=float.PositiveInfinity;
        bool Hits(Vector3 p,float radius,out float score) {
            var diff=p-eye;
            float t=diff.Dot(aim);
            float miss=diff.DistanceTo(aim*t);
            score=miss/radius+t*.028f;
            return t>0 && t<reach+radius+.32f && miss<radius && score<best;
        }
        if(!whistle)Trees.NearbyTrees(Walker.Position,Reach,nearbyTrees);
        if(!whistle)foreach(long i in nearbyTrees){
            var pos=Trees.TreePose(i).Origin;
            if(pos.DistanceSquaredTo(Walker.Position)>Reach*Reach)continue;
            if(!Hits(pos+Vector3.Up,shoulder?1.08f:.85f,out float score)||!TreeSight(me,pos))continue;
            var trunk=ForestTree(i);
            if(!Harvestable(trunk))continue;
            plant=trunk;best=score;
        }
        void Consider(Patch patch,ForageArt obj){
            if(!obj.Gatherable || obj.Position.DistanceTo(Walker.Position)>Reach)return;
            var low=patch.Kind is "wood" or "stone" or "timber";
            var target=obj.Position+Vector3.Up*(patch.Kind=="timber"?.85f:low?.23f:.57f);
            if(!Hits(target,patch.Kind=="timber"?1.19f:low?.74f:.89f,out float score)||!Sight(me,target))return;
            plant=patch;best=score;
        }
        if(!whistle){
            for(int i=0;i<patchArt.Count;i++)Consider(field.Spots[i],patchArt[i]);
            foreach(var sites in _forage.Values)
                foreach(var (spot,art) in sites)Consider(SupplyState(spot),art);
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
        if(whistle)return subject!=null;
        if(plant!=null){
            var item=Materials[plant.Kind];
            if(plant.Kind=="timber"){
                int count=TimberYield(plant);
                Hint=Have("axe")==0?(!Wilderness && Known("axe")?"Tree   ·   C   Make a flint axe":"Tree   ·   Needs a flint axe"):
                    HeldItem=="axe"?$"Hold left click   Chop +{count} timber   ·   {4-plant.Cuts} hits left":
                    "Tree   ·   Equip your flint axe";
                if(Wilderness)return true;
                Tip=Survival&&TameCount==0?"Hammer   Build    ·    H then J   Field notes":Survival?"Face your tame   ·   T   Load timber":"F   Load a nearby pack";return true;
            }
            Hint="E   Gather "+item.Label+"   × "+item.Yield;
            if(!Wilderness)Tip="Tab   Inventory     ·     C   Crafting";
            return true;
        }
        if(subject==null)return false;
        var s=subject.State;
        if(!Survival && s.Trait==null && subject.Pos.DistanceTo(Flat(Walker.Position))>OfferMax && DinoDistance<4.4f && Have("pipe")==0){subject=null;return false;}
        float d=Flat(Walker.Position).DistanceTo(subject.Pos);
        if(s.Trait!=null){
            if(s.Rider!=null){Hint=subject.Name+" has a rider";return true;}
            Hint=s.Leader==PlayerId?"J   Wait here":"J   Follow me";
            float range=Walker.Position.DistanceTo(subject.Body.Position);
            if(range<=4.9f&&s.Pack.Gear=="saddle")Hint=(RideIssue(s)??"E   Ride")+"     ·     "+Hint;
            if(range<=PackReach)Tip="F   Gear and cargo";
            else if(!Wilderness)Tip="Approach for gear and cargo";
            return true;
        }
        if(Wilderness){
            // Show only the current affordance. Trust, quality, distance and
            // the sleep timer are already visible in the inspection panel.
            Hint=s.Mood switch {
                "resting" when d>WatchDistance=>"",
                "resting" when s.Guard<WatchSeconds=>"Keeping watch",
                "resting"=>Have("bloom")>0?"E   Feed Sunbloom":"Requires Sunbloom",
                "approach"=>s.Visitor==PlayerId?"Offering Sunbloom":"A friend is offering food",
                "flee" or "alert"=>"",
                _ when s.BackOff || d<OfferMin || d>OfferMax=>"",
                _=>Have("bloom")>0?"E   Offer Sunbloom   ·   "+Have("bloom")+" left":"Requires Sunbloom"
            };
            if(s.Trust>0 || s.Visitor!=null)Tip="G   End feeding";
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
