using Godot;
using System;
using System.Linq;
using static System.MathF;
using static CoastKit;

public partial class Expedition {
    Patch plant;
    Beast subject;
    public HerdPose Inspected=>subject?.State;
    public int TameCount=>herd.Count(b=>b.State.Trait!=null);
    public string FieldGoal {
        get{
            if(Mounted)return Goal;
            if(subject?.State.Trait!=null)return "F   Ask "+subject.Name+" to follow or wait";
            var watching=subject??herd.Find(b=>b.Body.Position.DistanceSquaredTo(Walker.Position)<100 &&
                (b.State.Mood=="resting"||b.State.Visitor==PlayerId||b.State.BackOff));
            if(watching?.State.Mood=="resting")return "Stay near the sleeping Parasaur";
            if(watching?.State.Visitor==PlayerId)return "Let "+watching.Name+" come to you";
            if(watching?.State.BackOff==true)return "Step back and give it space";
            if(TameCount!=0)return TameCount==4?"All four companions are tame":TameCount+" of 4 tame   ·   F   Follow or wait";
            if(Have("bloom")==0)return "Gather yellow Sunblooms with E";
            if(Walker.Position.Z>-3)return "Follow the trail north past camp";
            return "Walk up and stop 4–6 m away";
        }
    }
    void ClearSelection(){plant=null;subject=null;}
    void MeadowKey(bool cancel){
        if(Mode!=Tool.Explore||Mounted)return;
        if(subject==null){Tell("Face a wild Parasaur");return;}
        Issue(new Operation(cancel?"abandon":"dart",subject.State.Id,AimYaw:yaw));
    }
    bool CommandCompanion(){
        if(subject==null)return false;
        if(subject.State.Trait==null)return false;
        Issue(new Operation(subject.State.Leader==PlayerId?"stay":"lead",subject.State.Id));return true;
    }
    bool UseMeadow(){
        if(plant!=null)Issue(new Operation("gather",plant.Id));
        else if(subject?.State.Trait!=null)Tell(subject.Name+" needs a saddle   ·   F   Follow or wait");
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
            var low=patch.Kind is "wood" or "stone";
            var target=obj.Position+Vector3.Up*(low?.23f:.57f);
            if(obj.Position.DistanceTo(Walker.Position)>Reach || !Hits(target,low?.74f:.89f,out float score))continue;
            if(!Sight(me,target))continue;
            plant=patch;best=score;
        }
        foreach(var b in herd){
            var a=b.State;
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
            Hint=plant.Kind=="poppy"&&Have("knife")==0?"Duskbell   ·   B   Make a flint knife":"E   Gather "+item.Label+"   × "+item.Yield;
            Tip="B   Satchel and recipes";return true;
        }
        if(subject==null)return false;
        var s=subject.State;
        if(s.Trait==null && subject.Pos.DistanceTo(Flat(Walker.Position))>OfferMax && DinoDistance<4.4f && Have("pipe")==0){subject=null;return false;}
        float d=Flat(Walker.Position).DistanceTo(subject.Pos);
        if(s.Trait!=null){
            Hint=s.Leader==PlayerId?"F   Wait here":"F   Follow me";
            Tip="E   Saddle required";return true;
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
            else if(Have("pipe")>0&&Have("dart")>0)Tip=d is >=ShotMin and <=ShotMax?"T   Fire sleep dart":"Dart range   ·   5–14 m";
        }
        if(Tip.Length==0)Tip="B   Taming notes";
        return true;
    }
}
