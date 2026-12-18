using Godot;

// Godot interpolates visible Node3D instances such as the head, tack,
// root and eyes. The manually driven bone matrices need the same timing.
// Capture only after the physics pose, including the casualty override.
// Never feed render poses back into the IK or the movement controller.
internal sealed partial class LivePose : Node
{
    private Skeleton3D rig;
    private Node3D actor;
    private Transform3D[] from, to;
    private Transform3D last;
    private bool valid, fresh;

    public static LivePose Attach(Node3D art, Skeleton3D skeleton)
    {
        if (!art.GetTree().PhysicsInterpolation) return null;
        var actor = art.GetParent<Node3D>();
        actor.PhysicsInterpolationMode = PhysicsInterpolationModeEnum.On;
        int count = skeleton.GetBoneCount();
        var display = new LivePose {
            Name="RenderPose", ProcessPhysicsPriority=1, actor=actor, rig=skeleton,
            from=new Transform3D[count], to=new Transform3D[count]
        };
        art.AddChild(display);
        return display;
    }

    public void Mark() => fresh=true;

    public override void _PhysicsProcess(double delta)
    {
        if (!fresh || !actor.IsVisibleInTree())
        {
            // The game may pause without stopping the engine's frame clock.
            if (valid) Blend(1);
            fresh=valid=false;
            return;
        }
        fresh=false;
        var world=actor.GlobalTransform;
        bool snap = !valid || world.Origin.DistanceSquaredTo(last.Origin)>.36f ||
            world.Basis.Z.Dot(last.Basis.Z)<.5f;
        (from,to)=(to,from);
        for (int i=0;i<to.Length;i++) to[i]=rig.GetBonePose(i);
        if (snap)
        {
            actor.ResetPhysicsInterpolation();
            to.CopyTo(from,0);
        }
        last=world;
        valid=true;
    }

    public override void _Process(double delta)
    {
        if (valid) Blend((float)Engine.GetPhysicsInterpolationFraction());
    }

    private void Blend(float weight)
    {
        for (int i=0;i<to.Length;i++)
            rig.SetBonePose(i, from[i].InterpolateWith(to[i],weight));
    }
}
