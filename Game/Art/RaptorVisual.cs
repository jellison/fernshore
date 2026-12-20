using Godot;
using static Godot.Mathf;

/// <summary>
/// One skinned Utahraptor. Locomotion advances in metres. The warning,
/// load, strike and landing come from the authoritative encounter clock.
/// </summary>
public partial class RaptorVisual : Node3D
{
    const float WalkStride=1.85f, TrotStride=2.72f, RunStride=4.4f;
    sealed record Actions(MotionClip Idle, MotionClip Walk, MotionClip Trot, MotionClip Run,
                          MotionClip Warning, MotionClip Windup, MotionClip Lunge, MotionClip Recover);
    static Actions clips;
    Node3D frame;
    Skeleton3D rig;
    LivePose display;
    Vector3 previous;
    float phase, time, pace, moving, turn, lag, scan, lower, combat, grade, slope, offset;
    bool tracking, inWorld;
    int neck, skull;
    Basis neckBasis, skullBasis;
    readonly int[] tail=new int[7];
    readonly Basis[] tailBasis=new Basis[7];
    Leg left, right;
    MotionClip held;
    float heldTime;
    internal Skeleton3D Rig => rig;
    public System.Func<float,float,float> Ground { get; set; }

    public override void _Ready()
    {
        inWorld=GetParent() is CharacterBody3D;
        AddChild(frame=new Node3D{Name="HuntPose"});
        var model=GD.Load<PackedScene>("res://Art/Hunter.glb").Instantiate<Node3D>();
        model.RotateY(Pi);
        frame.AddChild(model);
        rig=(Skeleton3D)model.FindChildren("*","Skeleton3D",true,false)[0];
        var player=(AnimationPlayer)model.FindChildren("*","AnimationPlayer",true,false)[0];
        player.CallbackModeProcess=AnimationMixer.AnimationCallbackModeProcess.Manual;
        MotionClip Read(string name,bool loop=true)=>new(player,rig,name,loop);
        clips??=new Actions(Read("Idle"),Read("Walk"),Read("Trot"),Read("Run"),
            Read("Warning",false),Read("Windup",false),Read("Lunge",false),Read("Recover",false));
        player.Stop();
        player.Active=false;
        var mantle=new ShaderMaterial{Shader=GD.Load<Shader>("res://Art/RaptorPlumage.gdshader")};
        foreach(MeshInstance3D mesh in model.FindChildren("*","MeshInstance3D",true,false)){
            mesh.Layers=3;
            mesh.ExtraCullMargin=1.5f;
            if((mesh.Name=="Mantle" || mesh.Name=="Flight") &&
               mesh.GetActiveMaterial(0) is BaseMaterial3D {VertexColorUseAsAlbedo:true})
                mesh.MaterialOverride=mantle;
        }
        Basis Parent(int bone)=>rig.GetBoneGlobalRest(rig.GetBoneParent(bone)).Basis.Orthonormalized();
        neck=rig.FindBone("Neck"); skull=rig.FindBone("Skull");
        neckBasis=Parent(neck); skullBasis=Parent(skull);
        for(int n=0;n<tail.Length;n++){
            tail[n]=rig.FindBone($"Tail{n+1}");
            tailBasis[n]=Parent(tail[n]);
        }
        left=new Leg(rig,".L");right=new Leg(rig,".R");
        display=LivePose.Attach(this,rig);
        for(int i=0;i<rig.GetBoneCount();i++)rig.SetBonePose(i,clips.Idle.Sample(i,0));
    }

