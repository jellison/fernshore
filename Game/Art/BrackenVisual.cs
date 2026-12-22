using Godot;
using System;
using static System.MathF;

// Bracken is one skinned animal. The mover owns position and collision.
// Each clip starts on the left hind contact and has one complete cycle.
public partial class BrackenVisual : Node3D
{
    const float WalkStride=1.89f, TrotStride=3.65f, RunStride=4.48f;
    Node3D model, frame, collar;
    MeshInstance3D wound, bandage, drip;
    Skeleton3D rig;
    BrackenTack tack;
    Coast land;
    LivePose display;
    int neck,nape;
    ParasaurFeet feet;
    Transform3D neckRest;
    bool mounted, tracking;
    string equipment="saddle";
    int bundles;
    Vector3 previous;
    float ridingPose;
    float phase, time, moving, trot, running, fall, weak, speed, grade, bank, offset;
    string condition;
    internal bool Footfall { get; private set; }
    internal float SprintBlend { get; private set; }
    internal float TrotBlend { get; private set; }
    internal Skeleton3D Rig => rig;

    sealed record Poses(MotionClip Idle,MotionClip Walk,MotionClip Trot,MotionClip Run,MotionClip Rest,
                        MotionClip Graze,MotionClip Alert,MotionClip Reach);
    static Poses clips;

    public override void _Ready()
    {
        for(Node p=GetParent();p!=null;p=p.GetParent())
            if(p is Expedition game){ if(game.Dedicated)return; land=game.Land;break; }
        AddChild(frame=new Node3D{Name="BrackenPose"});
        model=GD.Load<PackedScene>("res://Art/Bracken.glb").Instantiate<Node3D>();
        model.RotateY(Mathf.Pi);
        frame.AddChild(model);
        rig=(Skeleton3D)model.FindChildren("*","Skeleton3D",true,false)[0];
        var player=(AnimationPlayer)model.FindChildren("*","AnimationPlayer",true,false)[0];
        player.CallbackModeProcess=AnimationMixer.AnimationCallbackModeProcess.Manual;
        MotionClip Read(string name)=>new(player,rig,name);
        clips??=new Poses(Read("Idle"),Read("Walk"),Read("Trot"),Read("Run"),Read("Rest"),
                          Read("Graze"),Read("Alert"),Read("Reach"));
        player.Stop();
        player.Active=false;
        neck=rig.FindBone("Neck");
        nape=rig.FindBone("Nape");
        skull=rig.FindBone("Skull");
        feet=new ParasaurFeet(rig);
        neckRest=rig.GetBoneGlobalRest(neck).AffineInverse();
        foreach(MeshInstance3D mesh in model.FindChildren("*","MeshInstance3D",true,false))
        {
            mesh.Layers=3;
            mesh.ExtraCullMargin=1.5f;
            hide=Inkwood.Apply(mesh,.056f);
        }
        tack=new BrackenTack(frame,rig);
        tack.SetGear(equipment,bundles);
        tack.SetRider(mounted);
        display=LivePose.Attach(this,rig);
        Pose(0,"well");
    }

    public void SetGear(string gear,int timber)
    {
        int count=gear==null||timber<=0?0:timber<=12?1:2;
        if(gear==equipment&&count==bundles)return;
        equipment=gear;bundles=count;
        tack?.SetGear(gear,count);
    }

    public void SetRider(bool seated)
    {
        mounted=seated;
        tack?.SetRider(seated);
    }

    public void Animate(double delta,float reported,string stage="well")
    {
        var world=GlobalTransform;
        float dt=(float)delta;
        float travel=Expedition.Flat(world.Origin-previous).Length();
        previous=world.Origin;
        bool reset=!tracking||travel>.38f+dt*13;
        float pace=reset ? Abs(reported) : travel/Max(dt,.0001f);
        if(reset){travel=0;tracking=false;}
        speed=reset?pace:Mathf.Lerp(speed,Min(pace,11f),1-Exp(-18*dt));
        moving=Mathf.MoveToward(moving,Mathf.SmoothStep(.03f,.84f,speed),dt*6f);
        trot=Mathf.MoveToward(trot,Mathf.SmoothStep(1.5f,4.65f,speed),dt*3.65f);
        running=Mathf.MoveToward(running,Mathf.SmoothStep(5.94f,8.85f,speed),dt*2.48f);
        TrotBlend=Mathf.SmoothStep(0,1,trot);
        SprintBlend=Mathf.SmoothStep(0,1,running);
        float stride=Mathf.Lerp(Mathf.Lerp(WalkStride,TrotStride,TrotBlend),RunStride,SprintBlend);
        float old=phase;
        phase=(phase+Min(travel/stride,dt*2.42f))%1f;
        Footfall=!reset && phase*2%1 < old*2%1 && stage is "well" or "wounded";
        time+=dt;

        // Estimate the local ground plane from the four support areas.
        // Follow grade with the whole skeleton and its attached tack.
        if(land!=null){
            float Y(float x,float z){
                var p=world*new Vector3(x,0,z);
                return Math.Clamp(land.Height(p.X,p.Z)-p.Y,-.54f,.54f);
            }
            float front=Y(0,-1.35f),rear=Y(0,.36f);
            float k=reset?1:1-Exp(-16*dt);
            grade=Mathf.Lerp(grade,Math.Clamp(Atan((front-rear)/1.71f),-.29f,.29f),k);
            bank=Mathf.Lerp(bank,Math.Clamp(Atan(Y(.5f,0)-Y(-.5f,0)),-.21f,.21f),k);
            offset=Mathf.Lerp(offset,Math.Clamp(Mathf.Lerp(front,rear,.79f),-.17f,.14f),k);
            frame.Transform=new Transform3D(Basis.FromEuler(new Vector3(grade,0,bank)),Vector3.Up*offset);
        }
        Pose(dt,stage);
        if(reset)ResetPhysicsInterpolation();
        tracking=true;
    }

