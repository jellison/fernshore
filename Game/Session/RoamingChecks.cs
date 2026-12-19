using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

public partial class Expedition {
    // Fixtures choose starting positions once. The experiment then uses the
    // normal senses, inputs, movement, attacks, respawn, and disk codecs.
    public async Task<int> CheckRoaming(){
        if(!IsTesting)throw new InvalidOperationException();
        int passed=0;
        void Check(bool ok,string label){
            if(!ok)throw new InvalidOperationException($"{label} | {Hunt.Mode} t={Hunt.Time:F2} | {hunter.Position} | {Walker.Position} | {Health} HP");
            passed++;GD.Print("PASS  "+label);
        }
        void Place(CharacterBody3D body,Vector2 p){
            body.Position=Surface(p,.03f);body.Velocity=Vector3.Zero;
        }
        void Predator(Vector2 p,Vector2 facing){
            Place(hunter,p);
            Hunt.Pos=new Point(hunter.Position);Hunt.Angle=Face(facing);State("patrol");
        }
        void Reload(){
            var copy=RecordFormat.Decode<DiskWorld>(RecordFormat.Encode(DiskImage()));
            if(!RecordFormat.Valid(copy.State))throw new InvalidOperationException("Invalid roaming save");
            Rebuild(copy.State.Seed,true,copy.State.WorldName);LoadDisk(copy);
        }
        SetPause(false);
        Rebuild(11209,true,"Bracken Wood");await Step(5);
        // Pick a real stretch of open woodland away from the other animals.
        var along=Vector2.Right;
        Vector2 lane=default;
        bool clear=false;
        for(int z=-89;!clear&&z<=87;z++)
            for(int x=-86;!clear&&x<=40;x+=4){
                lane=new Vector2(x,z);
                clear=herd.All(b=>Math.Abs(b.Pos.Y-z)>18)
                    && lane.DistanceTo(Land.Landing)>32
                    && ClearFootprint(lane+new Vector2(0,12),null,.75f)
                    && ClearStride(lane,lane+along*56,null,.67f)
                    && ClearStride(lane+along*9,lane+along*39,null,1.15f);
            }
        Check(clear,"An open 56 m lane for encounter checks on woodland seed 11209");
        async Task Run(bool sprint){
            Predator(lane,along);Place(Walker,lane+along*6);
            SetCamera(Face(along),0);
            int deaths=me.Deaths;
            double start=Seconds;
            float maxSpeed=0,maxRun=0;
            double hurt=0;
            if(sprint){Input.ActionPress("walk_w");Input.ActionPress("run");}
            try{
                for(int tick=0;tick<530 && me.Deaths==deaths;tick++){
                    await Step();
                    if(Hunt.Mode=="chase")maxSpeed=Math.Max(maxSpeed,Flat(hunter.GetRealVelocity()).Length());
                    maxRun=Math.Max(maxRun,Flat(Walker.GetRealVelocity()).Length());
                    if(Health<100 && hurt==0)hurt=Seconds-start;
                }
            }finally{Input.ActionRelease("run");Input.ActionRelease("walk_w");}
            double time=Seconds-start;
            GD.Print($"RUN  {(sprint?"sprint":"stand")} from 6 m  |  player {maxRun:F2} m/s  |  pursuit {maxSpeed:F2} m/s  |  first hit {hurt:F2} s  |  elapsed {time:F2} s");
            Check(me.Deaths==deaths+1 && hurt>0 && time-hurt<3 && time<(sprint?8.7:3.2),
                sprint?"An immediate straight sprint fails before stamina runs out":"Two quick strikes kill an unarmed stationary player");
            if(sprint)Check(maxRun>=7.4f && maxSpeed>9.6f && Flat(hunter.Position).DistanceTo(lane)>20,
                "The hunter overtakes a full-speed runner and follows well beyond its first sighting");
        }
        await Run(false);
        await Run(true);
        var stop=Flat(hunter.Position);
        var id=Hunt.Id;
        Place(Walker,lane+new Vector2(0,12)); // Stay in simulation range, outside detection.
        Hunt.Time=.2f;
        await Step(18);
        Check(Hunt.Mode=="patrol" && Hunt.Target==null && Hunt.RoamGoal is Point p &&
            Flat(p.Vec()).DistanceTo(stop)<=17.2f && Hunt.Id==id,
            "After a kill, the same animal chooses a walk from the end of the chase");
        var goal=Hunt.RoamGoal;
        var pos=Hunt.Pos;
        Reload();
        Check(Hunt.Id==id && Hunt.Pos==pos && Hunt.RoamGoal==goal && Hunt.Target==null,
            "Saving and reopening preserves the local walk and animal identity");
        Hunt.Mode="return";Hunt.Waypoint=2;Hunt.RoamGoal=null;
        herd[0].State.Mood="roam";herd[0].State.Destination=herd[0].State.Home;
        Reload();
        Check(Hunt.Id==id && Hunt.Mode=="patrol" && Hunt.Pos==pos && Hunt.RoamGoal==null,
            "An old return-to-patrol save resumes in place with no homeward order");
        Check(Hunt.Waypoint==null&&herd[0].State.Mood=="graze" &&
            herd[0].State.Destination==herd[0].State.Pos,"An old homeward graze order is dropped only on upgrade");

        // A real wild pursuit followed by a local graze. No player or tame is
        // visible to the predator and no one whistles or spooks the herd.
        Place(Walker,lane+new Vector2(0,12));
        var grazer=herd[0];
        var startGraze=lane+along*10;
        Place(grazer.Body,startGraze);
        grazer.State.Mood="graze";grazer.State.Timer=20;grazer.State.Trust=1;
        Predator(lane,along);Hunt.PreyRest=0;
        await Step(4);
        Check(Hunt.Target==grazer.State.Id && Hunt.Mode=="warning","Utahraptor sights a wild Parasaur without a player lure");
        await Step(56);
        Check(Hunt.Mode=="chase"&&grazer.State.Mood=="flee" && grazer.Pos.DistanceTo(startGraze)>1,
            "The sighted grazer flees as its pursuer accelerates");
        await Step(170);
        Check(Flat(hunter.Position).DistanceTo(lane)>10 && grazer.Pos.DistanceTo(startGraze)>10 &&
            Hunt.Target==null && Hunt.PreyRest>0 && !Danger.Wounds.ContainsKey(grazer.State.Id) &&
            RecordFormat.Valid(Snapshot(true)),"A chase displaces both animals and leaves a valid free herd");
        var stopGraze=grazer.Pos;
        Place(hunter,lane);Hunt.Pos=new Point(hunter.Position);State("distracted",40);
        grazer.State.Mood="graze";grazer.State.Timer=0;grazer.State.Turn=1;
        await Step(2);
        var chosen=Flat(grazer.State.Destination.Vec());
        Check(grazer.State.Mood=="roam" && grazer.State.Trust==1 && chosen.DistanceTo(stopGraze)<=7 &&
            chosen.DistanceTo(Flat(grazer.State.Home.Vec()))>12,"A partly fed grazer walks locally after fleeing and keeps its trust");
        var before=grazer.State.Destination;
        Reload();
        Check(herd[0].State.Mood=="roam"&&herd[0].State.Destination==before,
            "A save made mid-walk keeps the displaced grazer's destination");
        return passed;
    }
}
