using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

public partial class Expedition
{
    // What everyone does while a land is not ready. Planning one takes a second or
    // more, and these checks look at the game in that time.
    public async Task<int> CheckLands()
    {
        if(!IsTesting)throw new InvalidOperationException();
        int checks=0,before=Coast.Waits;
        void Check(bool ok,string message){Expect(ok,message);checks++;}
        async Task<int> UntilReady(Vector2 p,float reach){
            int ticks=0;
            while(!Land.Ready(p,reach) && ticks<4000){await Step();OS.DelayMsec(4);ticks++;}
            await Step(12);
            return ticks;
        }
        void Open(int seed){
            Rebuild(seed,true,"Far shore",weights:Mix(50,50));
            foreach(var b in herd.ToArray())RemoveBeast(b);
            foreach(var s in hunters.ToArray())RemoveHunter(s);
            SetPause(false);
        }
        const int seed=52021;
        Open(seed);
        var far=Abroad(3);
        Check(!Land.Ready(far) && Land.Ready(Land.Landing,LandInView) && Coast.Waits==before,"A new world is ready where players arrive and nowhere far away");

        // Another land comes close to this start, but not into view. Nobody has to wait
        // for that one.
        Open(1005726);
        bool close=!Land.Ready(Land.Landing,LandAround);
        var from=Walker.Position;
        int still=0;
        Input.ActionPress("walk_w");
        while(still<60 && Flat(Walker.Position).DistanceTo(Flat(from))<.1f){await Step();still++;}
        close&=!Land.Ready(Land.Landing,LandAround);
        Input.ActionRelease("walk_w");
        Check(close && still<20 && Coast.Waits==before,"A new player walks at once, though a land nearby is not ready yet");
        Open(seed);

        // The host's hoe strokes reach a guest in order, also far from it.
        float level=Land.DistantHeight((int)far.X,(int)far.Y);
        ReceiveStroke(new(far.X,far.Y,level+2));
        ReceiveStroke(new(far.X+1,far.Y,level+3));
        var near=Land.Landing+Vector2.One*4;
        ReceiveStroke(new(near.X,near.Y,3));
        bool held=heldStrokes.Count==3 && Land.CaptureEdits().Count==0;
        await UntilReady(far,BrushRadius+2);
        var got=Land.CaptureEdits();
        Open(seed);Land.Await(new[]{far},8);
        ShapeLand(new(far.X,far.Y,level+2));ShapeLand(new(far.X+1,far.Y,level+3));ShapeLand(new(near.X,near.Y,3));
        var want=Land.CaptureEdits();
        Check(held && got.Count>0 && got.Count==want.Count && want.All(e=>got.TryGetValue(e.Key,out float h) && h==e.Value),
            $"Hoe strokes for a land that is not ready wait and then give the same {want.Count} heights as in order");

        // A guest hears about tames anywhere. They stand where the host says.
        Open(seed+1);far=Abroad(3);
        var tame=new HerdPose{Id=RecordFormat.Id(),Pack=new(),Trait="Contented",Mood="wait",Trust=3,Wild=new[]{3,3,3},
            Pos=new(new Vector3(far.X,17,far.Y)),Home=new(new Vector3(far.X,17,far.Y)),Destination=new(new Vector3(far.X,17,far.Y))};
        var beast=AddBeast(tame);
        bool sent=!Land.Ready(far) && beast.Body.Position==tame.Pos.Vec();
        await Step(30);
        Check(sent && beast.Body.Position==tame.Pos.Vec() && Coast.Waits==before,"A tame on a land that is not ready keeps its place and does not fall");
        await UntilReady(far,LandAround);
        RemoveBeast(beast);

        // Someone who left on another land comes back to it. The host lets them in once
        // it is ready and goes on playing until then.
        Open(seed+2);far=Abroad(3);
        string profile=RecordFormat.Id(),visitor=UserKey(profile);
        sleeping[visitor]=me.Pose() with {Id=visitor,Pos=new(new Vector3(far.X,40,far.Y))};
        ProcessClient(7,new Packet("hello",Profile:profile,Seq:RecordFormat.Version));
        bool waiting=arriving.Count==1 && !peerUsers.ContainsKey(7) && players.Count==1 && sleeping.ContainsKey(visitor);
        double clock=Seconds;
        int ticks=await UntilReady(far,LandInView);
        bool played=Seconds-clock>ticks/60d*.9 && ticks>5 && !peerUsers.ContainsKey(7);
        LetIn();
        Check(waiting && played && arriving.Count==0 && peerUsers.GetValueOrDefault(7)==visitor && Coast.Waits==before &&
            Math.Abs(players[visitor].Body.Position.Y-Land.Height(players[visitor].Body.Position.X,players[visitor].Body.Position.Z))<30,
            $"A visitor to a land that is not ready is let in after {ticks} ticks, and the host plays on");

        // Their body and the tames they left keep the lands there ready after a reload.
        StreamWorld(true);await Step(5);
        AddBeast(NewGrazer(far,1,0,new Random(3)));
        FinishTame(herd[^1],"Contented");
        var id=herd[^1].State.Id;
        Leave(7);
        var saved=RecordFormat.Decode<DiskWorld>(RecordFormat.Encode(DiskImage()));
        Rebuild(8017,true,"Elsewhere");
        Rebuild(saved.State);
        LoadDisk(saved);SetPause(false);
        bool there=Land.Ready(far,LandAround);
        await Step(30);
        var left=herd.Single(b=>b.State.Id==id);
        Check(there && Coast.Waits==before && Math.Abs(left.Body.Position.Y-Land.Height(left.Pos.X,left.Pos.Y))<.5f,
            "A reopened world has the land of a distant tame ready before anyone moves");

        // How many animals a region holds is saved, so nothing may be decided early.
        Open(seed+3);far=Abroad(3);
        ClearPopulation();
        var at=Walker.Position;
        Walker.Position=new(far.X,60,far.Y);UpdateWildlife(true);
        bool early=regions.Count>0;
        Walker.Position=at;
        Land.Await(new[]{far},DiscoverRange+1.5f*Wildlife.Region);
        Walker.Position=new(far.X,60,far.Y);UpdateWildlife(true);
        Check(!early && regions.Count>1 && regions.Values.Any(r=>r.Capacity>0) && Coast.Waits==before,"No region is filled before its land is ready");
        Open(seed+3);
        return checks;
    }
}
