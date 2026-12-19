using Godot;

public partial class Expedition {
    public const int GroupRange=18;

    public void OrderGroup(){
        if(Mode==Tool.Explore)Issue(new Operation("group",WorldId));
    }

    int CountFollowers(string leader){
        if(leader==null)return 0;
        int n=!Survival && LeaderId==leader?1:0;
        foreach(var b in herd)if(b.State.Leader==leader)n++;
        return n;
    }

    void SetBrackenLeader(string leader){
        LeaderId=leader;Blocked=false;
        ResetFollower(DinoId);
    }

    // The whistle can be heard around a corner. An existing order stays
    // cancelable even if the follower is now stranded beyond hearing range.
    bool RespondsToGroup(Member u,Beast b,bool stop,out bool distant){
        distant=false;
        var a=b?.State;
        if(a==null){
            if(Survival||SeatId!=null||Down(DinoId))return false;
        }else if(a.Trait==null||a.Rider!=null||Down(a.Id))return false;
        var leader=a==null?LeaderId:a.Leader;
        if(stop)return leader==u.Id;
        if(leader!=null || a!=null && a.Mood!="wait")return false;
        var pos=b==null?Flat(Dino.Position):b.Pos;
        distant=pos.DistanceSquaredTo(Flat(u.Body.Position))>GroupRange*GroupRange;
        return !distant;
    }

    public int CallableCount {
        get {
            if(me==null)return 0;
            int n=RespondsToGroup(me,null,false,out _)?1:0;
            foreach(var b in herd)if(RespondsToGroup(me,b,false,out _))n++;
            return n;
        }
    }

    string GroupAction(Member u,Operation op,out string note){
        note=null;
        if(op.Id!=WorldId)return "This order belongs to another coast";
        // Resolve the toggle and all recipients together on the host. The
        // normal sequence receipt makes a retried call harmless.
        bool stop=CountFollowers(u.Id)>0;
        string leader=stop?null:u.Id;
        int changed=0;
        if(RespondsToGroup(u,null,stop,out bool far)){
            SetBrackenLeader(leader);
            changed++;
        }
        int distant=far?1:0;
        foreach(var b in herd){
            if(RespondsToGroup(u,b,stop,out far)){
                b.State.Leader=leader;
                b.State.Mood=stop?"wait":"follow";
                ResetFollower(b.State.Id);
                changed++;
            }else if(far)distant++;
        }
        if(changed==0)return distant>0?$"Move within {GroupRange} m to call a tame":"No available tames nearby";
        note=(stop?"Waiting":"Following you")+"   ·   "+changed+(changed==1?" tame":" tames");
        if(distant>0)note+="   ·   "+distant+" out of range";
        return null;
    }
}