    void Pose(float dt,string stage)
    {
        bool down=stage is "critical" or "stable" || mood is "resting" or "guard";
        frame.Visible=stage!="dead";
        if(!frame.Visible)return;
        fall=Mathf.MoveToward(fall,down?1:0,!tracking?1:dt*(down?1.45f:.7f));
        weak=Mathf.MoveToward(weak,stage=="wounded"?1:0,dt*1.6f);
        float settle=Mathf.SmoothStep(0,1,fall);
        float drive=Mathf.SmoothStep(0,1,moving);
        Attitude(dt,drive,settle);
        for(int j=0;j<rig.GetBoneCount();j++)
            rig.SetBonePose(j,Gait(j,drive,settle));
        // Leave clearance between the long crest and the seated hood. Pitch
        // about the neck in rig space so the authored head movement and
        // gait still travel together. Ease out after the rider steps off.
        ridingPose=mounted?1:Mathf.MoveToward(ridingPose,0,dt*3);
        if(ridingPose>0){
            int parent=rig.GetBoneParent(neck);
            var basis=rig.GetBoneGlobalPose(parent).Basis.Orthonormalized();
            var angle=new Basis(Vector3.Right,.26f*Mathf.SmoothStep(0,1,ridingPose));
            var pose=rig.GetBonePose(neck);
            pose.Basis=basis.Transposed()*angle*basis*pose.Basis;
            rig.SetBonePose(neck,pose);
        }
        feet.Conform(land,dt,!tracking,settle,SprintBlend);
        if(voice?.Playing==true)voice.Position=rig.GetBoneGlobalPose(skull).Origin;
        tack.Update(dt,SprintBlend,time);
        Wounds(stage);
        display?.Mark();
    }

    void Wounds(string stage)
    {
        if(stage==condition && collar==null)return;
        condition=stage;
        if(stage=="well"){
            if(collar!=null){collar.Visible=false;drip.Visible=false;}
            return;
        }
        if(collar==null){
            frame.AddChild(collar=new Node3D{Name="FirstAid"});
            collar.AddChild(wound=new MeshInstance3D{Name="Wound",Mesh=RecoveryArt.Collar(false),Layers=3});
            collar.AddChild(bandage=new MeshInstance3D{Name="Dressing",Mesh=RecoveryArt.Collar(true),Layers=3});
            frame.AddChild(drip=new MeshInstance3D{Name="Drip",Layers=3,Mesh=new SphereMesh{
                Radius=.017f,Height=.052f,RadialSegments=8,Rings=4,
                Material=new StandardMaterial3D{AlbedoColor=new Color("982626"),Roughness=.58f}}});
        }
        var bone=rig.GetBoneGlobalPose(neck)*neckRest;
        var anchor=new Transform3D(Basis.Identity.Scaled(new Vector3(1.04f,1.1f,1)),new Vector3(0,1.364f,-1.212f));
        collar.Transform=frame.GlobalTransform.AffineInverse()*rig.GlobalTransform*bone*
            new Transform3D(new Basis(Vector3.Up,Mathf.Pi),Vector3.Zero)*anchor;
        collar.Visible=true;
        wound.Visible=stage=="critical";
        bandage.Visible=!wound.Visible;
        float t=time%1.55f-1.1f;
        drip.Visible=wound.Visible&&t>-.35f&&t<.38f;
        if(drip.Visible){
            drip.Scale=Vector3.One*Max(.02f,Mathf.SmoothStep(-.35f,0,t));
            drip.GlobalPosition=collar.ToGlobal(new Vector3(.25f,-.03f,-.54f))+Vector3.Down*(4.905f*Max(0,t)*Max(0,t));
        }
    }
}
