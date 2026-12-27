using Godot;
using System;
using System.Linq;
using System.Collections.Generic;
using static System.MathF;

public partial class Expedition
{
    private sealed class Member {
        public readonly string Id;
        public readonly CharacterBody3D Body;
        public readonly WalkerVisual Skin;
        public readonly Column Escort=new();
        public float Energy=1,Angle,Look;
        public float Hp=100;
        public double LastHurt=-30,NextDodge,NextCall,StepEnd;
        public Vector3 Evasion;
        public int Deaths;
        public void SetVitals(UserPose p){
            Hp=p.Health;LastHurt=p.LastHurt;NextDodge=p.NextDodge;NextCall=p.NextCall;Deaths=p.Deaths;
            Belt=p.Belt?.ToArray()??new string[8];Selected=p.Selected;LastShot=p.LastShot;Focus=p.Focus;
        }
        public bool Tired,Released;
        public string[] Belt=new string[8];
        public int Selected=-1;
        public double LastShot=-30,ChopStart=-30,LastChopRequest=-30;
        public string ChopTarget;
        public double JabStart=-30;
        public Operation PendingJab;
        public bool JabShoulder;
        public bool Focus;
        public string Held=>Selected is >=0 and <8 && Belt[Selected] is string k && Bag.GetValueOrDefault(k)>0?k:null;
        public void PruneBelt(){
            for(int i=0;i<8;i++)if(Belt[i]!=null&&Bag.GetValueOrDefault(Belt[i])<=0)Belt[i]=null;
            if(Held==null)Selected=-1;
        }
        public Dictionary<string,int> Bag=new();
        public InputState Control=new();
        public double LastInput=-10;
        public Pinch Pinch=new();
        public Member(string id,CharacterBody3D body,WalkerVisual skin){Id=id;Body=body;Skin=skin;}
        public void Apply(UserPose user){
            Body.Position=user.Pos.Vec();Body.Velocity=Vector3.Zero;
            SetVitals(user);Bag=user.Bag??new();
            Angle=user.Angle;Look=user.Pitch;Energy=user.Energy;Tired=user.Tired;Released=false;
        }
        public UserPose Pose()=>new(Id,new Point(Body.Position),Angle,Look,Energy,Tired,Flat(Body.Velocity).Length(),Bag,Hp,LastHurt,NextDodge,NextCall,Deaths,Belt.ToArray(),Selected,LastShot,Focus);
        public bool Sprint(float dt,bool moving,bool held,HerdPose animal){
            float left=animal?.Energy??Energy;
            if(animal!=null)animal.Winded=Max(0,animal.Winded-dt);
            if(!held)Released=true;
            if(Tired && Released && left>=.25f)Tired=false;
            if(!moving || !held || Tired || animal?.Winded>0){
                if(animal==null)Energy=Min(1f,Energy+.18f*dt);
                else animal.Energy=Min(1f,left+dt*(moving?.18f:CoastKit.RestRate(animal.Trait)));
                return false;
            }
            float drain=animal==null ? .11f : 1f/(6+.3f*(animal.Wild[1]+animal.Bonus[1]));
            left=Max(0f,left-drain*dt);
            if(animal==null)Energy=left;else animal.Energy=left;
            if(left>0)return true;
            if(animal!=null)animal.Winded=CoastKit.FatigueTime(animal.Trait);
            Released=false;Tired=true;return false;
        }
    }
    Member me;
    readonly Dictionary<string,Member> players=new();
    public float Stamina {
        get=>RideHerd(me)?.State.Energy??me?.Energy??1;
        set {if(RideHerd(me) is {} b)b.State.Energy=value;else if(me!=null)me.Energy=value;}
    }
    public bool Exhausted=>me?.Tired==true||RideHerd(me)?.State.Winded>0;
    public bool Mounted=>Riding(me);
    public bool Following=>LeaderId!=null && LeaderId==PlayerId;
    Member MakeVisitor(string id){
        var body=Person("Traveler",PlayerRadius,1.79f,8,23,Surface(Land.Landing,.04f));
        var visual=new WalkerVisual();
        body.AddChild(visual);
        var person=new Member(id,body,visual);
        if(sleeping.Remove(id,out var prior))person.Apply(prior);
        else if(Land.Continental){person.Angle=LandingYaw;person.Look=-.075f;}
        if(!IsGuest)EnsureSpace(person);
        players.Add(id,person);
        return person;
    }
    bool ClearFor(Member u, Vector2 p,float r) {
        return !HerdAt(p,r) && Dry(p) && Stock.Passable(p,r) && !Trees.Blocked(p.X,p.Y,r)
            && (Survival || Flat(Dino.Position).DistanceTo(p)>DinoRadius+r) &&
            players.Values.All(other=>other==u||Riding(other)||Flat(other.Body.Position).DistanceTo(p)>r+PlayerRadius);
    }
    void EnsureSpace(Member u){
        var orig=Flat(u.Body.Position);
        PrimeGround(orig);
        if(ClearFor(u,orig,PlayerRadius)) {
            float ground=Land.Height(orig.X,orig.Y);
            if(u.Body.Position.Y<ground)u.Body.Position=Surface(orig,.015f);
            return;
        }
        foreach(var center in new[]{orig,Land.Landing}) {
            for(int ring=1;ring<=16;ring++)for(int j=0;j<16;j++) {
                var p=center+Vector2.FromAngle(j*Tau/16)*ring*1.8f;
                if(ClearFor(u,p,.42f) && !Land.Steep(p,.42f)){u.Body.Position=Surface(p,.045f);return;}
            }
        }
    }
    // A rider link belongs to the animal. Both the server and guests derive
    // the player's position, collision and camera from that same link.
    Beast RideHerd(Member u){
        if(u!=null)foreach(var b in herd)if(b.State.Rider==u.Id)return b;
        return null;
    }
    CharacterBody3D RideBody(Member u)=>u!=null && SeatId==u.Id ? Dino : RideHerd(u)?.Body;
    bool Riding(Member u)=>RideBody(u)!=null;
    bool Overloaded(Member u)=>Cargo.Weight(u.Bag)>Cargo.Limit;
    void Seating(){
        foreach(var u in players.Values){
            var mount=RideBody(u);
            bool seated=mount!=null;
            u.Body.CollisionLayer=seated?0u:8u;
            u.Body.CollisionMask=seated?0u:23u;
            if(seated){u.Body.Velocity=Vector3.Zero;u.Body.Position=mount.Position+Vector3.Up*2;}
            u.Skin.Visible=!seated && u!=me;
        }
        art?.SetRider(SeatId!=null);
        foreach(var b in herd)b.Skin?.SetRider(b.State.Rider!=null);
    }
    string MountAnimal(Member u,string id){
        if(id==null)return "Animal unavailable";
        Beast b=id==DinoId ? null : herd.Find(x=>x.State.Id==id);
        if(id!=DinoId && b==null)return "Animal unavailable";
        if(b!=null && b.State.Trait==null)return "That animal is still wild";
        var mount=b?.Body??Dino;
        if(u.Body.Position.DistanceTo(mount.Position)>4.9f)return "Approach "+(b?.Name??"Bracken");
        if(!Sight(u,mount.Position+Vector3.Up*1.7f))return "The saddle is blocked";
        return Seat(u,true,b);
    }
    void ReleaseSeat(Member u){
        if(SeatId==u.Id)SeatId=null;
        else if(RideHerd(u) is {} b)b.State.Rider=null;
    }
    string Seat(Member u,bool ride,Beast b=null) {
        if(ride){
            if(b==null && Survival)return "Animal unavailable";
            if(Down(b?.State.Id??DinoId))return "This Parasaur cannot stand";
            if(Impaired(b?.State.Id??DinoId))return "Let your Parasaur recover before riding";
            if(Riding(u))return "Dismount first";
            if((b==null?SeatId:b.State.Rider)!=null)return "The saddle is occupied";
            var pack=b==null?brackenPack:b.State.Pack;
            if(pack?.Gear!="saddle")return "Equip a Parasaur saddle first";
            if(Cargo.Weight(u.Bag)+Cargo.Weight(pack.Items)>Cargo.Capacity(pack.Gear,b?.State))
                return "Too heavy to ride   ·   Unload cargo or lighten your satchel";
            u.Selected=-1;u.Focus=false;
            if(b==null){
                LeaderId=null;SeatId=u.Id;ResetFollower(DinoId);angleGlide=0;
            } else {
                b.State.Leader=null;b.State.Mood="wait";ResetFollower(b.State.Id);b.State.Rider=u.Id;
            }
            u.Angle=(b?.Body??Dino).Rotation.Y;u.Look=-.22f;
        } else {
            var mount=RideBody(u);
            if(mount==null)return "You are on foot";
            Vector3? spot=null;
            for(int i=0;i<12;i++){
                var p=Flat(mount.Position)+Vector2.FromAngle(-mount.Rotation.Y+i*Tau/12)*2.1f;
                if(!ClearFor(u,p,.44f)||Abs(Land.Height(p.X,p.Y)-mount.Position.Y)>=1.3f)continue;
                // A clear landing behind a low wall is still unreachable.
                using var path=PhysicsRayQueryParameters3D.Create(mount.Position+Vector3.Up*1.2f,Surface(p,1.2f),7);
                if(GetWorld3D().DirectSpaceState.IntersectRay(path).Count!=0)continue;
                spot=Surface(p,.08f);break;
            }
            if(spot==null)return "Find space to dismount";
            ReleaseSeat(u);
            u.Body.Position=spot.Value;
            var face=u.Body.Position-mount.Position;
            u.Angle=Atan2(face.X,face.Z);u.Look=-.08f;
        }
        Seating();
        if(u==me){SetTool(Tool.Explore);yaw=u.Angle;pitch=u.Look;lookBack=false;Notice="";SetView(true);}
        return null;
    }
    void MoveParty(float dt){
        Vector3 drive=Vector3.Zero;
        foreach(var u in players.Values){
            var input=Seconds-u.LastInput>.5 ? new InputState(Angle:u.Angle,Pitch:u.Look) : u.Control;
            u.Angle=input.Angle;u.Look=input.Pitch;u.Focus=input.Focus&&u.Held=="pipe";
            var wish=new Vector3(input.X,0,input.Z).LimitLength(1);
            if(Flying && u==me){
                Fly(wish,dt);
                u.Pinch=new();
                AnimateVisitor(u,u.Angle,0,dt);
                continue;
            }
            var ridden=RideHerd(u);
            var mount=ridden?.Body??(SeatId==u.Id?Dino:null);
            bool heavy=mount==null && Overloaded(u);
            bool moving=wish.LengthSquared()>.0025f;
            var body=mount??u.Body;
            if(Easing(u,body,dt)){
                if(ridden!=null)ridden.State.Pos=new Point(body.Position);
                if(mount!=null)u.Body.Position=mount.Position+Vector3.Up*2;
                else AnimateVisitor(u,u.Angle,0,dt);
                u.Control=input with {Jump=false};
                continue;
            }
            var running=u.Sprint(dt,moving&&!heavy,input.Run,ridden?.State);
            if(u.StepEnd>Seconds&&mount==null){
                u.Body.Velocity=new Vector3(u.Evasion.X,u.Body.Velocity.Y,u.Evasion.Z);
                Drive(u.Body,u.Evasion,dt,false);
                WatchPinch(u,u.Body,u.Evasion);
                AnimateVisitor(u,u.Angle,Flat(u.Body.GetRealVelocity()).Length(),dt,true);
                u.Control=input with {Jump=false};continue;
            }
            if(mount!=null) {
                if(moving)
                    mount.Rotation=new(0,Mathf.LerpAngle(mount.Rotation.Y,Atan2(-wish.X,-wish.Z),1-Exp(-6*dt)),0);
                Vector3 target=moving ? wish*(running?10:5.7f) : Vector3.Zero;
                if(ridden==null)drive=target;
                else {
                    Drive(mount,target,dt,false);
                    WatchPinch(u,mount,wish);
                    ridden.State.Pos=new Point(mount.Position);
                    ridden.State.Angle=mount.Rotation.Y;
                    ridden.State.Speed=Flat(mount.GetRealVelocity()).Length();
                    u.Body.Position=mount.Position+Vector3.Up*2;
                }
            }else{
                Drive(u.Body,wish*(heavy?.95f:running?7.5f:4.7f),dt,input.Jump&&!heavy);
                WatchPinch(u,u.Body,wish,input.Jump&&!heavy);
                if(!Dedicated){
                    var stride=Flat(u.Body.GetRealVelocity());
                    float head=u.Held is not ("pipe" or "axe" or "spear")&&(u!=me||Mode==Tool.Explore)&&stride.Length()>.15f?Atan2(-stride.X,-stride.Y):u.Angle;
                    AnimateVisitor(u,head,stride.Length(),dt);
                }
            }
            if(input.Jump)u.Control=input with {Jump=false};
        }
        PrepareFollowers();
        if(Survival)return;
        if(LeaderId!=null && players.TryGetValue(LeaderId,out var leader)){
            var velocity=SteerFollower(DinoId,Dino,leader,dt);
            drive=new(velocity.X,0,velocity.Y);
            if(velocity.LengthSquared()>.01f)
                Dino.Rotation=new(0,Mathf.LerpAngle(Dino.Rotation.Y,Face(velocity),1-Exp(-5*dt)),0);
        }
        Blocked=FollowProblem(DinoId)!=null;
        if(Impaired(DinoId))drive=drive.LimitLength(2.7f);
        var rider=SeatId==null?null:players[SeatId];
        if(!Down(DinoId) && rider?.Pinch.Goal==null){
            Drive(Dino,drive,dt,false);
            if(rider!=null)WatchPinch(rider,Dino,drive);
        }
        float dinoSpeed=Flat(Dino.GetRealVelocity()).Length();
        angleGlide=Mathf.Lerp(angleGlide,dinoSpeed,1-Exp(-10*dt));
        if(SeatId!=null)players[SeatId].Body.Position=Dino.Position+Vector3.Up*2;
        UpdateObjective();
    }
    void AnimateVisitor(Member u,float head,float speed,float dt,bool dodging=false){
        if(Dedicated)return;
        u.Skin.Rotation=new Vector3(0,Mathf.LerpAngle(u.Skin.Rotation.Y,head,1-Exp(-16*dt)),0);
        u.Skin.HoldSpear(u.Held=="spear",JabPhase(u),u.JabShoulder);
        u.Skin.HoldAxe(u.Held=="axe",ChopPhase(u));
        u.Skin.HoldPipe(u.Held=="pipe",u.Focus,Recoil(u),u.Look);
        u.Skin.Carry(u.Held, u==me ? ToolStroke() : 0);
        bool airborne=IsGuest ? Settled(Flat(u.Body.Position)) && u.Body.Position.Y-Land.Height(u.Body.Position.X,u.Body.Position.Z)>.16f : !u.Body.IsOnFloor();
        u.Skin.Animate(dt,speed,airborne,dodging);
    }
}
