using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

public partial class Expedition
{
    // Dropped stacks use the existing authority, receipts, gear recovery,
    // persistence and replication. They never inherit a death marker.
    public void DropItem(string kind,bool personal,bool all)
    {
        if(kind==null)return;
        var id=personal?PlayerId:CargoId;
        var count=personal?Have(kind):PackCount(kind);
        if(count<=0||id==null){Tell("That stack is no longer available");return;}
        Issue(new Operation("drop",id,Item:kind,Count:all?count:1,
            Expected:count.ToString(CultureInfo.InvariantCulture)));
    }

    string DropFromBag(Member u,Operation op,out string note)
    {
        note=null;
        if(Riding(u))return "Dismount to drop items";
        if(op.Item==null||op.Count is <1 or >Cargo.MaxStack)return "Choose a stack";
        var bag=u.Bag;
        var chest=FindChest(op.Id);
        if(chest!=null){
            if(!CanReachChest(u,chest))return "Move closer to the chest";
            bag=chest.Items;
        }else if(op.Id!=u.Id){
            var target=FindPack(op.Id);
            if(!Accessible(u,target))return "Stand within reach of the tame";
            if(target.Rider!=null)return "Wait until the rider dismounts";
            if(target.Pack.Gear==null)return "That pack is no longer fitted";
            bag=target.Pack.Items;
        }
        int held=bag.GetValueOrDefault(op.Item);
        if(op.Count>held||op.Expected!=held.ToString(CultureInfo.InvariantCulture))
            return "Stack changed   ·   Check the pack";

        // Keep a drop on the player's side of closed gates, even if the
        // inventory was opened while facing a wall. Try clear ground nearby.
        var forward=new Vector2(-Mathf.Sin(u.Angle),-Mathf.Cos(u.Angle));
        var from=Flat(u.Body.Position);
        for(int ring=0;ring<2;ring++)for(int i=0;i<13;i++){
            int offset=i%2==0 ? i/2 : -(i+1)/2;
            var at=from+forward.Rotated(offset*.46f)*(ring==0?1.82f:1.02f);
            if((!Survival && at.DistanceTo(Camp.Depot)<1.45f)||!ClearFor(u,at,.32f)||HunterOccupies(at,.32f))continue;
            var pos=Surface(at);
            if(Mathf.Abs(pos.Y-u.Body.Position.Y)>1.05f||!Sight(u,pos+Vector3.Up*.25f))continue;
            var near=Danger.Caches.Find(c=>Flat(c.Pos.Vec()).DistanceSquaredTo(at)<.74f*.74f);
            if(near!=null){
                if(!near.Loose||!near.Items.ContainsKey(op.Item)||!Cargo.HasRoom(near.Items,op.Item,op.Count)||
                   !Sight(u,Surface(Flat(near.Pos.Vec()),.25f)))continue;
                Cargo.Add(near.Items,op.Item,op.Count);
            }else{
                Danger.Caches.Add(new(RecordFormat.Id(),u.Id,new Point(pos),
                    new(){{op.Item,op.Count}},Loose:true));
            }
            Cargo.Add(bag,op.Item,-op.Count);
            if(chest!=null)Changed();
            note="Dropped "+Cargo.Label(op.Item)+"   × "+op.Count+"   ·   Aim at the pouch and press E";
            return null;
        }
        return "Move to clear ground to drop items";
    }

    // Deliberate aim prevents a dropped item from stealing E while the
    // player is trying to ride, build, use a gate or harvest nearby.
    bool TargetDrop()
    {
        DeathCache selected=null;
        float best=float.PositiveInfinity;
        var eye=Camera.Position;
        var aim=-Camera.Basis.Z;
        foreach(var c in Danger.Caches){
            if(!c.Loose || Flat(c.Pos.Vec()-Walker.Position).LengthSquared()>3.5f*3.5f)continue;
            var p=Surface(Flat(c.Pos.Vec()),.25f);
            if(Walker.Position.DistanceTo(p)>3.5f)continue;
            var delta=p-eye;
            float depth=delta.Dot(aim);
            if(depth<=0)continue;
            float miss=(delta-aim*depth).Length();
            float score=miss+depth*.025f;
            if(miss>.56f||score>=best||!Sight(me,p))continue;
            best=score;
            selected=c;
        }
        if(selected==null)return false;
        var (kind,count)=selected.Items.First();
        recoveryTarget=selected.Id;
        Hint="E   Pick up "+Cargo.Label(kind)+"   × "+count;
        Tip=Cargo.Kg(Cargo.Weight(selected.Items))+"   ·   Dropped stack";
        return true;
    }
}
