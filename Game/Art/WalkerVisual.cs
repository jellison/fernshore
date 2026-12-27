using Godot;
using static Godot.Mathf;

/// <summary>Distance-driven travel and independent upper-body actions for the on-foot player.</summary>
public partial class WalkerVisual : Node3D
{
    private const float WalkStride=1.35f, RunStride=2.98f, SprintStride=4f;
    private TravelerRig figure;
    private Boot left,right;
    private int cape;
    private System.Func<float,float,float,float> ground;
    private MeshInstance3D pipe,axe,spear;
    private TravelerRig.Limb rightArm;
    private Transform3D handRest;
    private bool wieldAxe,wieldSpear,shoulderJab;
    private float chop,jab;
    private MeshInstance3D carried;
    private float stroke, reach;
    private string item;
    private static readonly Vector3 GripCenter = new(-.318f,.800f,.058f);
    private Transform3D inverseHead;
    private Vector3 last;
    private float phase,clock,speed,motion,run,dash,air,grip,raise,dodge,heading,lastYaw,turn;
    private float pitch,kick;
    private bool held,aim,tracking,reverse;
    internal bool Footfall {get; private set;}
    internal Skeleton3D Rig => figure?.Rig;

    public override void _Ready()
    {
        for(Node p=GetParent();p!=null;p=p.GetParent())
            if(p is Expedition game)
            {
                if(game.Dedicated)return;
                ground=game.Underfoot;
                break;
            }
        figure=new TravelerRig(this);
        rightArm=new TravelerRig.Limb(figure,"Hand.R");
        handRest=Rig.GetBoneGlobalRest(Rig.FindBone("Hand.R"));
        left=new Boot(figure,".L",1);
        right=new Boot(figure,".R",-1);
        inverseHead=Rig.GetBoneGlobalRest(figure.Head).AffineInverse();
        cape=Rig.FindBone("Cape");
        Pose(0,0,0);
    }

    internal void Carry(string key,float swing)
    {
        stroke=swing;
        if(key==item)return;
        item=key is "hammer" or "hoe" or "bloom"?key:null;
        if(item==null){
            if(carried!=null)carried.Visible=false;
            return;
        }
        if(carried==null) Rig.AddChild(carried=FieldKit.Part("Carried"));
        carried.Mesh=FieldKit.Shape(item);
    }

    public void HoldSpear(bool equipped,float phase,bool shoulder=false){
        shoulderJab=shoulder;
        wieldSpear=equipped;
        jab=phase;
    }

    public void HoldAxe(bool equipped,float phase){
        wieldAxe=equipped;
        chop=phase;
    }

    public void HoldPipe(bool equipped,bool aiming,float recoil,float look=0)
    {
        held=equipped;
        aim=held && aiming;
        pitch=Clamp(look,-1.18f,.72f);
        kick=Clamp(recoil,0,1);
    }

