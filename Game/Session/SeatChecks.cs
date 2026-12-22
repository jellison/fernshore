using System;
using System.Threading.Tasks;
using Godot;

// In-process movement fixture. The field route covers earning the tame and gear.
// Here the riders start beside their animals so they can board in the same tick.
public partial class Expedition {
    public int SeatChecksPassed {get;private set;}

    public async Task CheckSeats(){
        if(!IsTesting)throw new InvalidOperationException("Seat checks require a disposable test world");
        SeatChecksPassed=0;
        void Check(bool ok,string note){
            if(!ok)throw new InvalidOperationException(note);
            SeatChecksPassed++;
            GD.Print("PASS  "+note);
        }
        async Task Wait(int ticks){
            while(ticks-->0)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
        }
        void Approach(Member person,CharacterBody3D animal){
            person.Body.Position=Surface(Flat(animal.Position)+Vector2.Down*2.4f,.04f);
            person.Body.Velocity=Vector3.Zero;
        }

        Rebuild(417);
        await Wait(5);
        var ochre=herd[0];
        var tide=herd[1];
        var partner=MakeVisitor(RecordFormat.Id());
        var scout=MakeVisitor(RecordFormat.Id());
        FinishTame(ochre,"Contented");
        FinishTame(tide,"Resilient");
        Approach(me,ochre.Body);
        Approach(partner,tide.Body);
        Approach(scout,ochre.Body);
        var animal=ochre.State;
        var pack=animal.Pack;
        var mount=new Operation("mount",animal.Id);
        Check(Execute(me,mount,out _)?.Contains("saddle")==true && !Mounted,
            "A bare Parasaur cannot be ridden");
        pack.Gear="harness";
        me.Bag["saddle"]=1;
        Check(Execute(me,mount,out _)?.Contains("saddle")==true && !Mounted,
            "A pack harness and a carried saddle do not allow riding");
        me.Bag.Clear();
        pack.Gear=tide.State.Pack.Gear="saddle";
        pack.Items["timber"]=14;
        int spare=Cargo.Capacity(pack.Gear,animal)-Cargo.Weight(pack.Items);
        me.Bag["reed"]=spare+1;
        Check(Execute(me,mount,out _)?.Contains("heavy")==true && !Mounted && pack.Items["timber"]==14,
            "Combined cargo and satchel 0.1 kg over capacity block mounting without losing timber");
        me.Bag["reed"]=spare;
        animal.Leader=me.Id;
        animal.Mood="follow";
        Check(Execute(me,mount,out _)==null && animal.Leader==null && RideBody(me)==ochre.Body,
            "Mounting at exact capacity cancels the previous follow order");
        Check(Execute(scout,mount,out _)!=null && !Riding(scout) && animal.Rider==me.Id,
            "A second player cannot claim an occupied saddle");
        scout.Bag["harness"]=1;
        Check(Execute(scout,new Operation("equip",animal.Id,Item:"harness",Expected:"saddle"),out _)!=null &&
            pack.Gear=="saddle" && scout.Bag["harness"]==1,"A friend cannot change a rider's equipment");
        Check(Execute(scout,new Operation("transfer",animal.Id,Item:"timber",Count:1),out _)!=null &&
            pack.Items["timber"]==14 && !scout.Bag.ContainsKey("timber"),"Mounted cargo is locked to other players");
        Check(Execute(scout,new Operation("lead",animal.Id),out _)!=null && animal.Leader==null,
            "A follow order cannot override a rider");
        Approach(scout,Dino);
        Check(MountAnimal(partner,tide.State.Id)==null && MountAnimal(scout,DinoId)==null &&
            RideBody(partner)==tide.Body && RideBody(scout)==Dino,"Three riders can board separate animals");
        var first=CaptureFrame();
        Check(RecordFormat.Valid(first),"The simultaneous rider frame passes validation");
        Check(!RecordFormat.Valid(first with {Dino=first.Dino with {Rider=me.Id}}),
            "The same player cannot occupy two seats in a snapshot");

        var start=ochre.Pos;
        var other=tide.Pos;
        var third=Flat(Dino.Position);
        partner.Control=new InputState(X:1);partner.LastInput=Seconds;
        scout.Control=new InputState(Z:1);scout.LastInput=Seconds;
        SetCamera(Mathf.Pi,-.25f);
        Stamina=.025f;
        try {
            Input.ActionPress("run");Input.ActionPress("walk_w");
            await Wait(28);
            partner.Control=scout.Control=new InputState();
            Check(ochre.Pos.Y>start.Y+1 && tide.Pos.X>other.X+1 && Dino.Position.Z>third.Y+1,
                "Three simultaneous riders steer independently");
            Check(Exhausted && animal.Speed<=5.85f,"A ridden tame slows to walking speed at exhaustion");
            Check(me.Body.Position.DistanceTo(ochre.Body.Position+Vector3.Up*2)<.001f,
                "The rider tracks the selected animal");
            Check(RecordFormat.Valid(CaptureFrame()),"Moving riders retain a valid world frame");
            Input.ActionRelease("walk_w");
            await Wait(225);
            Input.ActionPress("walk_w");
            await Wait(27);
            Check(Exhausted && Stamina>=.25f && animal.Speed<=5.85f,
                "A rested tame does not resume sprinting while Shift remains down");
            Input.ActionRelease("run");Input.ActionRelease("walk_w");
            await Wait(3);
            Check(!Exhausted,"Releasing Shift clears the recovered rider's exhaustion");
            Check(Seat(me,false)==null && !Mounted && me.Body.CollisionLayer==8u && Riding(scout) && Riding(partner),
                "Dismounting restores only the correct player's collision");
            peerUsers[1]=partner.Id;Leave(1);
            Check(tide.State.Rider==null && Riding(scout),"Disconnecting a guest frees only their seat");
            Check(RecordFormat.Valid(CaptureFrame()),"Disconnecting a rider leaves a valid frame");

            me.Bag.Clear();
            me.Bag["timber"]=70;me.Bag["wood"]=3;me.Bag["reed"]=2;
            Check(BagWeight==Cargo.Limit && !Overloaded(me),"A mixed load at exactly 30 kg permits full movement");
            me.Bag["reed"]++;
            Check(Overloaded(me),"One additional fiber makes the player overburdened");
            Input.ActionPress("run");Input.ActionPress("walk_w");jump=true;
            await Wait(20);
            Check(Flat(me.Body.Velocity).Length()<=1.04f && me.Body.IsOnFloor(),
                "An overloaded player cannot sprint or jump");
        } finally {
            Input.ActionRelease("run");Input.ActionRelease("walk_w");
        }

        // Replay real serialized frames through guest presentation, independently
        // of the socket tests. A mounted animal must replace Bracken as camera target.
        string onFoot=RecordFormat.Encode(CaptureFrame());
        var guestSeat=RecordFormat.Decode<SceneFrame>(onFoot);
        var myAnimal=guestSeat.Herd[0];
        myAnimal.Rider=me.Id;myAnimal.Pack.Items.Clear();
        ReceiveFrame(guestSeat,false);Interpolate(.04f);SetView(false);
        Check(Mounted && RideBody(me)==ochre.Body && me.Body.CollisionLayer==0 &&
            tide.State.Rider==null && scout.Body.CollisionLayer==0,"Guest snapshot seats independent riders");
        Check(me.Body.Position.DistanceTo(ochre.Body.Position+Vector3.Up*2)<.001f &&
            Camera.Position.DistanceTo(ochre.Body.Position)<12f,"The guest camera follows the correct saddle");
        ReceiveFrame(RecordFormat.Decode<SceneFrame>(onFoot),false);Interpolate(.04f);SetView(false);
        Check(!Mounted && me.Body.CollisionLayer!=0 && scout.Body.CollisionLayer==0 && Riding(scout),
            "Guest dismount leaves the other saddle occupied");
        ochre.State.Rider=RecordFormat.Id();ReleaseAbsentLeaders();
        Check(ochre.State.Rider==null,"A transferred world releases absent riders");
        latest=null;
    }
}
