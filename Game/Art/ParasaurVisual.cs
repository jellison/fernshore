using Godot;

/// <summary>Art only. The mover supplies its actual horizontal speed in metres per second.</summary>
public partial class ParasaurVisual : Node3D
{
    private Node3D _body, _tail, _neck, _head, _leftEye, _rightEye, _rider, _saddle;
    private Vector3 _bodyRest, _spineRest, _tailRest, _neckRest;
    private Node3D _model;
    private MeshInstance3D _cuts, _wrap;
    private MeshInstance3D _drop;
    private string _injury;
    private float _fall, _ease, _weakness;
    private float _drip;
    private int _woundSide = 1;
    private Leg _frontL, _frontR, _hindL, _hindR;
    private float _time, _cycle, _moving;
    private bool _mounted;
    private string _gear = "saddle";
    private int _bundles;
    private MeshInstance3D _panniers;

    // A missing pattern keeps Bracken's original paint, motion and tack.
    private int _pattern = -1;
    private ShaderMaterial _hide, _face, _riderCloth;
    private static readonly StringName Seat="seat", Neck="neck", Wind="wind", Clock="clock";
    private AudioStreamPlayer3D _voice;
    private bool _silent;
    private string _mood = "wait";
    private float _bow, _lift, _kneel, _reach;
    private static readonly StringName Chew = "chew";

    public bool CallsMuted
    {
        get => _silent;
        set
        {
            if (_silent == value) return;
            _silent = value;
            if (value) _voice?.Stop();
        }
    }

    public void SetWild(int pattern)
    {
        pattern = Mathf.Clamp(pattern, 0, 3);
        if (_pattern == pattern && _face != null) return;
        _pattern = pattern;
        SetGear(null, 0);
        SetRider(false);
        if (_hide == null) return;

        if (_face == null)
        {
            _face = new ShaderMaterial { Shader = _hide.Shader };
            _face.SetShaderParameter("head", true);
            ((MeshInstance3D)_head).SetSurfaceOverrideMaterial(0, _face);
        }
        _hide.SetShaderParameter("coat", pattern);
        _face.SetShaderParameter("coat", pattern);
        // Offset the blink, chewing and stance phases even for a group spawned together.
        _time = 1.731f * pattern;
        _cycle = .213f * pattern;
    }

    public void Posture(string mood) => _mood = mood;

    public void Contact(bool alarm = false)
    {
        if (_silent || _pattern < 0 || _head == null || _voice?.Playing == true) return;
        if (_voice == null)
        {
            _voice = new AudioStreamPlayer3D
            {
                Stream = GD.Load<AudioStreamWav>("res://Audio/call.wav"),
                UnitSize = 5f, MaxDistance = 54f, VolumeDb = -4.5f
            };
            _head.AddChild(_voice);
        }
        float register = _pattern switch { 0 => .87f, 1 => .72f, 2 => 1.12f, _ => .97f };
        _voice.PitchScale = register * (alarm ? 1.22f : 1f);
        _voice.Play();
    }

