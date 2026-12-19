using Godot;

/// <summary>Bracken's gear shares one rigid seat. The rider absorbs the stride at the waist.</summary>
internal sealed class BrackenTack
{
    private readonly Node3D _visual;
    private readonly Skeleton3D _rig;
    private readonly int _spine, _pelvis;
    private readonly Transform3D _inverseSpine, _inversePelvis;
    private readonly Node3D _seat = new() { Name = "BrackenTack" };
    private readonly MeshInstance3D _saddle, _legs, _torso, _panniers;
    private readonly ShaderMaterial _cloth;
    private readonly Transform3D _grip;
    private float _lean, _lastHeight, _rise;
    private bool _primed;

    // The tack was modelled around a shallower, wider rib cage facing -Z.
    // Fit its panels and stirrups to the new withers. The torso keeps its
    // original proportions and has its own pivot above the seat.
    private static readonly Vector3 Fit = new(.934f, 1.122f, .992f);
    private static readonly Transform3D Socket =
        new Transform3D(new Basis(Vector3.Up, Mathf.Pi), Vector3.Zero) *
        new Transform3D(new Basis(Vector3.Right, -.137f), new(0, 2.397f, -.578f));
    private static readonly StringName Grip = "seat", Neck = "neck", Wind = "wind", Clock = "clock";

    public BrackenTack(Node3D visual, Skeleton3D rig)
    {
        _visual = visual;
        _rig = rig;
        _spine = rig.FindBone("Spine");
        _pelvis = rig.FindBone("Pelvis");
        _inverseSpine = rig.GetBoneGlobalRest(_spine).AffineInverse();
        _inversePelvis = rig.GetBoneGlobalRest(_pelvis).AffineInverse();
        // Inherit the actor's interpolation. All seat transforms are sampled
        // in the same physics tick as the pose, including grade and bank.
        visual.AddChild(_seat);

        // Retain only the three shared equipment meshes. The original animal
        // never enters the scene tree and never receives animation updates.
        var source = GD.Load<PackedScene>("res://Art/Parasaur.glb").Instantiate<Node3D>();
        MeshInstance3D Part(string name) => (MeshInstance3D)source.FindChild(name, true, false);
        var leather = Part("Saddle");
        var traveler = Part("Traveler");
        var shirt = Part("RiderSpine");
        MeshInstance3D Attach(string name, Mesh mesh, Vector3 position, Vector3 scale)
        {
            var part = new MeshInstance3D {
                Name = name, Mesh = mesh, Position = position, Scale = scale,
                Layers = 3, Visible = false
            };
            _seat.AddChild(part);
            return part;
        }
        var hip = (traveler.Position - leather.Position) * Fit;
        var waist = hip + shirt.Position * Fit;
        _saddle = Attach("Saddle", leather.Mesh, Vector3.Zero, Fit);
        _legs = Attach("Traveler", traveler.Mesh, hip, Fit);
        _torso = Attach("RiderSpine", shirt.Mesh, waist, Vector3.One);
        _panniers = Attach("Panniers", null, -new Vector3(0, 2.23f, -.15f) * Fit, Fit);
        source.Free();

        _grip = new Transform3D(Basis.Identity.Scaled(Fit), waist);
        _cloth = new ShaderMaterial { Shader = GD.Load<Shader>("res://Art/Rider.gdshader") };
        _torso.MaterialOverride = _cloth;
    }

    public void SetGear(string gear, int bundles)
    {
        _saddle.Visible = gear == "saddle";
        _panniers.Visible = gear == "harness" || (gear != null && bundles > 0);
        if (_panniers.Visible)
            _panniers.Mesh = HaulArt.Panniers(gear == "harness", bundles);
    }

    public void SetRider(bool mounted)
    {
        if (_legs.Visible != mounted) _primed = false;
        _legs.Visible = _torso.Visible = mounted;
    }

    public void Update(float dt, float run, float time)
    {
        // Blend the same two rest-to-pose transforms as the dorsal skin.
        // Sampling the skeleton in visual space includes terrain corrections.
        var back = _rig.GetBoneGlobalPose(_spine) * _inverseSpine;
        var hips = _rig.GetBoneGlobalPose(_pelvis) * _inversePelvis;
        var local = _visual.GlobalTransform.AffineInverse() * _rig.GlobalTransform;
        _seat.Transform = local * back.InterpolateWith(hips, .236f) * Socket;
        if (!_legs.Visible) return;

        // Lower body stays fixed against leather. Filter the vertical velocity
        // to let the torso absorb the landing and lag behind acceleration.
        float y = _seat.Position.Y;
        bool continuous = _primed && dt > 0 && dt < .15f && Mathf.Abs(y - _lastHeight) < .2f;
        _rise = continuous ? Mathf.Lerp(_rise, Mathf.Clamp((y - _lastHeight) / dt, -1, 1),
                                       1 - Mathf.Exp(-19 * dt)) : 0;
        _lean = continuous ? Mathf.Lerp(_lean, run, 1 - Mathf.Exp(-13 * dt)) : run;
        _lastHeight = y;
        _primed = true;
        // Keep the line of sight stable on hills without cancelling steering.
        var tilt = _seat.GlobalRotation;
        tilt.Y = _seat.Rotation.Y;
        float pitch = -.05f - .205f * _lean - .80f * tilt.X - .045f * _rise;
        _torso.Rotation = new Vector3(pitch, -.66f * tilt.Y, -.79f * tilt.Z);
        _torso.Position = _grip.Origin + Vector3.Up * (.007f * _lean - .014f * _rise);
        _cloth.SetShaderParameter(Grip, _torso.Transform.AffineInverse() * _grip);
        _cloth.SetShaderParameter(Neck, Basis.FromEuler(new Vector3(
            -.78f * (tilt.X + pitch), -.29f * tilt.Y, -.16f * tilt.Z)));
        _cloth.SetShaderParameter(Wind, .11f + .89f * _lean);
        _cloth.SetShaderParameter(Clock, time);
    }
}
