using Godot;
using static Godot.Mathf;

/// <summary>One imported figure and one shared set of baked actions, on foot and mounted.</summary>
internal sealed class TravelerRig
{
    internal sealed record Actions(MotionClip Idle, MotionClip Walk, MotionClip Run,
        MotionClip Sprint, MotionClip Air, MotionClip Hold, MotionClip Aim,
        MotionClip Seat, MotionClip SeatRun);
    private static Actions cache;
    private readonly LivePose display;
    internal readonly Skeleton3D Rig;
    internal readonly Node3D Model;
    internal readonly int Pelvis, Spine, Chest, Head, Neck;
    internal readonly Transform3D[] Pose, World;
    internal readonly bool[] Upper;
    private readonly int[] parents;
    internal Actions Clips => cache;

    internal TravelerRig(Node3D owner)
    {
        Model=GD.Load<PackedScene>("res://Art/Traveler.glb").Instantiate<Node3D>();
        Model.Name="TravelerModel";
        Model.RotateY(Pi);
        owner.AddChild(Model);
        Rig=(Skeleton3D)Model.FindChildren("*","Skeleton3D",true,false)[0];
        var player=(AnimationPlayer)Model.FindChildren("*","AnimationPlayer",true,false)[0];
        player.CallbackModeProcess=AnimationMixer.AnimationCallbackModeProcess.Manual;
        MotionClip Read(string name)=>new(player,Rig,name);
        cache??=new Actions(Read("Idle"),Read("Walk"),Read("Run"),Read("Sprint"),
            Read("Air"),Read("Hold"),Read("Aim"),Read("Seat"),Read("SeatRun"));
        player.Stop();
        player.Active=false;
        var cloth=new ShaderMaterial {Shader=GD.Load<Shader>("res://Art/Traveler.gdshader")};
        foreach(MeshInstance3D mesh in Model.FindChildren("*","MeshInstance3D",true,false))
        {
            mesh.Layers=3;
            mesh.ExtraCullMargin=1.6f;
            mesh.MaterialOverride=cloth;
        }
        Pelvis=Rig.FindBone("Pelvis");
        Spine=Rig.FindBone("Spine");
        Chest=Rig.FindBone("Chest");
        Head=Rig.FindBone("Head");
        Neck=Rig.FindBone("Neck");

        int count=Rig.GetBoneCount();
        Upper=new bool[count];
        Pose=new Transform3D[count];
        World=new Transform3D[count];
        parents=new int[count];
        for(int j=0;j<count;j++)
        {
            parents[j]=Rig.GetBoneParent(j);
            Upper[j]=j==Spine || parents[j]>=0 && Upper[parents[j]];
        }
        display=LivePose.Attach(owner,Rig);
    }

    // Keep a separate set of physics transforms. LivePose may have interpolated
    // the skeleton between ticks and those render poses must not feed back.
    internal void Resolve()
    {
        for(int j=0;j<Pose.Length;j++)
            World[j]=parents[j]<0 ? Pose[j] : World[parents[j]]*Pose[j];
    }

    internal void Apply()
    {
        for(int j=0;j<Pose.Length;j++)
            Rig.SetBonePose(j,Pose[j]);
        display?.Mark();
    }

    // A small final correction to the baked pose. Preserve bone lengths, the
    // original bend plane, and the end joint's orientation. This serves both
    // the boots on uneven ground and hands resting against a moving pommel.
    internal readonly struct Limb
    {
        private readonly TravelerRig figure;
        private readonly int root, middle, end;

        internal Limb(TravelerRig figure,string name)
        {
            this.figure=figure;
            end=figure.Rig.FindBone(name);
            middle=figure.parents[end];
            root=figure.parents[middle];
        }

        internal Transform3D Contact => figure.World[end];

        internal void Reach(Transform3D target,Vector3? pole=null)
        {
            var world=figure.World;
            var pose=figure.Pose;
            var basePoint=world[root].Origin;
            var upper=world[middle].Origin-basePoint;
            var lower=world[end].Origin-world[middle].Origin;
            var move=target.Origin-basePoint;
            float a=upper.Length(),b=lower.Length();
            float length=Clamp(move.Length(),Abs(a-b)+.0001f,a+b-.0001f);
            var axis=move.Normalized();
            var bend=(pole??upper.Slide((upper+lower).Normalized())).Slide(axis);
            if(bend.LengthSquared()<.00000001f)return;
            float along=(a*a-b*b+length*length)/(2*length);
            var elbow=axis*along+bend.Normalized()*Sqrt(Max(0,a*a-along*along));
            var hand=axis*length-elbow;
            var first=new Basis(new Quaternion(upper.Normalized(),elbow.Normalized()))*world[root].Basis;
            var second=new Basis(new Quaternion(lower.Normalized(),hand.Normalized()))*world[middle].Basis;
            pose[root].Basis=world[figure.parents[root]].Basis.Inverse()*first;
            pose[middle].Basis=first.Inverse()*second;
            pose[end].Basis=second.Inverse()*target.Basis;
        }
    }
}
