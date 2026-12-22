using Godot;

/// <summary>Fitted gear for the common Parasaur rig. Soft tack deforms with the
/// hide while the seat, stirrups and rider share one rigid frame.</summary>
internal sealed class BrackenTack
{
    private readonly Node3D _visual;
    private readonly Skeleton3D _rig;
    private readonly int _spine, _pelvis;
    private readonly Transform3D _inverseSpine, _inversePelvis;
    private Node3D _seat;
    private MeshInstance3D _saddle, _panniers, _logs, _cloth, _frame;
    private MountedTraveler _rider;
    private static Parts _parts;

    // The imported mantle is weighted to the same named bones as the animal.
    // Cache just its resources, so the export skeleton never runs in-game.
    private sealed record Parts(Mesh Saddle, Mesh Bags, Mesh Mantle, Skin Binding,
                                Mesh Frame, Mesh Short, Mesh Full, Mesh RearShort, Mesh RearFull)
    {
        public static Parts Load()
        {
            var source = GD.Load<PackedScene>("res://Art/TrailGear.glb").Instantiate<Node3D>();
            try {
                MeshInstance3D Part(string name) => (MeshInstance3D)source.FindChild(name, true, false);
                var mantle = Part("Mantle");
                return new(Part("Tree").Mesh, Part("Bags").Mesh, mantle.Mesh, mantle.Skin,
                    Part("PackFrame").Mesh, Part("ShortLoad").Mesh, Part("FullLoad").Mesh,
                    Part("RearShortLoad").Mesh, Part("RearFullLoad").Mesh);
            } finally {
                source.Free();
            }
        }
    }

    private static readonly Transform3D Socket =
        new Transform3D(new Basis(Vector3.Up, Mathf.Pi), Vector3.Zero) *
        new Transform3D(new Basis(Vector3.Right, -.137f), new(0, 2.397f, -.578f)).TranslatedLocal(Vector3.Up * .168f);

    public BrackenTack(Node3D visual, Skeleton3D rig)
    {
        _visual = visual;
        _rig = rig;
        _spine = rig.FindBone("Spine");
        _pelvis = rig.FindBone("Pelvis");
        _inverseSpine = rig.GetBoneGlobalRest(_spine).AffineInverse();
        _inversePelvis = rig.GetBoneGlobalRest(_pelvis).AffineInverse();
    }

    private void Fit()
    {
        _parts ??= Parts.Load();
        _visual.AddChild(_seat = new Node3D { Name = "BrackenTack" });
        MeshInstance3D Attach(string name, Mesh mesh)
        {
            var part = new MeshInstance3D { Name = name, Mesh = mesh, Layers = 3, MaterialOverride = FieldKit.Paint, Visible = false };
            _seat.AddChild(part);
            return part;
        }
        _saddle = Attach("Saddle", _parts.Saddle);
        _panniers = Attach("Panniers", _parts.Bags);
        _frame = Attach("PackFrame", _parts.Frame);
        _logs = Attach("Timber", null);
        _cloth = new MeshInstance3D {
            Name = "Mantle", Mesh = _parts.Mantle, Skin = _parts.Binding,
            Skeleton = "..", Layers = 3, MaterialOverride = FieldKit.Paint, ExtraCullMargin = 1.5f, Visible = false
        };
        _rig.AddChild(_cloth);
        Update(0,0,0);
    }

    public void SetGear(string gear, int bundles)
    {
        if (_seat == null) {
            if (gear == null) return;
            Fit();
        }
        _saddle.Visible = gear == "saddle";
        _frame.Visible = gear == "harness";
        _cloth.Visible = _panniers.Visible = gear != null;
        _logs.Visible = gear != null && bundles > 0;
        _logs.Mesh = !_logs.Visible ? null :
            gear == "saddle" ? (bundles == 1 ? _parts.RearShort : _parts.RearFull) :
            bundles == 1 ? _parts.Short : _parts.Full;
    }

    public void SetRider(bool mounted)
    {
        if (_rider == null) {
            if (!mounted) return;
            if (_seat == null) Fit();
            _seat.AddChild(_rider = new MountedTraveler {
                Name = "Traveler", Position = new(0, .246f, -.033f)
            });
        }
        _rider.Visible = mounted;
    }

    public void Update(float dt, float run, float time)
    {
        if (_seat == null) return;
        // Match the hide's blend near the withers. All children inherit the
        // camera-independent terrain correction and physics interpolation.
        var back = _rig.GetBoneGlobalPose(_spine) * _inverseSpine;
        var hips = _rig.GetBoneGlobalPose(_pelvis) * _inversePelvis;
        var local = _visual.GlobalTransform.AffineInverse() * _rig.GlobalTransform;
        _seat.Transform = local * back.InterpolateWith(hips, .236f) * Socket;
        if (_rider is { Visible:true }) _rider.Ride(dt, run, time);
    }
}