    public void Animate(double delta,float reported,bool airborne=false,bool dodging=false)
    {
        Footfall=false;
        if(figure==null || delta<=0)return;
        float dt=Min((float)delta,.12f);
        var root=GlobalTransform;
        var travel=root.Basis.Inverse()*(root.Origin-last);
        last=root.Origin;
        float distance=Expedition.Flat(travel).Length();
        bool reset=!tracking || distance>.34f+dt*13 || Abs(travel.Y)>.72f;
        if(reset)distance=0;
        float pace=reset?Abs(reported):distance/dt;
        speed=reset?pace:Lerp(speed,Min(10,pace),1-Exp(-24*dt));
        motion=MoveToward(motion,SmoothStep(.03f,.63f,speed),dt*7.3f);
        run=MoveToward(run,SmoothStep(1.53f,4.34f,speed),dt*5.65f);
        dash=MoveToward(dash,SmoothStep(4.9f,7.25f,speed),dt*4.7f);
        grip=MoveToward(grip,held?1:0,dt*6.8f);
        reach=MoveToward(reach,item!=null && !held?1:0,dt*7);
        raise=MoveToward(raise,aim || held && kick>0?1:0,dt*8.2f);
        dodge=MoveToward(dodge,dodging?1:0,dt*(dodging?11:6.5f));
        air=MoveToward(air,airborne?1:0,dt*8.8f);

        // Keep the boots moving in the direction travelled while the head
        // and reed pipe face the reticle. Hysteresis at a sideways step keeps
        // small changes in heading from reversing stride on adjacent ticks.
        bool fixedGaze=held || wieldAxe || wieldSpear || dodging;
        float yaw=Atan2(root.Basis.Z.X,root.Basis.Z.Z);
        float angle=0;
        if(distance>.0001f)
        {
            float forward=-travel.Z/distance;
            reverse=fixedGaze && forward<(reverse?.04f:-.22f);
            angle=reverse?Atan2(travel.X,travel.Z):Atan2(-travel.X,-travel.Z);
            if(fixedGaze) angle=Clamp(angle,-Pi*.5f,Pi*.5f);
        }
        else reverse=false;
        heading=reset ? angle : Wrap(LerpAngle(heading+lastYaw-yaw,angle,1-Exp(-21*dt)),-Pi,Pi);
        lastYaw=yaw;
        turn=Lerp(turn,dodging?travel.X/Max(distance,.0001f):0,1-Exp(-27*dt));
        figure.Model.Rotation=new Vector3(0,Pi+heading,0);

        float jogging=SmoothStep(0,1,run);
        float sprint=SmoothStep(0,1,dash);
        float stride=Lerp(Lerp(WalkStride,RunStride,jogging),SprintStride,sprint);
        float next=phase+Min(distance/stride,dt*2.48f)*(reverse?-1:1)*(1-.7f*air);
        float contact=reverse ? Lerp(Lerp(.608f,.312f,jogging),.228f,sprint) : 0;
        Footfall=!reset && !airborne && !dodging && air<.2f &&
            Floor((phase-contact)*2)!=Floor((next-contact)*2);
        phase=next-Floor(next);
        clock+=dt;
        tracking=true;
        if(!IsVisibleInTree())return;
        Pose(SmoothStep(0,1,motion),jogging,sprint);
        if(reset)ResetPhysicsInterpolation();
    }

    private void Pose(float moving,float jogging,float sprint)
    {
        var pose=figure.Pose;
        var clips=figure.Clips;
        float airborne=SmoothStep(0,1,air);
        for(int j=0;j<pose.Length;j++)
        {
            var t=jogging>=1?clips.Run.Sample(j,phase):clips.Walk.Sample(j,phase);
            if(jogging>0 && jogging<1)t=t.InterpolateWith(clips.Run.Sample(j,phase),jogging);
            if(sprint>0)t=t.InterpolateWith(clips.Sprint.Sample(j,phase),sprint);
            if(moving<1)t=clips.Idle.Sample(j,clock/3).InterpolateWith(t,moving);
            if(airborne>0)t=t.InterpolateWith(clips.Air.Sample(j,clock),airborne);
            pose[j]=t;
        }

        // Use the running base for evasion, bending the hips and leaning
        // sideways into the step while the chest stays facing the threat.
        float duck=SmoothStep(0,1,dodge);
        if(duck>0)
        {
            pose[figure.Pelvis].Origin.Y-=duck*.092f;
            var hip=pose[figure.Pelvis].Basis;
            var brace=Basis.FromEuler(new(.117f*duck,-.68f*heading*duck,.23f*turn*duck));
            pose[figure.Spine].Basis=hip.Inverse()*brace*hip*pose[figure.Spine].Basis;
        }
        if(grip>0&&!wieldAxe&&!wieldSpear)UpperBody(moving,jogging,sprint);
        if(wieldAxe)ChopPose();
        else if(axe!=null)axe.Visible=false;
        if(wieldSpear)JabPose();
        else if(spear!=null)spear.Visible=false;
        figure.Resolve();

        if(reach>0&&!wieldAxe&&!wieldSpear&&!held)RightHand(moving);
        // Follow the same editable height field as the collider. Drop out of
        // alignment on raised structures, in flight or in a flat study scene.
        float level=ground==null?0:ground(last.X,last.Z,last.Y)-last.Y;
        bool support=ground!=null && Abs(level)<.17f && airborne<1;
        figure.Model.Position=Vector3.Up*(support?level*(1-airborne):0);
        if(support)
        {
            var frame=Rig.GlobalTransform;
            left.Adapt(ground,frame,1-airborne);
            right.Adapt(ground,frame,1-airborne);
        }
        figure.Apply();
        UpdatePipe();
    }