    private StrideSkin _skin;
    public override void _Ready()
    {
        var art = GD.Load<PackedScene>("res://Art/Parasaur.glb").Instantiate<Node3D>();
        AddChild(art);
        _model = art;
        Node3D Part(string name) => (Node3D)art.FindChild(name, true, false);
        for (Node n = GetParent(); n != null; n = n.GetParent())
            if (n is Expedition game) { _coast = game.Land; break; }
        _riderSpine = Part("RiderSpine");
        _spineRest = _riderSpine.Position;
        _body = Part("Body");
        _bodyRest = _body.Position;
        _neck = Part("Neck");
        _head = Part("Head");
        _tail = Part("Tail");
        _tailRest = _tail.Position;
        _neckRest = _neck.Position;
        _leftEye = Part("EyeL");
        _rightEye = Part("EyeR");
        var iris = new StandardMaterial3D {
            VertexColorUseAsAlbedo=true, AlbedoColor=new Color("9c885c"),
            Roughness=.53f, MetallicSpecular=.16f
        };
        foreach(var eye in new[]{_leftEye,_rightEye})
            ((MeshInstance3D)eye).MaterialOverride=iris;
        _saddle = Part("Saddle");
        _rider = Part("Traveler");
        _hide = new ShaderMaterial { Shader = GD.Load<Shader>("res://Art/ScaleHide.gdshader") };
        foreach (Node node in art.FindChildren("*", "MeshInstance3D", true, false))
        {
            if (node is not MeshInstance3D part || node == _saddle || node == _rider ||
                node == _leftEye || node == _rightEye) continue;
            part.SetSurfaceOverrideMaterial(0, _hide);
        }
        _riderCloth = new ShaderMaterial { Shader=GD.Load<Shader>("res://Art/Rider.gdshader") };
        ((MeshInstance3D)_riderSpine).MaterialOverride = _riderCloth;
        BraceRider(0,0);
        _hindL = new Leg(Part("ThighL"), Part("ShinL"), Part("HockL"), Part("HeelL"));
        _hindR = new Leg(Part("ThighR"), Part("ShinR"), Part("HockR"), Part("HeelR"));
        _frontL = new Leg(Part("ShoulderL"), Part("ElbowL"), Part("WristL"));
        _frontR = new Leg(Part("ShoulderR"), Part("ElbowR"), Part("WristR"));
        SetRider(_mounted);
        ShowGear();
        if (_pattern >= 0) SetWild(_pattern);
        _skin = new StrideSkin(art, StrideSkin.Form.Parasaur);
    }

    private void BraceRider(float pitch, float roll)
    {
        var seat = _riderSpine.Transform.AffineInverse() * new Transform3D(Basis.Identity, _spineRest);
        var stabilise = Basis.FromEuler(new Vector3(-.8f*(pitch+_riderSpine.Rotation.X),
            -.62f*(_riderSpine.Rotation.Y+_body.Rotation.Y), -.28f*roll));
        _riderCloth.SetShaderParameter(Seat,seat);
        _riderCloth.SetShaderParameter(Neck,stabilise);
        _riderCloth.SetShaderParameter(Wind,_trot);
        _riderCloth.SetShaderParameter(Clock,_time);
    }

    public void SetRider(bool mounted)
    {
        _mounted = mounted;
        if (_rider != null) _rider.Visible = mounted;
    }

    // Only change geometry on a visible transition. Load and tack ride the same
    // animated body as the rider. The straps have no independent physics.
    public void SetGear(string gear, int timber)
    {
        int bundles = gear == null || timber <= 0 ? 0 : timber <= 12 ? 1 : 2;
        if (_gear == gear && _bundles == bundles) return;
        _gear = gear;
        _bundles = bundles;
        if (_saddle != null) ShowGear();
    }

    private void ShowGear()
    {
        _saddle.Visible = _gear == "saddle";
        if (_gear != "harness" && _bundles == 0)
        {
            if (_panniers != null) _panniers.Visible = false;
            return;
        }
        if (_panniers == null)
        {
            _panniers = new MeshInstance3D { Name = "Panniers", Position = -_bodyRest, Layers = 3 };
            _body.AddChild(_panniers);
        }
        _panniers.Mesh = HaulArt.Panniers(_gear == "harness", _bundles);
        _panniers.Visible = true;
    }

    // Speed chooses stride length, actual distance advances the feet. A jog
    // changes into a hind-limb sprint without swapping animation clips.
    private float _strideSpeed, _trot, _sprint, _grade, _bank;
    private Vector3 _previous;
    private bool _tracked;
    private Coast _coast;
    private Node3D _riderSpine;
    private readonly record struct Ground(Transform3D World, Coast Coast)
    {
        public float Height(float x, float z)
        {
            if (Coast == null) return 0f;
            var p = World * new Vector3(x, 0f, z);
            return Mathf.Clamp(Coast.Height(p.X, p.Z) - p.Y, -.52f, .52f);
        }
    }

