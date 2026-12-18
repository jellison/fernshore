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
        public float Energy=1,Angle,Look;
        public bool Tired,Released;
        public Dictionary<string,int> Bag=new();
        public InputState Control=new();
        public double LastInput=-10;
        public Member(string id,CharacterBody3D body,WalkerVisual skin){Id=id;Body=body;Skin=skin;}
        public void Apply(UserPose user){
            Body.Position=user.Pos.Vec();Body.Velocity=Vector3.Zero;
            Bag=user.Bag??new();
            Angle=user.Angle;Look=user.Pitch;Energy=user.Energy;Tired=user.Tired;Released=false;
        }
        public UserPose Pose()=>new(Id,new Point(Body.Position),Angle,Look,Energy,Tired,Flat(Body.Velocity).Length(),Bag);
        public bool Sprint(float dt,bool moving,bool held){
            if(!held)Released=true;
            if(Tired && Released && Energy>=.25f)Tired=false;
            if(!moving || !held || Tired){Energy=Min(1f,Energy+.18f*dt);return false;}
            Energy=Max(0f,Energy-.11f*dt);
            if(Energy>0)return true;
            Released=false;Tired=true;return false;
        }
    }
    Member me;
    readonly Dictionary<string,Member> players=new();
    public float Stamina { get=>me?.Energy??1;set {if(me!=null)me.Energy=value;} }
    public bool Exhausted=>me?.Tired==true;
    public bool Mounted=>SeatId!=null && SeatId==PlayerId;
    public bool Following=>LeaderId!=null && LeaderId==PlayerId;
    Member MakeVisitor(string id){
        var body=Person("Traveler",PlayerRadius,1.79f,8,23,new(0,8.3f));
        var visual=new WalkerVisual();
        body.AddChild(visual);
        var person=new Member(id,body,visual);
        if(sleeping.Remove(id,out var prior))person.Apply(prior);
        if(!IsGuest)EnsureSpace(person);
        players.Add(id,person);
        return person;
    }
    bool ClearFor(Member u, Vector2 p,float r) {
        return !HerdAt(p,r) && Dry(p) && Stock.Passable(p,r) && !Trees.Blocked(p.X,p.Y,r)
            && Flat(Dino.Position).DistanceTo(p)>DinoRadius+r &&
            players.Values.All(other=>other==u||other.Id==SeatId||Flat(other.Body.Position).DistanceTo(p)>r+PlayerRadius);
    }
    void EnsureSpace(Member u){
        var orig=Flat(u.Body.Position);
        if(ClearFor(u,orig,PlayerRadius)) {
            float ground=Land.Height(orig.X,orig.Y);
            if(u.Body.Position.Y<ground)u.Body.Position=Surface(orig,.015f);
            return;
        }
        foreach(var center in new[]{orig,new Vector2(0,8.3f)}) {
            for(int ring=1;ring<=16;ring++)for(int j=0;j<16;j++) {
                var p=center+Vector2.FromAngle(j*Tau/16)*ring*1.8f;
                if(ClearFor(u,p,.42f)){u.Body.Position=Surface(p,.045f);return;}
            }
        }
    }
    void Seating(){
        foreach(var u in players.Values){
            bool seated=SeatId==u.Id;
            u.Body.CollisionLayer=seated?0u:8u;
            u.Body.CollisionMask=seated?0u:23u;
            if(seated){u.Body.Velocity=Vector3.Zero;u.Body.Position=Dino.Position+Vector3.Up*2;}
            u.Skin.Visible=!seated && u!=me;
        }
        art.SetRider(SeatId!=null);
    }
    string Seat(Member u,bool ride) {
        if(ride){
            if(SeatId!=null)return "The saddle is occupied";
            LeaderId=null;SeatId=u.Id;Blocked=false;crossing=null;blockedTime=angleGlide=0;
            u.Angle=Dino.Rotation.Y;u.Look=-.22f;
        } else {
            if(SeatId!=u.Id)return "You are on foot";
            Vector3? spot=null;
            for(int i=0;i<12;i++){
                var p=Flat(Dino.Position)+Vector2.FromAngle(-Dino.Rotation.Y+i*Tau/12)*2.1f;
                if(ClearFor(u,p,.44f)&&Abs(Land.Height(p.X,p.Y)-Dino.Position.Y)<1.3f){
                    spot=Surface(p,.08f);break;
                }
            }
            if(spot==null)return "Find space to dismount";
            SeatId=null;
            u.Body.Position=spot.Value;
            var face=u.Body.Position-Dino.Position;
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
            u.Angle=input.Angle;u.Look=input.Pitch;
            var wish=new Vector3(input.X,0,input.Z).LimitLength(1);
            var running=u.Sprint(dt,wish.LengthSquared()>.0025f,input.Run);
            if(SeatId==u.Id) {
                if(wish.Length()>.05f){
                    Dino.Rotation=new(0,Mathf.LerpAngle(Dino.Rotation.Y,Atan2(-wish.X,-wish.Z),1-Exp(-6*dt)),0);
                    drive=wish*(running?10:5.7f);
                }
            }else{
                Drive(u.Body,wish*(running?7.5f:4.7f),dt,input.Jump);
                if(u!=me || shoulder){
                    var stride=Flat(u.Body.GetRealVelocity());
                    float head=(u!=me||Mode==Tool.Explore)&&stride.Length()>.15f?Atan2(-stride.X,-stride.Y):u.Angle;
                    AnimateVisitor(u,head,u.Body.IsOnFloor()?stride.Length():0,dt);
                }
            }
            if(input.Jump)u.Control=input with {Jump=false};
        }
        if(LeaderId!=null && players.TryGetValue(LeaderId,out var leader)){
            Vector2 dest=AimFollow(Flat(Dino.Position),Flat(leader.Body.Position));
            Vector2 diff=dest-Flat(Dino.Position);
            float dist=diff.Length();
            float speed=Math.Clamp((dist-(crossing!=null?.08f:3.05f))*2.0f,0,crossing!=null?3.1f:7.8f);
            if(crossing!=null&&crossing.Gap<DinoRadius*2 && dist<.36f) {speed=0;Blocked=true;}
            else Blocked=blockedTime>.76f;
            if(speed>.08f){
                var d=diff.Normalized();drive=new(d.X*speed,0,d.Y*speed);
                Dino.Rotation=new(0,Mathf.LerpAngle(Dino.Rotation.Y,Atan2(-d.X,-d.Y),1-Exp(-5*dt)),0);
            }
        }
        Drive(Dino,drive,dt,false);
        float dinoSpeed=Flat(Dino.GetRealVelocity()).Length();
        blockedTime=drive.Length()>1&&dinoSpeed<.25f?blockedTime+dt:0;
        angleGlide=Mathf.Lerp(angleGlide,dinoSpeed,1-Exp(-10*dt));
        if(SeatId!=null)players[SeatId].Body.Position=Dino.Position+Vector3.Up*2;
        UpdateObjective();
    }
    void AnimateVisitor(Member u,float head,float speed,float dt){
        u.Skin.Rotation=new Vector3(0,Mathf.LerpAngle(u.Skin.Rotation.Y,head,1-Exp(-16*dt)),0);
        u.Skin.Animate(dt,speed);
    }
}