    private void JabPose()
    {
        if(spear==null)Rig.AddChild(spear=new MeshInstance3D{Name="FlintSpear",Mesh=FieldKit.Shape("spear"),MaterialOverride=FieldKit.Paint,Layers=3});
        spear.Visible=true;
        var (draw,thrust)=HandGear.JabWeights(jab);
        var facing=new Basis(Vector3.Up,-heading);
        var pose=figure.Pose;
        var hip=pose[figure.Pelvis].Basis;
        var lean=new Basis(Vector3.Up,.46f*thrust-.35f*draw)*new Basis(Vector3.Right,.16f*thrust);
        pose[figure.Spine].Basis=hip.Inverse()*facing*lean*hip*pose[figure.Spine].Basis;
        figure.Resolve();

        // The rig faces +Z. Lead with the shoulder, rolling the wrist as
        // the elbow straightens. Attach the shaft to the solved palm.
        // Turn the thrust toward the offset over-the-shoulder reticle.
        var aim=facing*new Basis(Vector3.Up,shoulderJab?-.46f*thrust:0)*new Basis(Vector3.Right,-pitch);
        var reach=new Vector3(-.38f,-.23f,.28f)+new Vector3(-.06f,.05f,-.36f)*draw+
            new Vector3(.19f,.22f,.53f)*thrust;
        var palm=new Vector3(-.318f,.8f,.058f);
        var wrist=aim*new Basis(Vector3.Right,-1.45f)*new Basis(Vector3.Up,.32f*thrust);
        var gripPoint=facing*new Vector3(0,1.39f,0)+aim*reach;
        rightArm.Reach(new Transform3D(wrist*handRest.Basis,gripPoint+wrist*(handRest.Origin-palm)),
            facing*new Vector3(-.88f,-1,-.38f));
        figure.Resolve();
        var contact=rightArm.Contact*handRest.AffineInverse()*palm;
        var shaft=aim*new Basis(Vector3.Up,Pi+.14f)*new Basis(Vector3.Right,.24f*(1-thrust));
        spear.Transform=new Transform3D(shaft,contact);
    }

    private void ChopPose()
    {
        if(axe==null)Rig.AddChild(axe=new MeshInstance3D{Name="FlintAxe",Mesh=FieldKit.Shape("axe"),MaterialOverride=FieldKit.Paint,Layers=3});
        axe.Visible=true;
        var (wind,strike)=HandGear.ChopWeights(chop);
        var pose=figure.Pose;
        // The rig faces +Z. Rotate the shoulders into the cut, leaving the
        // existing lower-body locomotion and ground alignment intact.
        var turnBody=new Basis(Vector3.Up,-heading-.44f*wind+.48f*strike);
        var pelvis=pose[figure.Pelvis].Basis;
        pose[figure.Spine].Basis=pelvis.Inverse()*turnBody*new Basis(Vector3.Right,.13f*strike-.08f*wind)*
            pelvis*pose[figure.Spine].Basis;
        figure.Resolve();
        Vector3 palm=new(-.318f,.8f,.058f);
        // A bent elbow leads the downswing. The hand travels over the
        // shoulder and across the chest before the wrist rolls through.
        float sweep=.55f*wind-.24f*strike;
        var plane=new Basis(Vector3.Back,sweep);
        float pitch=.64f-1.12f*wind+1.52f*strike;
        var gripPoint=new Vector3(-.24f,1.32f,.12f)+
            new Vector3(-.09f-.14f*wind+.34f*strike,.37f*Cos(pitch),.39f*Sin(pitch))+
            new Vector3(0,-.58f,0)*(1-wind-strike);
        var facing=new Basis(Vector3.Up,-heading);
        float arc=.28f-1.14f*wind+.76f*strike;
        var wrist=facing*plane*new Basis(Vector3.Right,-1.32f+.65f*arc);
        rightArm.Reach(new Transform3D(wrist*handRest.Basis,facing*gripPoint+wrist*(handRest.Origin-palm)),
            facing*new Vector3(-.65f,-1,-.5f));
        figure.Resolve();
        // Anchor to the solved palm even at the arm's extension limit.
        var contact=rightArm.Contact*handRest.AffineInverse()*palm;
        var handle=facing*new Basis(Vector3.Up,.4f*strike)*plane*new Basis(Vector3.Right,arc)*new Basis(Vector3.Up,Pi/2)*new Basis(Vector3.Right,Pi/2);
        axe.Transform=new Transform3D(handle,contact);
    }