    public void Animate(double delta, float speed)
    {
        if (_body == null) return;
        float dt = (float)delta;
        var ground = new Ground(GlobalTransform, _coast);
        var advance = ground.World.Origin - _previous;
        float travel = new Vector2(advance.X, advance.Z).Length();
        _previous = ground.World.Origin;
        bool reset = !_tracked || travel > .38f + dt * 13f;
        _tracked = true;
        speed = Mathf.Clamp(Mathf.Abs(speed),0,11);
        if (reset || _coast == null && travel <= .00001f) travel = speed * dt;
        _time += dt;
        // A network correction or a teleport must not spin the legs through a cycle.
        _strideSpeed = Mathf.Lerp(_strideSpeed, speed, reset ? 1 : 1 - Mathf.Exp(-14f * dt));
        _moving = Mathf.MoveToward(_moving, Mathf.Clamp(speed * 2.1f, 0f, 1f), dt * 6.2f);
        _trot = Mathf.Lerp(_trot, Mathf.SmoothStep(1.35f, 4.9f, _strideSpeed), 1 - Mathf.Exp(-7f * dt));
        _sprint = Mathf.MoveToward(_sprint, Mathf.SmoothStep(5.9f, 8.4f, _strideSpeed), dt * 3.75f);
        float run = Mathf.SmoothStep(0, 1, _sprint);
        // The stride length grows faster than the cadence. A heavy mount
        // can cover more ground by reaching back without pedaling its feet.
        float stride = StrideLength(_strideSpeed);
        _cycle = (_cycle + Mathf.Min(travel / stride, 2.28f * dt)) % 1f;

        // Follow one hip through compression, drive and recovery. Body
        // motion is delayed behind impact. The shoulder drops after the hip.
        float stance = Mathf.Min(.654f, (1.125f + .36f * run) / stride);
        float spread = .5f * stride * stance * _moving;
        float beat = (_cycle - .5f * stance) * Mathf.Tau;
        float sway = _moving * Mathf.Cos(beat - .12f);
        float turn = _moving * Mathf.Sin(beat - .11f);
        float impact = (_cycle * 2f) % 1f;
        float load = _moving * Load(impact);
        float chestLoad = _moving * Load((impact + .881f) % 1f);
        float lift = _moving * (.086f + .063f * _trot + .056f * run);
        float breath = Mathf.Sin(_time * 1.81f);
        float rest = 0f;
        if (_pattern >= 0)
        {
            _kneel = Mathf.MoveToward(_kneel, _mood is "resting" or "guard" ? 1f : 0f, dt * .83f);
            rest = Mathf.SmoothStep(0f, 1f, _kneel);
        }
        // Set the chest angle against the local terrain, then let each leg
        // reach its own contact height on the continuous terrain surface.
        float shoulder = ground.Height(0,-1f), hip = ground.Height(0,.48f);
        float smooth = reset ? 1 : 1 - Mathf.Exp(-11 * dt);
        _grade = Mathf.Lerp(_grade, Mathf.Clamp((shoulder - hip)/1.48f,-.28f,.28f), smooth);
        _bank = Mathf.Lerp(_bank, Mathf.Clamp(ground.Height(.5f,0)-ground.Height(-.5f,0),-.18f,.18f),smooth);
        float weight = _mounted || _bundles>0 ? 1f : 0f;
        float compression = (.009f + .012f * _trot + .007f * run) * load;
        float settle = -.024f * _moving - weight*.012f - rest*.76f + .008f * breath;
        float pitch = .007f * breath + _grade + .158f * run
            + .013f * _trot * (load-chestLoad) - .007f * chestLoad;
        float roll = _bank*.72f + (.029f-.012f*_trot)*sway;
        float yaw = -(.017f+.008f*run) * turn;
        _body.Position = _bodyRest + new Vector3(-sway * (.043f-.022f*_trot),
            settle - compression, -.015f*_trot*chestLoad);
        _body.Rotation = new Vector3(pitch, yaw, roll);
        var body = _body.Transform;
        // The shoulder girdle responds to front support independently of
        // the sacrum. Resolve the feet against these frames, not the saddle.
        float fore = _cycle + Mathf.Lerp(.746f,.465f,_trot);
        var back = _skin.Anatomy;
        back.Load(dt,_cycle,fore,stance,_moving,run,_trot,_time,rest);
        var hips=back.Hips(body);
        var chest=back.Shoulders(body);
        _hindL.Plant(_cycle, stance, spread, lift, run, rest, hips, ground, reset);
        _hindR.Plant((_cycle+.5f)%1f, stance, spread, lift, run, rest, hips, ground, reset);
        _frontL.Plant(fore%1f, stance, spread, lift*.81f, run, rest, chest, ground, reset);
        _frontR.Plant((fore+.5f)%1f, stance, spread, lift*.81f, run, rest, chest, ground, reset);

        _tail.Transform = new Transform3D(Basis.Identity,_tailRest);
        _neck.Transform = new Transform3D(Basis.Identity,_neckRest);
        float tailWave = Mathf.Sin(beat - .92f) * _moving;
        _tail.Rotation = new Vector3(.01f*breath - .179f*run + .012f*chestLoad - .32f*_grade,
            .071f*Mathf.Sin(_time*1.15f)*(1-.88f*_moving) - .089f*tailWave, -.42f*roll);
        // Counter-rotate at the base of the neck, then at the skull. Keep
        // the line of sight stable while the chest yields to the ground.
        float nod = .016f*breath - .063f*_moving - .266f*run
            + compression*.52f - .38f*_grade + .02f*_trot*chestLoad;
        _neck.Rotation = new Vector3(nod - .57f*back.NeckAnchor.Basis.GetEuler().X, -1.52f*yaw - .025f*sway - 1.58f*back.NeckAnchor.Basis.GetEuler().Y, -.63f*roll);
        _head.Rotation = new Vector3(.028f * Mathf.Sin(_time * .97f) - .013f*chestLoad + .078f*run,
            .076f * Mathf.Sin(_time * .72f) * (1f - .8f * _moving) + .41f*yaw, -.31f*roll);
        // The pelvis stays in the saddle. The rider braces through the
        // stirrups and tips forward a few frames after the mount takes load.
        _riderSpine.Rotation = new Vector3(-.074f*_trot - .195f*run - .69f*pitch
            - .033f*_trot*chestLoad, -.74f*yaw, -.66f*roll);
        _riderSpine.Position = _spineRest + Vector3.Up * (.012f*_trot + .45f*compression);
        if (_mounted) BraceRider(pitch,roll);
        float blink = Mathf.Clamp(Mathf.Abs((_time % 4.87f) - 3.4f) * 11f, .05f, 1f);
        if (_pattern >= 0)
        {
            // The grazing pose is low enough for the bill to reach a meadow plant.
            // Ease out of a bow faster than entering it, so an alert is easy to read.
            bool feeding = _mood == "graze" && _moving < .12f;
            _bow = Mathf.MoveToward(_bow, feeding ? 1f : 0f, dt * (feeding ? 1.13f : 2.58f));
            _lift = Mathf.MoveToward(_lift, _mood is "alert" or "flee" ? 1f : 0f, dt * 3f);
            _reach = Mathf.MoveToward(_reach, _mood == "approach" ? 1f : 0f, dt * 1.9f);
            float bow = Mathf.SmoothStep(0f, 1f, _bow) * (1f - rest);
            float liftHead = Mathf.SmoothStep(0f, 1f, _lift) * (1f - rest);
            float reach = Mathf.SmoothStep(0f, 1f, _reach) * (1f - rest);
            float chew = .5f + .5f * Mathf.Sin(_time * 9.2f);
            float sweep = Mathf.Sin(_time * 2.04f);
            _neck.Rotation += new Vector3(bow * (-1.08f + .052f * sweep) + liftHead * .30f
                - reach * .48f - rest * .86f, .14f * sweep * bow + .29f * rest, .06f * bow);
            _head.Rotation += new Vector3(bow * (.045f + .056f * chew) - .14f * liftHead
                + .20f * reach + .80f * rest, .19f * liftHead * sweep - .21f * rest, -.16f * rest);
            _tail.Rotation += new Vector3(.12f * rest - .078f * liftHead, .19f * rest, 0f);
            _face.SetShaderParameter(Chew, .036f * bow * chew);
            blink = Mathf.Lerp(blink, .035f, rest);
        }
        _leftEye.Scale = _rightEye.Scale = new Vector3(1f, blink, 1f);
        _tail.Transform = back.TailAnchor * _tail.Transform;
        _neck.Transform = back.NeckAnchor * _neck.Transform;
        _head.Quaternion = back.NeckAnchor.Basis.GetRotationQuaternion().Inverse() * _head.Quaternion;
        _skin.Pose(dt);
    }

