using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

// Uses a normal coast plus deliberately positioned sight lines. The long
// solo/guest field routes are separate process tests in Tools.
public partial class Expedition {
    public async Task<int> CheckSafety(){
        if(!IsTesting)throw new InvalidOperationException();
        int n=0;
        void Check(bool ok,string label){
            if(!ok)throw new InvalidOperationException(label+" | "+Notice);
            n++;GD.Print("PASS  "+label);
        }
        async Task Wait(int frames){
            while(frames-->0)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
        }
        foreach(int seed in new[]{417,932}){
            Rebuild(seed);await Wait(6);
            var original=Stock.TimberLeft;
            Check(BagWeight==0&&TameCount==0&&field.Spots.Any(s=>s.Kind=="reed"&&s.Z< -23)&&
                field.Spots.Any(s=>s.Kind=="bloom"&&s.Z< -23),"Seed "+seed+" has first-aid materials north of camp");
            FixtureEquip("hoe",6);
            Issue(new Operation("level",X:-6,Z:5));
            FixtureEquip("hammer");
            Issue(new Operation("place",Kind:Piece.Shelter,X:-6,Z:5));
            Check(Stock.Sheltered(new(-6,5))&&Stock.TimberLeft==original-8&&Land.CaptureEdits().Count>0,
                "Seed "+seed+" permits leveling and building shelter with starting stock");
            var shelter=Stock.Parts.Single(p=>p.Site.Kind==Piece.Shelter);
            Issue(ForPiece("remove",shelter));
            Check(Stock.TimberLeft==original,"Shelter can be moved for a complete refund");
        }
        Rebuild(417);await Wait(6);
        var initial=Hunt.Id;
        // Move on the far side of the trail while the hunter is facing inland.
        var p=new Vector2(Land.Trail(-49),-49);
        hunter.Position=Surface(p+new Vector2(7,0),.03f);
        Hunt.Angle=-Mathf.Pi/2;Hunt.RoamGoal=new Point(Surface(p+new Vector2(11,0)));
        Walker.Position=Surface(p+new Vector2(-2,2),.05f);
        SetCamera(0,0);Input.ActionPress("walk_w");
        await Wait(55);Input.ActionRelease("walk_w");await Wait(8);
        Check(Walker.Position.Z< -50&&Hunt.Mode=="patrol"&&Hunt.Target==null&&Hunt.Id==initial,
            "Walking past the hunter's blind side can avoid an encounter entirely");
        var b=herd[0];
        ReadyTrial();
        await Wait(8);
        Check(Hunt.Mode=="warning","Moving into view risks detection");
        State("distracted",20);
        var w=new Wound();Danger.Wounds[b.State.Id]=w;
        Collapse(hunters[0],b.State.Id,w);
        Hunt.Target=null;State("distracted",20);
        hunter.Position=Surface(new(Land.Trail(-62),-62),.05f);
        Walker.Position=Surface(b.Pos+new Vector2(.5f,2),.04f);
        Walker.Velocity=Vector3.Zero;
        await Wait(3);
        Issue(new Operation("treat",b.State.Id));await Wait(12);
        Check(Danger.Aid.Count==1,"Treatment starts with supplies still in the satchel");
        hunter.Position=Surface(b.Pos+new Vector2(0,-5),.04f);await Wait(3);
        Check(Danger.Aid.Count==0&&w.Stage=="critical"&&Have("bloom")==3&&Have("reed")==3,
            "A returning hunter interrupts aid without spending either material");
        double before=w.Until;
        Bite(hunters[0],b.State.Id);
        Check(before-w.Until==35&&w.Stage=="critical","A hit on a critical tame takes 35 seconds off the deadline");
        hunter.Position=Surface(new(Land.Trail(-62),-62),.05f);
        Issue(new Operation("treat",b.State.Id));await Wait(3);
        Check(Danger.Aid.Count==1,"A second treatment can start once clear");
        w.Until=Danger.Aid[0].Until;
        await Wait(125);
        Check(w.Stage=="dead"&&Have("bloom")==3&&Have("reed")==3&&Danger.Aid.Count==0&&Danger.Caches.Count==1,
            "Expiry wins a tie with treatment, without duplicate losses or a medical cost");
        Rebuild(417);await Wait(4);
        Check(Seat(me,true)==null,"Rider boards Bracken");
        var injury=new Wound();Danger.Wounds[DinoId]=injury;
        Collapse(hunters[0],DinoId,injury);
        Check(!Mounted&&SeatId==null&&Walker.CollisionLayer==8&&DinoDistance>1.27f&&
            RecordFormat.Valid(CaptureFrame()),"A collapsed mount releases its rider to a clear spot");
        return n;
    }
}