    float heading;
    public void Pose(float dt,float speed,string action,float progress)
    {
        if(rig==null)return;
        dt=Clamp(dt,0,.1f);
        time+=dt;
        var world=GlobalTransform;
        float yaw=Atan2(world.Basis.Z.X,world.Basis.Z.Z);
        float swivel=Wrap(yaw-heading,-Pi,Pi);
        float travel=(world.Origin-previous).Slide(Vector3.Up).Length();
        previous=world.Origin;heading=yaw;
        bool reset=!tracking || travel>.42f+dt*20 || Abs(swivel)>1.2f;
        float Approach(float a,float b,float rate) => reset?b:Lerp(a,b,1-Exp(-dt*rate));
        var gesture=action switch {
            "warning"=>clips.Warning, "windup"=>clips.Windup,
            "lunge"=>clips.Lunge, "recover"=>clips.Recover, _=>null
        };
        if(gesture!=null){
            held=gesture;
            heldTime=Clamp(progress,0,1);
        }
        bool strike=action is "lunge" or "recover";
        // A lunge is a single ballistic movement. Its displacement must never
        // advance a buried run underneath the three matching attack poses.
        if(strike){combat=1;pace=moving=0;}
        else combat=MoveToward(combat,gesture==null?0:1,reset?1:dt*6.7f);
        if(reset || !inWorld)travel=Abs(speed)*dt;
        if(gesture!=null)travel=0;
        float measured=Clamp(travel/Max(.0001f,dt),0,10.5f);
        pace=Approach(pace,measured,22);
        moving=MoveToward(moving,SmoothStep(.04f,.93f,pace),reset?1:dt*6);
        float run=SmoothStep(3.6f,6.49f,pace);
        float trot=SmoothStep(1.65f,3.55f,pace);
        float stride=Lerp(Lerp(WalkStride,TrotStride,trot),RunStride,run);
        phase=(phase+Min(travel/stride,dt*2.6f))%1f;
        turn=Approach(turn,reset||dt<=0?0:Clamp(swivel/(dt*5.9f),-1,1),14);
        lag=Approach(lag,turn,7);
        scan=Approach(scan,action switch{"patrol" or "return"=>.12f,"distracted"=>.39f,_=>0},7);
        lower=Approach(lower,action=="distracted"?1:0,6);
        if(Ground!=null){
            float Y(float x,float z){
                var p=world*new Vector3(x,0,z);
                return Ground(p.X,p.Z)-p.Y;
            }
            grade=Approach(grade,Clamp(Atan((Y(0,-.68f)-Y(0,.68f))/1.36f),-.32f,.32f),18);
            slope=Approach(slope,Clamp(Atan((Y(.41f,0)-Y(-.41f,0))/.82f),-.23f,.23f),18);
            offset=Approach(offset,Clamp(Y(0,0),-.12f,.15f),22);
            frame.Transform=new Transform3D(Basis.FromEuler(new Vector3(grade,0,slope)),Vector3.Up*offset);
        }
        float hunt=SmoothStep(0,1,combat), drive=SmoothStep(0,1,moving);
        for(int j=0;j<rig.GetBoneCount();j++){
            Transform3D p;
            if(hunt==1)p=held.Sample(j,heldTime);
            else{
                p=clips.Walk.Sample(j,phase);
                if(trot>0)p=p.InterpolateWith(clips.Trot.Sample(j,phase),trot);
                if(run>0)p=p.InterpolateWith(clips.Run.Sample(j,phase),run);
                if(drive<1)p=clips.Idle.Sample(j,time*(60f/188)).InterpolateWith(p,drive);
                if(hunt>0)p=p.InterpolateWith(held.Sample(j,heldTime),hunt);
            }
            rig.SetBonePose(j,p);
        }

        // The neck leads a patrol turn. The long counterweight swings out
        // behind it with a delay that grows along the tail. Preserve a locked
        // line of attack from the first head dip until landing.
        void AddRotation(int bone,Basis parent,Basis change)
        {
            var p=rig.GetBonePose(bone);
            p.Basis=parent.Transposed()*change*parent*p.Basis;
            rig.SetBonePose(bone,p);
        }
        float look=(scan*Sin(1.71f*time)+.19f*turn)*(1-hunt);
        float tilt=lower*(.21f+.064f*Sin(2.83f*time))*(1-hunt);
        AddRotation(neck,neckBasis,Basis.FromEuler(new Vector3(tilt,look*.71f,0)));
        AddRotation(skull,skullBasis,Basis.FromEuler(new Vector3(-.42f*tilt+.32f*grade,look*.57f,0)));
        for(int n=0;n<tail.Length;n++){
            float swing=-.087f*Lerp(turn,lag,n/6f)*(1-hunt);
            if(Abs(swing)>.0001f)AddRotation(tail[n],tailBasis[n],new Basis(Vector3.Up,swing));
        }
        if(Ground!=null){
            left.Conform(rig,Ground);
            right.Conform(rig,Ground);
        }
        display?.Mark();
        if(reset)ResetPhysicsInterpolation();
        tracking=true;
    }

    // Keep the baked toe roll and knee plane. The only IK goal is the
    // small height difference between the fitted ground plane and the
    // actual terrain below each foot. Preserve flight height over a ridge.
    sealed class Leg
    {
        readonly int hip,knee,hock,foot;
        readonly Basis neutral;
        public Leg(Skeleton3D rig,string side)
        {
            hip=rig.FindBone("Thigh"+side);
            knee=rig.FindBone("Shin"+side);
            hock=rig.FindBone("Hock"+side);
            foot=rig.FindBone("Foot"+side);
            neutral=rig.GetBoneGlobalRest(foot).Basis.Inverse();
        }

        public void Conform(Skeleton3D rig,System.Func<float,float,float> sample)
        {
            var space=rig.GlobalTransform;
            var toe=rig.GetBoneGlobalPose(foot);
            var align=toe.Basis*neutral;
            // Sole landmarks in undeformed rig space, metatarsal to claw.
            float local=float.MaxValue, clearance=float.MaxValue;
            void Check(float y,float z){
                var p=toe.Origin+align*new Vector3(0,y,z);
                var at=space*p;
                local=Min(local,p.Y);
                clearance=Min(clearance,at.Y-sample(at.X,at.Z));
            }
            Check(-.09f,-.036f);Check(-.094f,0);Check(-.094f,.212f);
            Check(-.088f,.275f);Check(-.082f,.315f);Check(-.067f,.35f);
            float dy=Clamp(Max(0,local)-clearance,-.135f,.165f);
            if(Abs(dy)<.0005f)return;
            var a=rig.GetBoneGlobalPose(hip);
            var b=rig.GetBoneGlobalPose(knee);
            var c=rig.GetBoneGlobalPose(hock);
            Vector3 v=b.Origin-a.Origin,w=c.Origin-b.Origin;
            var axis=c.Origin+space.Basis.Inverse()*(Vector3.Up*dy)-a.Origin;
            float distance=Clamp(axis.Length(),Abs(v.Length()-w.Length())+.005f,v.Length()+w.Length()-.006f);
            axis=axis.Normalized();
            float along=.5f*(distance+(v.LengthSquared()-w.LengthSquared())/distance);
            var pole=v.Slide(axis).Normalized();
            var thigh=axis*along+pole*Sqrt(Max(0,v.LengthSquared()-along*along));
            var shin=axis*distance-thigh;
            a.Basis=new Basis(new Quaternion(v.Normalized(),thigh.Normalized()))*a.Basis;
            b.Basis=new Basis(new Quaternion(w.Normalized(),shin.Normalized()))*b.Basis;
            b.Origin=a.Origin+thigh;
            c.Origin=b.Origin+shin;
            rig.SetBoneGlobalPose(hip,a);
            rig.SetBoneGlobalPose(knee,b);
            rig.SetBoneGlobalPose(hock,c);
        }
    }
}