    // Called after the ordinary pose. Never modify the mover, or accumulate
    // rotations from the previous frame. A loaded casualty begins on the ground.
    public void Injury(float dt, string stage)
    {
        if (_model == null) return;
        bool down = stage is "critical" or "stable";
        bool dressed = stage is "stable" or "wounded";
        if (stage != _injury)
        {
            _model.Visible = stage != "dead";
            if (_injury == null)
            {
                _fall = down ? 1 : 0;
                _ease = stage == "stable" ? 1 : 0;
                _weakness = stage == "wounded" ? 1 : 0;
            }
            if ((down || dressed) && _cuts == null)
            {
                _cuts = new MeshInstance3D { Name="Wound", Mesh=RecoveryArt.Collar(false), Layers=3 };
                _wrap = new MeshInstance3D { Name="Dressing", Mesh=RecoveryArt.Collar(true), Layers=3 };
                _neck.AddChild(_cuts);
                _neck.AddChild(_wrap);
                _drop = new MeshInstance3D { Name="Drip", Layers=3, Mesh = new SphereMesh {
                    Radius=.017f, Height=.052f, RadialSegments=8, Rings=4,
                    Material=new StandardMaterial3D { AlbedoColor=new("982626"), Roughness=.58f }
                }};
                _model.AddChild(_drop);
            }
            if (_cuts != null)
            {
                _cuts.Visible = stage == "critical";
                _wrap.Visible = dressed;
                _drop.Visible = false;
                _drip = 0;
            }
            _injury = stage;
        }
        if (stage == "dead") return;
        _fall = Mathf.MoveToward(_fall, down ? 1 : 0, dt * (down ? 1.45f : .7f));
        _ease = Mathf.MoveToward(_ease, stage == "stable" ? 1 : 0, dt * .8f);
        _weakness = Mathf.MoveToward(_weakness, stage == "wounded" ? 1 : 0, dt * 1.6f);
        if (_fall <= 0 && _weakness <= 0) return;

        // One planted foot takes the weight before the chest drops. The
        // injured animal draws a short second breath, calming once treated.
        float t = _time * (4.25f - 2.1f * _ease);
        float pant = Mathf.Sin(t) + .36f * Mathf.Sin(t * 2.0f + .55f);
        float limp = _weakness * (.48f + .52f * Mathf.Sin(_cycle * Mathf.Tau)) * _moving;
        float settle = Mathf.SmoothStep(.04f, .94f, _fall);
        float buckle = Mathf.Sin(settle * Mathf.Pi);
        float drop = (-.83f + .014f * pant) * settle;
        float chest = drop - .145f * buckle;
        float pelvis = drop + .11f * buckle;
        if (_fall > 0)
        {
            _body.Position = _bodyRest + Vector3.Up * drop;
            _body.Rotation = new Vector3(-.15f*buckle + .016f*pant*settle, .028f*buckle,
                -.072f*settle - .094f*buckle);
            _hindL.Fold(pelvis - .029f * settle, .36f * settle);
            _hindR.Fold(pelvis + .029f * settle, .23f * settle);
            _frontL.Fold(chest - .024f * settle, -.43f * settle);
            _frontR.Fold(chest + .024f * settle, -.26f * settle);
            _tail.Rotation = _tail.Rotation.Lerp(new(.083f - .013f*pant, -.39f, 0), settle);
            float neck = Mathf.SmoothStep(.18f, 1, _fall);
            _neck.Rotation = _neck.Rotation.Lerp(new(-.892f + .02f*pant + .167f*_ease, -.51f, -.11f), neck);
            _head.Rotation = _head.Rotation.Lerp(new(.834f - .12f*_ease, .105f, .28f), neck);
            _leftEye.Scale = _rightEye.Scale = new Vector3(1, Mathf.Lerp(_leftEye.Scale.Y, .038f + .58f*_ease, neck), 1);
        }
        float weak = (1-settle) * _weakness;
        _neck.Rotation += Vector3.Right * (-.252f*weak - .105f*limp);
        _head.Rotation += Vector3.Right * .124f*weak;
        _body.Rotation += Vector3.Back * (.046f * limp);
        if (stage == "critical")
        {
            // A small bead forms on the cut and falls in world space. Its
            // path is independent of head movement after it leaves the skin.
            _drip += dt;
            if (_drip > 1.55f) { _drip = 0; _woundSide = -_woundSide; }
            float fallTime = _drip - 1.1f;
            _drop.Visible = _drip > .75f && fallTime < .4f;
            if (_drop.Visible)
            {
                float r = Mathf.SmoothStep(.75f, 1.08f, _drip);
                _drop.Scale = Vector3.One * Mathf.Max(.02f, r);
                if (fallTime < dt)
                    _drop.GlobalPosition = _neck.ToGlobal(new(.205f*_woundSide,-.03f,-.54f));
                else
                    _drop.GlobalPosition += Vector3.Down * ((fallTime - .5f*dt)*9.81f*dt);
            }
        }
        _skin.Pose(0);
    }

