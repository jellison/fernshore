using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class Expedition {
    // These fixtures place the participants, then let physics, normal inputs,
    // attack commitment, hit detection and command receipts decide the result.
    public async Task<int> CheckDodge(){
        if(!IsTesting)throw new InvalidOperationException("Use a disposable coast");
        int passed=0;
        void Check(bool ok,string label){
            if(!ok)throw new InvalidOperationException($"{label} | {Hunt.Mode} {Hunt.Time:f2} s | {Health} HP | {Notice}");
            GD.Print("PASS  "+label);passed++;
        }
        async Task Wait(int ticks){
            while(ticks-->0)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
        }
        async Task Until(Func<bool> test,int ticks){
            while(ticks-->0&&!test())await Wait(1);
        }
        void Tap(Key key){
            foreach(bool pressed in new[]{true,false}){
                using var e=new InputEventKey {Keycode=key,PhysicalKeycode=key,Pressed=pressed};
                Input.ParseInputEvent(e);Input.FlushBufferedEvents();
            }
        }
        void FaceOff(Vector2 pos,float range){
            Walker.Position=Surface(pos,.03f);Walker.Velocity=Vector3.Zero;
            hunter.Position=Surface(pos+Vector2.Up*range,.03f);hunter.Velocity=Vector3.Zero;
            Hunt.Pos=new(hunter.Position);Hunt.Angle=Mathf.Pi;Hunt.Target=null;
            State("patrol");SetCamera(0,-.05f);
        }

        Rebuild(417);SetPause(false);await Wait(5);
        // Even if the hunter has already committed, closed timbers block impact.
        FaceOff(new(-2,-2.35f),2.95f);
        Hunt.Target=PlayerId;State("windup",Windup);
        await Until(()=>Hunt.Mode=="recover",90);
        Check(Hunt.Mode=="recover"&&!Hunt.Struck&&Health==100&&hunter.Position.Z< -3&&!See(hunters[0],Walker.Position),
            "A closed gate stops a committed lunge and shields the player");

        var trail=new Vector2(Land.Trail(-43),-43);
        FaceOff(trail,4);
        await Wait(6);
        Check(Hunt.Mode=="warning"&&Hunt.Target==PlayerId&&Health==100,
            "A stationary unarmed player in sight receives a warning before pursuit");
        Tap(Key.Home);
        Check(Flat(Walker.Position).DistanceTo(trail)<.2f,"Home cannot bypass an active warning");
        await Until(()=>Hunt.Mode=="windup",170);
        Check(Hunt.Mode=="windup"&&Walker.IsOnFloor(),"A nearby target triggers a committed windup");
        float angle=Hunt.Angle;
        await Until(()=>Hunt.Time<.16f,40);
        Input.ActionPress("walk_d");
        try{Tap(Key.Ctrl);}finally{Input.ActionRelease("walk_d");}
        float after=Stamina;
        Check(after<1&&after>0&&DodgeCooldown>0&&me.Evasion.X>0,
            "Right plus Ctrl spends stamina on a directional dodge");
        double deadline=me.NextDodge;
        Tap(Key.Ctrl);
        Check(Stamina==after&&deadline==me.NextDodge&&me.Evasion.X>0,
            "Cooldown blocks a second dodge without charging stamina");
        await Until(()=>Hunt.Mode=="recover",60);
        Check(Hunt.Mode=="recover"&&!Hunt.Struck&&Health==100&&Walker.Position.X>trail.X+1&&
              Mathf.IsEqualApprox(Hunt.Angle,angle),
            "The lunge holds its heading and misses the sidestep");
        await Wait(45);
        me.Energy=.05f;
        Tap(Key.Ctrl);
        Check(DodgeCooldown==0&&Stamina==.05f,"An exhausted player cannot dodge on credit");

        // Repeat the same approach. With no movement the player takes the hit.
        me.Bag=new(){{"stone",3},{"spear",1}};
        field=field with {Discoveries=new[]{"stone","wood","reed"}};
        FaceOff(trail,4);
        await Until(()=>Hunt.Mode=="recover",235);
        Check(Hunt.Struck&&Health>0&&Health<100,"Standing in the same path results in a bite");
        float hp=Health;
        await Wait(25);
        Check(Health==hp,"A single attack cannot deal repeated damage or immediately regenerate");
        Issue(new Operation("follow",DinoId));
        Check(Following,"Bracken is following before the fatal attack");
        await Until(()=>me.Deaths>0,600);
        Check(me.Deaths==1&&Health==100&&!Following&&Flat(Walker.Position).DistanceTo(new(0,8.3f))<3,
            "Death returns the player to camp and clears the follower order");
        var first=Danger.Caches.Single();
        Check(first.Owner==PlayerId&&first.Items["stone"]==3&&first.Items["spear"]==1&&
              Have("stone")==0&&Have("spear")==0&&Known("spear"),
            "The cache holds the dropped equipment and the player retains recipes");
        Issue(new Operation("recover",first.Id));
        Check(Have("stone")==0&&Danger.Caches.Count==1,"Distant cache retrieval is refused");
        // A second attempt with an injured player must not overwrite the first.
        me.Bag=new(){{"wood",2}};me.Hp=1;
        FaceOff(new(Land.Trail(-36),-36),4);
        await Until(()=>me.Deaths==2,245);
        Check(me.Deaths==2&&Danger.Caches.Count==2&&Danger.Caches[1].Id!=first.Id,
            "A second fatal strike leaves an independent cache");
        string second=Danger.Caches[1].Id;
        var image=RecordFormat.Decode<DiskWorld>(RecordFormat.Encode(DiskImage()));
        Check(RecordFormat.Valid(image.State),"Both cache records survive the disk format round trip");
        Rebuild(417);LoadDisk(image);
        Check(me.Deaths==2&&Danger.Caches.Count==2&&Known("spear")&&
              Danger.Caches.Any(c=>c.Id==first.Id&&c.Pos==first.Pos)&&Danger.Caches.Any(c=>c.Id==second),
            "Reload keeps both death locations and the original player's discoveries");
        Walker.Position=Surface(Flat(first.Pos.Vec()),.04f);Walker.Velocity=Vector3.Zero;
        await Wait(5);
        Tap(Key.E);
        Check(Have("stone")==3&&Have("spear")==1&&Danger.Caches.Single().Id==second,
            "E recovers the nearby cache and leaves the other marker intact");
        ApplyCommand(me,new Operation("recover",first.Id,Seq:localSeq));
        Issue(new Operation("recover",first.Id));
        Check(Have("stone")==3&&Have("spear")==1&&Danger.Caches.Count==1,
            "Replaying the receipt and retrying a spent cache cannot duplicate items");
        Walker.Position=Surface(Flat(Danger.Caches[0].Pos.Vec()),.04f);Walker.Velocity=Vector3.Zero;
        await Wait(5);
        Tap(Key.E);
        Check(Have("wood")==2&&Have("stone")==3&&Have("spear")==1&&Danger.Caches.Count==0&&
              RecordFormat.Valid(Snapshot(true)),"Recovering both caches balances inventory and clears the markers");
        return passed;
    }
}
