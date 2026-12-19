using Godot;
using System;
using System.Threading.Tasks;

public partial class Expedition {
    public async Task<int> CheckGroupOrders(){
        if(!IsTesting)throw new InvalidOperationException("Group checks require a disposable coast");
        int n=0;
        void Check(bool ok,string label){Expect(ok,label);n++;}
        void Whistle(){
            foreach(bool down in new[]{true,false}){
                using var key=new InputEventKey{Keycode=Key.J,PhysicalKeycode=Key.J,ShiftPressed=true,Pressed=down};
                Input.ParseInputEvent(key);Input.FlushBufferedEvents();
            }
        }
        void Place(Beast b,float x){
            b.Body.Position=Surface(Flat(Walker.Position)+new Vector2(x,0),.05f);
            b.State.Pos=new(b.Body.Position);
        }
        SetPause(false);Rebuild(417,true);await Step(6);
        var call=new Operation("group",WorldId);
        Check(CallableCount==0 && Execute(me,call,out _)!=null && CountFollowers(PlayerId)==0,
            "No group call can recruit a wild herd");
        var ochre=herd[0];var tide=herd[1];var birch=herd[2];var sorrel=herd[3];
        FinishTame(ochre,"Contented");FinishTame(tide,"Resilient");FinishTame(birch,"Contented");
        Place(ochre,3);Place(tide,GroupRange);Place(birch,GroupRange+.1f);Place(sorrel,-4);
        Check(CallableCount==2 && Execute(me,call with {Id=RecordFormat.Id()},out _)!=null &&
            CountFollowers(PlayerId)==0,"An order from another world cannot call local tames");
        Whistle();
        Check(CountFollowers(PlayerId)==2 && ochre.State.Leader==PlayerId && tide.State.Leader==PlayerId &&
            birch.State.Leader==null && sorrel.State.Leader==null && Notice.Contains("out of range"),
            "Shift+J calls waiting tames at 18 m, reports a miss at 18.1 m and ignores nearby wildlife");
        Check(ApplyCommand(me,call with {Seq=localSeq}).Ok && CountFollowers(PlayerId)==2,
            "Replaying a group command cannot toggle the group twice");
        var other=MakeVisitor(RecordFormat.Id());
        other.Body.Position=Surface(new(0,10),.05f);
        Place(birch,-7);
        Check(Execute(other,call,out _)==null && birch.State.Leader==other.Id && CountFollowers(PlayerId)==2,
            "A friend's whistle only recruits idle animals");
        Place(tide,GroupRange+3);Whistle();
        Check(CountFollowers(PlayerId)==0 && tide.State.Mood=="wait" && ochre.State.Mood=="wait" &&
            birch.State.Leader==other.Id,"A stop reaches the caller's stragglers without stopping a friend's follower");

        Place(tide,7);
        foreach(string stage in new[]{"critical","stable","dead"}){
            Danger.Wounds[tide.State.Id]=new Wound{Stage=stage,Hp=stage=="stable"?20:0,Until=Seconds+20};
            Whistle();
            Check(CountFollowers(PlayerId)==1 && ochre.State.Leader==PlayerId && tide.State.Leader==null &&
                RecordFormat.Valid(Snapshot()),"Group orders skip a "+stage+" tame and keep the world valid");
            Whistle();
        }
        Danger.Wounds.Remove(tide.State.Id);
        ochre.State.Pack.Gear="saddle";
        Check(Seat(me,true,ochre)==null,"Boarded the earned saddle for mounted orders");
        Whistle();
        Check(RideHerd(me)==ochre && CountFollowers(PlayerId)==1 && tide.State.Leader==PlayerId &&
            RecordFormat.Valid(Snapshot()),"A mounted whistle targets the player and leaves the mount under direct control");
        Check(Seat(me,false)==null && tide.State.Leader==PlayerId,"Followers stay with the player across dismount");
        Whistle();
        Check(CountFollowers(PlayerId)==0 && CountFollowers(other.Id)==1,"Stopping on foot preserves the other player's order");

        Rebuild(417);await Step(5);
        ochre=herd[0];FinishTame(ochre,"Contented");Place(ochre,-4);
        Whistle();
        Check(Following && CountFollowers(PlayerId)==2 && RecordFormat.Valid(Snapshot()),
            "Bracken and an earned tame answer one Sandbox whistle");
        Whistle();
        Check(!Following && CountFollowers(PlayerId)==0 && !Blocked,"Sandbox stop clears both follow orders");
        return n;
    }
}
