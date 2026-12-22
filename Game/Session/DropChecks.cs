using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

public partial class Expedition
{
    public async Task<int> CheckDrops()
    {
        if(!IsTesting)throw new InvalidOperationException("Use a disposable coast");
        int n=0;
        void Check(bool ok,string label){
            if(!ok)throw new InvalidOperationException(label+" | "+Hint+" | "+Notice);
            GD.Print("PASS  "+label);n++;
        }
        async Task Wait(int ticks){
            while(ticks-->0)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
        }
        void TapE(){
            foreach(bool pressed in new[]{true,false}){
                using var key=new InputEventKey{Keycode=Key.E,PhysicalKeycode=Key.E,Pressed=pressed};
                Input.ParseInputEvent(key);Input.FlushBufferedEvents();
            }
        }
        Rebuild(417);SetPause(false);SetCamera(0,-.05f);await Wait(5);
        me.Bag=new(){{"timber",75},{"pipe",1}};
        Check(Overloaded(me),"75 pieces of timber and a pipe exceed the satchel threshold");
        DropItem("timber",true,false);
        var loose=Danger.Caches.Single();
        Check(loose.Loose&&loose.Items["timber"]==1&&Have("timber")==74&&!Overloaded(me),
            "Single drop moves one item to the ground and clears encumbrance");
        ApplyCommand(me,new Operation("drop",PlayerId,Item:"timber",Count:1,Expected:"75",Seq:localSeq));
        Issue(new Operation("drop",PlayerId,Item:"timber",Count:1,Expected:"75"));
        Issue(new Operation("drop",PlayerId,Item:"timber",Count:-1,Expected:"74"));
        Check(Have("timber")==74&&loose.Items["timber"]==1,
            "Replay, stale count and negative drop do not duplicate a stack");
        DropItem("timber",true,true);
        DropItem("pipe",true,true);
        await Wait(3);
        var pipe=Danger.Caches.Single(c=>c.Items.ContainsKey("pipe"));
        Check(Danger.Caches.Count==2&&loose.Items["timber"]==75&&Have("timber")==0&&Have("pipe")==0&&
              bundles[loose.Id].Loose&&bundles[pipe.Id].Visible&&recoveryTarget==null,
            "Matching drops merge, different items stay separate and E is free when looking away");
        var saved=RecordFormat.Decode<DiskWorld>(RecordFormat.Encode(DiskImage()));
        Check(RecordFormat.Valid(saved.State),"Both pouches survive the disk format");
        Rebuild(417);LoadDisk(saved);await Wait(4);
        var direction=pipe.Pos.Vec()+Vector3.Up*.25f-Walker.Position-Vector3.Up*1.65f;
        SetCamera(Face(Flat(direction)),Mathf.Atan2(direction.Y,Flat(direction).Length()));await Wait(3);
        Check(recoveryTarget==pipe.Id&&Hint.Contains("Reed pipe")&&Hint.Contains("1"),
            "The aimed pouch identifies the dropped tool and count after reload");
        TapE();await Wait(2);
        Check(Have("pipe")==1&&Have("timber")==0&&Danger.Caches.Single().Id==loose.Id,
            "E picks up only the aimed stack");
        Issue(new Operation("recover",pipe.Id));
        Check(Have("pipe")==1&&!bundles.ContainsKey(pipe.Id),"One pickup consumes the pouch exactly once");
        Walker.Position=Surface(new(-2,-1.9f),.03f);Walker.Velocity=Vector3.Zero;
        SetCamera(0,-.1f);await Wait(4);
        Issue(new Operation("recover",loose.Id));
        Check(Have("timber")==0,"Distant pouch cannot be picked up");
        DropItem("pipe",true,true);
        var byGate=Danger.Caches.Single(c=>c.Items.ContainsKey("pipe"));
        Check(byGate.Pos.Z> -3&&Sight(me,byGate.Pos.Vec()+Vector3.Up*.25f),
            "A closed gate keeps a dropped tool on reachable ground");
        me.Bag["pipe"]=Cargo.MaxStack;
        Issue(new Operation("recover",byGate.Id));
        Check(Have("pipe")==Cargo.MaxStack&&byGate.Items["pipe"]==1&&Danger.Caches.Contains(byGate),
            "A full stack leaves excess items in place");

        Rebuild(417);await Wait(5);
        brackenPack.Items["wood"]=4;
        var drop=new Operation("drop",DinoId,Item:"wood",Count:4,Expected:"4");
        Issue(drop);
        Check(brackenPack.Items["wood"]==4&&!Danger.Caches.Any(),"Distant pack drops are rejected");
        Walker.Position=Surface(new(1,4.5f),.03f);SetCamera(0,-.05f);await Wait(3);
        cargoId=DinoId;
        DropItem("wood",false,false);
        Check(brackenPack.Items["wood"]==3&&Danger.Caches.Single().Items["wood"]==1,
            "One item drops directly from a nearby tame's pack");
        Issue(drop);
        Issue(new Operation("drop",DinoId,Item:"saddle",Count:1,Expected:"1"));
        Check(brackenPack.Items["wood"]==3&&brackenPack.Gear=="saddle"&&Danger.Caches.Count==1,
            "Stale pack counts and equipped saddles cannot be dropped");
        Check(Seat(me,true)==null,"Drop checks board the packed mount");
        Issue(drop with {Count=3,Expected="3"});
        Check(brackenPack.Items["wood"]==3&&RecordFormat.Valid(Snapshot(true)),
            "A mounted player cannot discard cargo");
        Seat(me,false);
        Rebuild(417);await Wait(3);
        return n;
    }
}
