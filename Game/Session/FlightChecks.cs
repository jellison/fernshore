using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

public partial class Expedition
{
    public async Task<int> CheckFlight()
    {
        if(!IsTesting)throw new InvalidOperationException();
        Watched=true;
        try{return await FlyAbout();}finally{Watched=false;}
    }
    async Task<int> FlyAbout()
    {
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
        // The distance is the same on foot and in flight.
        float sight=view.Far,gap=float.PositiveInfinity;
        var air=Camera.Environment;
        void Watch(){if(Flying)gap=Math.Min(gap,Land.Far.Gap(Flat(Walker.Position)));}
        async Task Glide(int ticks){for(int i=0;i<ticks;i++){await Step();Watch();}}
        bool Same()=>GetViewport().GetCamera3D().Far==sight && view.Environment==air && gap>=6000;
        Tap(Key.F3);Watch();
        Check(Flying && view.Current,"F3 keeps the player camera");
        bool same=Same();
        Tap(Key.F3);
        same&=!Flying && Same();
        Tap(Key.F3);Watch();
        Check(same && Flying && Same(),$"Taking off and landing change nothing about the view, which has ground out to 6 km");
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
        // The land ahead is planned while the flight goes on. A headless run would get
        // there in less time than a player has, so keep to real time until it is done.
        int frames=0,held=0,planned=0,longest=0,waits=Coast.Waits;
        async Task Cross(int ticks)
        {
            for(int i=0;i<ticks;i++)
            {
                var was=Walker.Position;
                await Glide(1);
                if(Flat(Walker.Position-was).Length()<1.5f)held++;
                if(Land.Ready(Flat(Walker.Position),LandAhead)){planned=0;continue;}
                longest=Math.Max(longest,++planned);
                OS.DelayMsec(16);
            }
            frames+=ticks;
        }
        do await Cross(8); while(frames<5600 && (Land.Height(Walker.Position.X,Walker.Position.Z)<3 ||
            !CanLand(Flat(Walker.Position)) || !ClearStride(Flat(Walker.Position),Flat(Walker.Position+Facing*3),null,.5f)));
        Input.ActionRelease("walk_w");Input.ActionRelease("run");
        var destination=Flat(Walker.Position);
        Check(frames<5600 && !Land.Loaded.Contains(tile) && Land.Loaded.Contains(Coast.TileAt(destination)),
            $"Reached new land {destination.DistanceTo(Flat(takeoff)):0} m away by flying");
        Check(held<=1 && longest>0 && Coast.Waits==waits,
            $"At 96 m/s a new land is ready {longest/60f:0.0} s after it comes within {LandAhead:0} m, so nothing holds the flight up or waits. {held} slow steps");
        Check(gap>=5000,$"The distance has no gap within 5,000 m anywhere on the way");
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