    private void UpperBody(float moving,float jogging,float sprint)
    {
        var clips=figure.Clips;
        var pose=figure.Pose;
        float lift=SmoothStep(0,1,raise);
        float blend=SmoothStep(0,1,grip);
        Transform3D Action(int j)
        {
            var low=clips.Hold.Sample(j,clock/1.5f);
            return lift>0?low.InterpolateWith(clips.Aim.Sample(j,clock/1.5f),lift):low;
        }

        // Cancel the locomotion twist above the belt. Rotate the entire grip
        // around the chest so the lips, palms and pipe remain together as the
        // player looks up and down. Share the offset between two back joints.
        float angle=lift*(pitch+.024f*kick);
        float yaw=Clamp(heading,-Pi*.5f,Pi*.5f);
        var flex=Basis.FromEuler(new Vector3(-.4f*angle,-.56f*yaw,0));
        var face=Basis.FromEuler(new Vector3(-angle,-yaw,0));
        var pelvis=Action(figure.Pelvis).Basis;
        var spine=Action(figure.Spine);
        var rest=pelvis*spine.Basis;
        spine.Basis=pose[figure.Pelvis].Basis.Inverse()*flex*rest;
        for(int j=0;j<pose.Length;j++)
        {
            if(!figure.Upper[j])continue;
            var target=j==figure.Spine?spine:Action(j);
            if(j==figure.Chest)target.Basis=(flex*rest).Inverse()*face*rest*target.Basis;
            pose[j]=pose[j].InterpolateWith(target,blend);
        }
        // The hands follow the sight line. A loose mantle still hangs under
        // gravity, with a little trail from running and turning into the wind.
        var drape=pose[figure.Pelvis].Basis*pose[figure.Spine].Basis*pose[figure.Chest].Basis;
        float liftCloth=moving*(.106f+.128f*jogging+.092f*sprint);
        var settle=new Basis(Vector3.Right,blend*(.72f*angle+liftCloth));
        pose[cape].Basis=drape.Inverse()*settle*drape*pose[cape].Basis;
    }

    private void RightHand(float moving)
    {
        // Follow the body bounce and retain a little natural arm swing.
        // Solve to the grip first, then attach to the resolved hand so the
        // item stays in the fist even at the limb's reach limit.
        var rest=handRest.AffineInverse();
        var hand=rightArm.Contact*rest;
        var palm=hand*GripCenter;
        var target=new Vector3(-.405f,.984f,.285f)+
            (palm-GripCenter)*(.13f+.18f*moving)+
            new Vector3(.065f,-.083f,.185f)*stroke;
        var turn=new Basis(Vector3.Right,-.53f+.56f*stroke);
        var hold=new Transform3D(turn,target-turn*GripCenter);
        rightArm.Reach(rightArm.Contact.InterpolateWith(hold*handRest,SmoothStep(0,1,reach)));
        figure.Resolve();
        if(item==null)return;
        carried.Visible=reach>.35f;
        var gripPose=rightArm.Contact*rest;
        var angle=new Basis(Vector3.Up,Pi+.52f)*new Basis(Vector3.Right,1.17f-1.37f*stroke)
            *new Basis(Vector3.Forward,item=="bloom"?0:1.54f);
        carried.Transform=new Transform3D(gripPose.Basis*turn.Inverse()*angle,gripPose*GripCenter);
    }

