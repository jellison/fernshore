using Godot;

// The simulation camera remains authoritative for queries and interaction.
// Only the view shown on screen uses a fractional eye position, with current
// mouse look. The physics ray still limits the chase camera's obstruction.
internal sealed partial class LiveLens : Camera3D
{
    private Expedition game;
    private Camera3D query;
    private Node3D follow;
    private Vector3 lastEye, nextEye, lastArm, nextArm;
    private float lastFov,nextFov;
    private int lastView;
    private bool sampled;

    public static Camera3D Attach(Expedition game, Camera3D query)
    {
        if (!game.GetTree().PhysicsInterpolation) return query;
        var display=new LiveLens {
            Name="RenderView", TopLevel=true, ProcessPhysicsPriority=1,
            Near=query.Near,Far=query.Far,Fov=query.Fov,Current=true,
            PhysicsInterpolationMode=PhysicsInterpolationModeEnum.Off,
            query=query,game=game
        };
        query.AddChild(display);
        return display;
    }

    public override void _PhysicsProcess(double delta)
    {
        var (actor,eye,view)=game.CameraAnchor();
        var arm=query.Basis.Transposed()*(query.Position-eye);
        bool snap = !sampled || follow!=actor || view!=lastView ||
            nextEye.DistanceSquaredTo(eye)>(game.Flying?4f:.36f) || nextArm.DistanceSquaredTo(arm)>.36f;
        lastEye=snap?eye:nextEye;
        lastArm=snap || arm.LengthSquared()<nextArm.LengthSquared()?arm:nextArm;
        lastFov=snap?query.Fov:nextFov;
        Far=query.Far;
        Environment=query.Environment;
        nextEye=eye;
        nextArm=arm;
        nextFov=query.Fov;
        follow=actor;
        lastView=view;
        sampled=true;
    }

    public override void _Process(double delta)
    {
        if (!sampled) { GlobalTransform=query.GlobalTransform; return; }
        float fraction=(float)Engine.GetPhysicsInterpolationFraction();
        var look=Basis.FromEuler(game.CameraLook(lastView));
        var eye=lastEye.Lerp(nextEye,fraction);
        GlobalTransform=new Transform3D(look,eye+look*lastArm.Lerp(nextArm,fraction));
        Fov=Mathf.Lerp(lastFov,nextFov,fraction);
    }
}
