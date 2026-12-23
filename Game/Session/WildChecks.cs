using Godot;
using System;
using System.Threading.Tasks;

public partial class Expedition {
    // Stage a clear sight line and a blind corner on a disposable coast.
    // Wildlife still turns and moves in the normal simulation.
    public async Task<int> CheckWildAlarm(){
        if(!IsTesting)throw new InvalidOperationException();
        int n=0;
        void Check(bool ok,string label){Expect(ok,label);n++;}
        void Put(CharacterBody3D actor,float x,float z){
            actor.Position=Surface(new(x,z),.035f);
            actor.Velocity=Vector3.Zero;
        }

        SetPause(false);
        Rebuild(417,true);await Step(5);
        var b=herd[0];var a=b.State;
        Put(b.Body,1,0);Put(herd[1].Body,6,0);
        Put(herd[2].Body,-4,4);Put(herd[3].Body,7,4);
        herd[2].State.Mood="resting";herd[2].State.Timer=30;
        FinishTame(herd[3],"Contented");
        Put(Walker,-3.8f,0);
        me.Bag=new(){{"timber",5},{"bloom",2}};
        FixtureEquip("hammer");
        Issue(new Operation("place",X:1,Z:3,Kind:Piece.Wall));
        Tap(Key.Q);
        State("distracted",60);await Step(5);
        Put(hunter,1,9);
        await Step(6);
        Check(Stock.Parts.Count==1 && !See(hunters[0],b.Body.Position) && a.Mood=="graze",
            "A grazer does not spot a Utahraptor through a solid palisade");
        a.Trust=1;
        Issue(new Operation("offer",a.Id));
        await Step(3);
        Check(a.Visitor==PlayerId&&a.Mood=="approach","A hidden hunter leaves the next offer intact");
        Put(hunter,1,-12);await Step(25);
        Check(a.Mood=="alert"&&Mathf.Cos(a.Angle)>.9f&&a.Visitor==null,
            "The grazer turns to watch a visible hunter before bolting");
        Check(a.Trust==1&&a.Quality==100&&Have("bloom")==2,
            "Predator interruption preserves trust, feeding quality and the unspent flower");

        var start=b.Pos;
        Put(hunter,1,-5);await Step(3);
        Check(a.Mood=="flee"&&herd[1].State.Mood=="flee" &&
              herd[2].State.Mood=="resting"&&herd[3].State.Mood=="wait",
            "The herd scatters without moving a sleeper or overriding a tame's wait order");
        var exit=Flat(a.Destination.Vec());
        Check(Mathf.Abs(exit.X-start.X)>2 && Stock.Passable(exit,DinoRadius) &&
            RecordFormat.Valid(Snapshot()),"The escape path turns away from a wall and produces a valid mid-flight save");
        Put(hunter,2,-50);await Step(110);
        Check(b.Pos.DistanceTo(start)>4f && b.Pos.DistanceTo(exit)<1f && Dry(b.Pos) &&
            Stock.Passable(b.Pos,DinoRadius),"The grazer clears the corner on foot and stops on dry ground");
        await Step(155);
        Check(a.Mood=="graze"&&a.Speed<.1f&&a.Trust==1&&a.Quality==100&&RecordFormat.Valid(Snapshot()),
            "The herd settles after danger passes without spending trust or quality");
        Put(Walker,-6,-6);
        Put(b.Body,1,1.7f);
        a.Trust=0;a.Mood="roam";a.Timer=8;a.Destination=new Point(Surface(new(1,6)));
        await Step(5);
        Check(a.Mood=="graze"&&b.Pos.Y<2,"A palisade across the grazing route stops a grazing walk before contact");
        return n;
    }
}