    private void UpdatePipe()
    {
        if(wieldAxe||wieldSpear||grip<.78f)
        {
            if(pipe!=null)pipe.Visible=false;
            return;
        }
        if(pipe==null)
        {
            Rig.AddChild(pipe=FieldKit.Part("ReedPipe"));
            pipe.Mesh=FieldKit.Shape("pipe");
        }
        pipe.Visible=true;
        float low=1-SmoothStep(0,1,raise);
        var mouth=new Vector3(0,1.601f,.135f)+low*new Vector3(-.085f,-.212f,.07f);
        var axis=new Basis(Vector3.Right,.30f*low)*new Basis(Vector3.Up,Pi);
        pipe.Transform=figure.World[figure.Head]*inverseHead*new Transform3D(axis,mouth);
    }

    private readonly struct Boot
    {
        private readonly TravelerRig figure;
        private readonly TravelerRig.Limb leg;
        private readonly int toe;
        private readonly Vector3 heel,ball,tip;

        internal Boot(TravelerRig figure,string side,int sign)
        {
            this.figure=figure;
            leg=new(figure,"Foot"+side);
            int foot=figure.Rig.FindBone("Foot"+side);
            toe=figure.Rig.FindBone("Toe"+side);
            var fromHeel=figure.Rig.GetBoneGlobalRest(foot).AffineInverse();
            var fromToe=figure.Rig.GetBoneGlobalRest(toe).AffineInverse();
            heel=fromHeel*new Vector3(sign*.103f,0,-.083f);
            ball=fromHeel*new Vector3(sign*.103f,0,.134f);
            tip=fromToe*new Vector3(sign*.103f,.008f,.197f);
        }

        internal void Adapt(System.Func<float,float,float,float> field,Transform3D frame,float weight)
        {
            var shoe=leg.Contact;
            var back=shoe*heel;
            var front=figure.World[toe]*tip;
            var mid=shoe*ball;
            float sole=Min(back.Y,Min(front.Y,mid.Y));
            if(sole>.36f)return;
            float Ground(Vector3 p)
            {
                var q=frame*p;
                return field(q.X,q.Z,frame.Origin.Y)-frame.Origin.Y;
            }
            float a=Ground(back),b=Ground(front),c=Ground(mid);
            float clearance=Min(back.Y-a,Min(front.Y-b,mid.Y-c));
            float support=weight*(1-SmoothStep(.03f,.155f,Min(sole,clearance)));
            if(support<=0)return;
            float incline=Clamp(Atan2(a-b,Max(.15f,front.Z-back.Z)),-.28f,.28f);
            var rotation=new Basis(Vector3.Right,incline*support);
            // Rotate around the ankle first, then resolve whichever part of
            // the sole comes closest to the ground. Preserve swing clearance.
            float Gap(Vector3 p)
            {
                // Rolling over a toe also moves it horizontally. Sample the
                // ground below its new location, especially on a descent.
                var rotated=shoe.Origin+rotation*(p-shoe.Origin);
                return Ground(rotated)-rotated.Y;
            }
            float difference=Max(Gap(back),Max(Gap(front),Gap(mid)))+Max(0,sole);
            if(Abs(difference)<.0005f && Abs(incline)<.002f)return;
            shoe.Basis=rotation*shoe.Basis;
            shoe.Origin.Y+=Clamp(difference,-.12f,.19f)*support;
            leg.Reach(shoe);
        }
    }
}
