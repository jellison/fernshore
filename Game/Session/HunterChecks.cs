using System;
using Godot;
using System.Threading.Tasks;

public partial class Expedition {
    // Stage a player and a patrol on opposite sides of an operable gate.
    // All detection, movement, damage and loss of contact use real physics.
    public async Task<int> CheckHunterBehavior(){
        if(!IsTesting)throw new InvalidOperationException("Use a disposable coast");
        int n=0;
        void Check(bool ok,string label){
            if(!ok)throw new InvalidOperationException($"{label} | {Hunt.Mode} | {Hunt.Lost} | {hunter.Position} | {Walker.Position}");
            GD.Print("PASS  "+label);n++;
        }
        Rebuild(417);SetPause(false);await Step(5);
        var site=new Site(new(0,-11),false,Piece.FootGate);
        var gate=Stock.Place(site)??throw new InvalidOperationException(Stock.Check(site));
        void ToggleGate(){
            var issue=Stock.Toggle(gate);
            if(issue!=null)throw new InvalidOperationException(issue);
        }
        void Stand(Vector2 pos){
            Walker.Position=Surface(pos,.03f);Walker.Velocity=Vector3.Zero;
        }
        void Patrol(Vector2 pos){
            hunter.Position=Surface(pos,.03f);hunter.Velocity=Vector3.Zero;
            Hunt.Pos=new(hunter.Position);Hunt.Angle=Mathf.Pi;Hunt.Target=null;
            State("patrol");
        }
        var trail=new Vector2(0,-9.5f);
        Stand(trail);ToggleGate();Patrol(new(0,-17));await Step(4);
        Check(Hunt.Mode=="warning" && Hunt.Target==PlayerId,"Open passage gives a clear sight line and warning");
        int cue=Danger.Serial;
        ToggleGate();await Step(2); // Let physics register the closed gate collider.
        float remaining=Hunt.Time;
        await Step(7);
        Check(Hunt.Mode=="warning" && Hunt.Lost>0 && Hunt.Time==remaining,
            "Brief obstruction pauses the warning before pursuit");
        ToggleGate();await Step(6);
        Check(Hunt.Mode=="warning" && Hunt.Lost==0 && Hunt.Time<remaining && Danger.Serial==cue,
            "Reacquiring the same target resumes one warning without another call");
        ToggleGate();await Step(24);
        Check(Hunt.Mode=="distracted" && Hunt.Target==null && Health==100,
            "Remaining out of sight through the warning prevents a chase");

        Stand(trail);ToggleGate();Patrol(new(0,-17));
        Hunt.Target=PlayerId;State("chase");await Step(3);
        ToggleGate();await Step(2);Stand(new(-2,-9.5f));await Step(22);
        Check(Hunt.Mode=="chase" && Hunt.Lost>.3f && Math.Abs(hunter.Position.X)<.12f && hunter.Position.Z> -16,
            "An unseen turn does not redirect the approaching hunter");
        await Step(45);
        Check(Hunt.Mode=="chase" && hunter.Position.Z< -11.5f && Hunt.Speed<.1f && Health==100,
            "Hunter waits at the obstruction without winding up at a hidden player");
        await Step(75);
        Check(Hunt.Mode=="distracted" && Hunt.Target==null && Health==100,
            "Breaking sight for the full search window ends pursuit");

        Patrol(new(0,-13));Stand(new(1,-9.5f));
        Issue(new Operation("lure"));Stand(new(-1,-9.5f));await Step(7);
        Check(Hunt.Mode=="chase" && Hunt.Lost>0 && hunter.Position.X>.05f,
            "A whistle behind cover attracts the hunter to its source while the player escapes");

        Stand(trail);Patrol(new(0,-13));Hunt.Target=PlayerId;State("lunge",Leap);
        await Step(10);
        Check(Hunt.Mode=="recover" && !Hunt.Struck && Hunt.Misses==1 && Health==100 && hunter.Position.Z< -11,
            "A wall ends the leap on impact and the hunter recovers on its own side");
        return n;
    }
}