    // Cubic Hermite segment. Slopes are derivatives in the caller's
    // phase units, so adjoining sections meet at the same velocity.
    private static float Track(float t, float start, float end, float a, float b, float va, float vb)
    {
        float length = end - start;
        float u = (t - start) / length;
        return Mathf.Lerp(a, b, u*u*(3f - 2f*u)) + length*u*(1f-u)*(va*(1f-u)-vb*u);
    }

    private static float Load(float t)
    {
        if (t < .31f) return Track(t, 0, .31f, -.06f, 1f, 4.1f, 0);
        if (t < .76f) return Track(t, .31f, .76f, 1f, -1f, 0, 0);
        return Track(t, .76f, 1, -1f, -.06f, 0, 4.1f);
    }

    public static float StrideLength(float speed) =>
        .81f + .516f * speed + .465f * Mathf.SmoothStep(0, 1.55f, speed);

    // The knee or elbow has a fixed bend direction. On the hind legs a
    // separate metatarsal rolls over the toes before the knee swings through.
    private sealed class Leg
    {
        private readonly Node3D _upper, _lower, _ankle, _foot;
        private readonly Vector3 _root, _end, _metatarsal;
        private readonly float _a, _b, _angleA, _angleB, _bend;
        private readonly bool _hind;
        private Vector3 _plant, _error;
        private bool _contact;

