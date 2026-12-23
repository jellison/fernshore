using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

public partial class Expedition
{
    public async Task<int> CheckFlight()
    {
        if(!IsTesting)throw new InvalidOperationException();
        int count=0;
        void Check(bool ok,string message){Expect(ok,message);count++;}
        Rebuild(11209,true,"Flight");
        StageWildlife();
        SetPause(false);
        await Step(4);
        var takeoff=Walker.Position;
        var view=GetViewport().GetCamera3D();
        var start=Seconds;
        var wildlife=RecordFormat.Encode(RecordHerd());
        // The haze may only lift once there is distant land all round.
        float near=view.Far,gap=float.PositiveInfinity;
        void Watch(){if(Flying && HazeLifted)gap=Math.Min(gap,Land.HorizonGap(Flat(Walker.Position)));}
        async Task Glide(int ticks){for(int i=0;i<ticks;i++){await Step();Watch();}}
        async Task<bool> Lifts(){
            ulong limit=Time.GetTicksMsec()+20000;
            while(!HazeLifted && Time.GetTicksMsec()<limit)await Glide(1);
            return HazeLifted;
        }
        Tap(Key.F3);
        Check(Flying && view.Current,"F3 keeps the player camera");
        bool waited=!HazeLifted && view.Far==near;
        Tap(Key.F3);
        bool dropped=!Flying && !HazeLifted && view.Far==near;
        Tap(Key.F3);
        Rebuild(8017,true,"Elsewhere");
        SetPause(false);await Step(2);
        var other=GetViewport().GetCamera3D();
        dropped&=!Flying && !HazeLifted;
        Tap(Key.F3);
        Check(waited && dropped && await Lifts() && other.Far>FlightView && gap>=FlightView,
            "Flight starts at once and shows the distance when it is ready, also after landing or changing worlds in between");
        Rebuild(11209,true,"Flight");
        StageWildlife();
        SetPause(false);
        await Step(4);
        view=GetViewport().GetCamera3D();
        takeoff=Walker.Position;start=Seconds;
        wildlife=RecordFormat.Encode(RecordHerd());
        Tap(Key.F3);
        Input.ActionPress("flight_up");await Step(61);Input.ActionRelease("flight_up");
        Check(Walker.Position.Y-takeoff.Y is >23 and <25 && Camera.Position.Y>takeoff.Y+24,
            "Space raises the player and camera at 24 m/s");
        float height=Walker.Position.Y;
        Input.ActionPress("bridle");Input.ActionPress("flight_down");
        await Step(60);
        Input.ActionRelease("bridle");Input.ActionRelease("flight_down");
        Check(Math.Abs(height-Walker.Position.Y-5)<.1f,"Alt and Ctrl give a slow, controlled descent");
        Check(Seconds>start+1.9 && RecordFormat.Encode(RecordHerd())!=wildlife,
            "Time advances and wildlife updates during flight");

        Input.ActionPress("run");Input.ActionPress("walk_w");
        await Glide(212);Input.ActionRelease("walk_w");Input.ActionRelease("run");
        await Step(18);
        var remote=Flat(Walker.Position);
        var tile=Coast.TileAt(remote);
        Check(remote.DistanceTo(Flat(takeoff)) is >330 and <350 && !Dry(remote) && Land.Loaded.Contains(tile)
            && Land.Loaded.Contains(tile+new Vector2I(-3,-3)),"The player crosses deep water with streamed ground ahead");
        Tap(Key.F3);
        Check(Flying && Flat(Walker.Position)==remote,"No landing in open water");
        Input.ActionPress("run");Input.ActionPress("flight_up");await Step(90);
        Input.ActionRelease("flight_up");
        var atSea=Snapshot(true);
        Check(Walker.Position.Y>100 && RecordFormat.Valid(atSea) && Dry(Flat(atSea.Frame.Users.Single().Pos.Vec())),
            "A mid-ocean save keeps the last dry position even at high altitude");

        // Continue in the launch direction across the channel to actual land.
        Input.ActionPress("walk_w");
        int frames=0;
        do {await Glide(8);frames+=8;} while(frames<5600 && (Land.Height(Walker.Position.X,Walker.Position.Z)<3 ||
            !CanLand(Flat(Walker.Position)) || !ClearStride(Flat(Walker.Position),Flat(Walker.Position+Facing*3),null,.5f)));
        Input.ActionRelease("walk_w");Input.ActionRelease("run");
        var destination=Flat(Walker.Position);
        Check(frames<5600 && !Land.Loaded.Contains(tile) && Land.Loaded.Contains(Coast.TileAt(destination)),
            $"Reached new land {destination.DistanceTo(Flat(takeoff)):0} m away by flying");
        Check(HazeLifted && gap>=FlightView,$"The distant land has no gap within {FlightView:0} m anywhere on the way");
        var overLand=Snapshot(true);
        Check(RecordFormat.Valid(overLand) && Flat(overLand.Frame.Users.Single().Pos.Vec())==destination,
            "An airborne save follows the new continent");
        Tap(Key.F3);await Step(5);
        Check(!Flying && Walker.IsOnFloor() && Flat(Walker.Position).DistanceTo(destination)<.1f,
            "F3 lands on the new continent");
        Input.ActionPress("walk_w");await Step(28);Input.ActionRelease("walk_w");await Step(15);
        Check(Walker.IsOnFloor() && Flat(Walker.Position).DistanceTo(destination)>1,
            "The player walks normally after landing");
        var here=Walker.Position;
        var saved=RecordFormat.Decode<DiskWorld>(RecordFormat.Encode(DiskImage()));
        Rebuild(saved.State);LoadDisk(saved);await Step(4);
        Check(!Flying && Walker.IsOnFloor() && Walker.Position.DistanceTo(here)<.1f,
            "Reopening retains the destination on foot");
        Hosting=true;Tap(Key.F3);Hosting=false;
        Check(!Flying,"Hosting blocks debug flight");
        IsGuest=true;Tap(Key.F3);IsGuest=false;
        Check(!Flying,"Guests cannot use debug flight");
        Rebuild(417,true);SetPause(false);await Step(3);
        Tap(Key.F3);Input.ActionPress("walk_d");Input.ActionPress("run");
        await Step(90);
        Input.ActionRelease("run");Input.ActionRelease("walk_d");
        Check(Flying && Walker.Position.X==110,"Classic coast flight stays inside its map");
        Tap(Key.F3);await Step(8);
        Check(!Flying && Walker.Position.X>106 && Walker.IsOnFloor(),"The classic coast also supports landing in place");
        return count;
    }
}