        public Leg(Node3D upper, Node3D lower, Node3D ankle, Node3D foot = null)
        {
            _upper = upper;
            _lower = lower;
            _ankle = ankle;
            _foot = foot;
            _hind = foot != null;
            _root = upper.Position;
            _metatarsal = foot?.Position ?? Vector3.Zero;
            _end = _root + lower.Position + ankle.Position + _metatarsal;
            var u = new Vector2(lower.Position.Y, lower.Position.Z);
            var v = new Vector2(ankle.Position.Y, ankle.Position.Z);
            _a = u.Length();
            _b = v.Length();
            _angleA = u.Angle();
            _angleB = v.Angle();
            _bend = Mathf.Sign(u.Cross(v));
        }

        static float Bell(float x)
        {
            float t=Mathf.Max(0,1-x*x);
            return t*t*t*t;
        }

        public void Plant(float phase, float stance, float step, float lift, float run, float rest,
                          Transform3D body, Ground ground, bool reset)
        {
            float u = Mathf.Clamp((phase-stance)/(1f-stance), 0f, 1f);
            float moving = Mathf.SmoothStep(0,.421f,step);
            // The leading arm comes off the ground first as the animal
            // rises into a sprint, and is the last to resume taking weight.
            float tuck = _hind ? 0f : run - .94f*run*(1f-run)*Mathf.Cos(phase*Mathf.Tau);
            float swing = Mathf.SmoothStep(0f,1f,u);
            // The foot keeps its ground speed at both ends of the swing.
            // This integrated periodic velocity profile is flat through
            // second derivative at push-off and landing, including at speed.
            float w = Mathf.Tau*u;
            float c = Mathf.Cos(w);
            float gait = _hind ? run : 0;
            float round = _hind ? Mathf.Lerp(.273f+.104f*c+.067f*c*c, .428f+.254f*c+.158f*c*c,gait)
                                : .38f+.17f*c+.105f*c*c;
            // The long sprint uses a wider rear arc. Start the recovery
            // with the hock folded and unfold it late into the front reach.
            float offset = _hind ? -.01f*gait*(1-c)*(1-c)*(.605f+.4f*c) : 0f;
            float forward = u - Mathf.Sin(w)*(1+(c-1)*round)/Mathf.Tau+offset;
            float z = step*(2*phase/stance-1) - 2*step/stance*forward;
            float envelope = 4*u*(1-u);
            float arc=.5f-u;
            float clearance = envelope*envelope*(1+(.79f-.95f*gait)*arc+(.46f+2.76f*gait)*arc*arc);
            float y = lift * clearance * (_hind ? 1f : .83f);
            var root = body * (_root - new Vector3(0,1.65f,0));
            if (!_hind)
            {
                // The shoulder blade glides with the front foot. This keeps
                // the elbow soft without stretching the arm at full reach.
                root.Z += z * .29f * (1f-tuck);
                root.Y -= .054f * moving * (1f-tuck);
            }
            float track = Mathf.SmoothStep(.084f,.144f,lift) * (1f-run);
            // The hind toes sweep outside the recovering foreleg, which
            // follows a narrower track. Interleave them only while airborne.
            float pass = _hind ? Mathf.SmoothStep(.56f,.82f,u)*(1f-Mathf.SmoothStep(.86f,1,u))
                               : Mathf.SmoothStep(0,.16f,u)*(1f-Mathf.SmoothStep(.22f,.44f,u));
            float width = _hind ? .085f+.052f*pass : -.062f-.046f*pass;
            var sole = _end + new Vector3(width*track*Mathf.Sign(_root.X),0,
                z + rest*(_hind?.28f:-.27f) + (_hind?.051f:-.008f)*track);
            // Plant a point in world space, subject to reach and turning
            // limits. Phase out the correction as the foot leaves the ground.
            bool contact = phase < stance && moving > .1f && rest < .1f && (_hind || run < .1f);
            if (contact && (!_contact || reset)) _plant = ground.World * sole;
            if (contact)
            {
                var delta = ground.World.Basis.Transposed() * (_plant-ground.World.Origin) - sole;
                _error = new Vector3(Mathf.Clamp(delta.X,-.13f,.13f),0,Mathf.Clamp(delta.Z,-.16f,.16f));
            }
            if (reset || moving <= .1f) _error = Vector3.Zero;
            _contact = contact;
            sole += _error * ((1f-swing) * moving);
            // Fit the full sole to the slope. Pin the toe for push-off,
            // then switch to the heel for the last part of the swing.
            float toe = _hind ? -.447f : -.256f;
            const float back = .09f;
            float ballY = ground.Height(sole.X,sole.Z+toe);
            float heelY = ground.Height(sole.X,sole.Z+back);
            float slope = Mathf.Asin(Mathf.Clamp((ballY-heelY)/(back-toe),-.5f,.5f));

            // Peel off the toe. While the heel folds the toe stays near
            // the trail, then the ankle unwinds before the next contact.
            // Roll over the toe and allow the heel to rise before
            // lifting the whole foot. Foot and metatarsus have different
            // phases. Support changes between pivots only in the air.
            float widthRoll = Mathf.Min(.44f*(1-stance),stance+.16f*(1-stance));
            float rolling = (phase-stance-.16f*(1-stance))/widthRoll;
            float landing = (u-.818f)/.182f;
            float pitch = moving*(_hind ? 1f : 1.22f) *
                (-.518f*Bell(rolling)+(.071f+.047f*gait)*Bell(landing));
            float contactPoint = Mathf.Lerp(toe,back,Mathf.SmoothStep(.555f,.654f,u)*(1-Mathf.SmoothStep(.955f,1,u)));
            sole.Y += y + Mathf.Lerp(ballY,heelY,(contactPoint-toe)/(back-toe));
            pitch += slope;
            float hock = pitch;
            if (_hind)
            {
                float angle = Mathf.Tau * (phase-.48f*stance);
                hock = moving*(-.222f-.075f*gait-(.524f-.026f*gait)*Mathf.Sin(angle)
                    +(.027f-.061f*gait)*Mathf.Sin(2*angle)-gait*(.074f*Mathf.Cos(angle)+.042f*Mathf.Cos(2*angle))) + .25f*slope;
            }
            var pivot = new Vector3(0,-_end.Y,contactPoint);
            var heel = sole + pivot - pivot.Rotated(Vector3.Right,pitch);
            if (!_hind && tuck > 0f)
            {
                // In a bipedal run the wrists hang loose. Animate the elbow
                // and trailing wrist on separate beats, independent of terrain.
                float angle = Mathf.Tau * (phase-.5f*stance);
                float pull = Mathf.Sin(angle-.45f);
                float fold = Mathf.Sin(angle-1.22f);
                var carried = root + new Vector3(.076f*Mathf.Sign(_root.X),
                    -.976f + .058f*fold,-.401f+.179f*pull);
                heel = heel.Lerp(carried, tuck);
                hock = pitch = Mathf.Lerp(pitch,-1.04f + .215f*fold, tuck);
            }
            Solve(root, heel - _metatarsal.Rotated(Vector3.Right,hock), hock, pitch);
        }

        public void Fold(float bob,float spread)
        {
            Solve(_root+Vector3.Up*bob, _end-_metatarsal+Vector3.Back*spread, 0f, 0f);
        }

        private void Solve(Vector3 root, Vector3 target, float hock, float pitch)
        {
            var d = target - root;
            // Roll the limb inwards to meet a fixed sole when body weight
            // shifts from one side of the hips to the other.
            float x = _end.X - _root.X - _metatarsal.X;
            float y = -Mathf.Sqrt(Mathf.Max(.0001f,d.X*d.X+d.Y*d.Y-x*x));
            float roll = Mathf.Wrap(Mathf.Atan2(d.Y,d.X)-Mathf.Atan2(y,x),-Mathf.Pi,Mathf.Pi);
            float cos = (y*y+d.Z*d.Z-_a*_a-_b*_b)/(2*_a*_b);
            float knee = _bend * Mathf.Acos(Mathf.Clamp(cos, -.99f, .992f));
            float hip = Mathf.Atan2(d.Z,y) - Mathf.Atan2(_b * Mathf.Sin(knee), _a + _b * Mathf.Cos(knee));
            float a = Mathf.Wrap(hip - _angleA, -Mathf.Pi, Mathf.Pi);
            float b = Mathf.Wrap(knee - _angleB + _angleA, -Mathf.Pi, Mathf.Pi);
            _upper.Position = root;
            _upper.Basis = new Basis(Vector3.Back,roll) * new Basis(Vector3.Right,a);
            _lower.Rotation = Vector3.Right * b;
            // Unwind the sideways lean of the leg at the ankle, so the
            // sole stays level across its width as the hips shift sideways.
            _ankle.Basis = _lower.Basis.Transposed() * _upper.Basis.Transposed()
                * new Basis(Vector3.Right,hock);
            if (_hind) _foot.Rotation = Vector3.Right * (pitch - hock);
        }
    }
}
