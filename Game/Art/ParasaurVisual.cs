using Godot;

/// <summary>Art only. The mover supplies its actual horizontal speed in metres per second.</summary>
public partial class ParasaurVisual : Node3D
{
    private Node3D _body, _tail, _neck, _head, _leftEye, _rightEye, _rider, _saddle;
    private Vector3 _bodyRest, _spineRest;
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
    private ShaderMaterial _hide, _face;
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
        _hindL = new Leg(Part("ThighL"), Part("ShinL"), Part("HockL"), Part("HeelL"));
        _hindR = new Leg(Part("ThighR"), Part("ShinR"), Part("HockR"), Part("HeelR"));
        _frontL = new Leg(Part("ShoulderL"), Part("ElbowL"), Part("WristL"));
        _frontR = new Leg(Part("ShoulderR"), Part("ElbowR"), Part("WristR"));
        SetRider(_mounted);
        ShowGear();
        if (_pattern >= 0) SetWild(_pattern);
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
        float stride = .78f + .445f * _strideSpeed + .42f * Mathf.SmoothStep(0, 1.55f, _strideSpeed);
        _cycle = (_cycle + Mathf.Min(travel / stride, 2.28f * dt)) % 1f;

        // Four separate contacts at a walk. A diagonal pair takes the load
        // at a trot. At speed the arms gather and the hind feet drive alone.
        float stance = Mathf.Min(.647f, (1.17f + .27f * run) / stride);
        float spread = .5f * stride * stance * _moving;
        float beat = (_cycle - .5f * stance) * Mathf.Tau;
        float sway = _moving * Mathf.Cos(beat);
        float pulse = _moving * Mathf.Cos(beat * 2f);
        float lift = _moving * (.112f + .084f * _trot + .10f * run);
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
        float bob = .009f * breath - .035f * _moving - weight*.013f - rest*.76f
            - (.012f + .03f * _trot + .035f * run) * pulse + .041f * run;
        float pitch = .008f * breath + _grade + .175f * run + .027f * run * Mathf.Sin(2*beat)
            - .014f * _trot * pulse;
        _body.Position = _bodyRest + new Vector3(-sway * (.044f-.024f*_trot), bob, .019f*run*Mathf.Sin(2*beat));
        _body.Rotation = new Vector3(pitch, -.046f * _moving * Mathf.Sin(beat), _bank*.72f + .035f * sway);
        var body = _body.Transform;
        _hindL.Plant(_cycle, stance, spread, lift, run, rest, body, ground, reset);
        _hindR.Plant((_cycle+.5f)%1f, stance, spread, lift, run, rest, body, ground, reset);
        float fore = _cycle + Mathf.Lerp(.746f,.503f,_trot);
        _frontL.Plant(fore%1f, stance, spread, lift*.81f, run, rest, body, ground, reset);
        _frontR.Plant((fore+.5f)%1f, stance, spread, lift*.81f, run, rest, body, ground, reset);

        // The hips drive the tail. The neck and rider absorb the impact
        // instead of rigidly following the saddle through every footfall.
        float tailWave = Mathf.Sin(beat - .85f) * _moving;
        _tail.Rotation = new Vector3(.01f*breath - .195f*run + .017f*pulse - .32f*_grade,
            .071f*Mathf.Sin(_time*1.15f)*(1-.88f*_moving) - .11f*tailWave, -.02f*sway);
        _neck.Rotation = new Vector3(.019f * breath - .061f * _moving - .255f*run +
            .036f*pulse - .4f*_grade, -.031f*sway, -.023f*sway);
        _head.Rotation = new Vector3(.033f * Mathf.Sin(_time * .97f) - .026f*pulse + .045f*run,
            .076f * Mathf.Sin(_time * .72f) * (1f - .8f * _moving), -.015f*sway);
        _riderSpine.Rotation = new Vector3(-.08f*_trot - .24f*run - .58f*pitch +
            .039f*_trot*Mathf.Sin(beat*2-.73f), .032f*_moving*Mathf.Sin(beat), -.034f*sway-.51f*_bank);
        _riderSpine.Position = _spineRest + Vector3.Up * (.023f*_trot*(1f-pulse)+.024f*run);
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
    }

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

        public void Plant(float phase, float stance, float step, float lift, float run, float rest,
                          Transform3D body, Ground ground, bool reset)
        {
            float u = Mathf.Clamp((phase-stance)/(1f-stance), 0f, 1f);
            float press = Mathf.Min(1f, phase/stance);
            float arc = Mathf.Sin(u*Mathf.Pi);
            float moving = Mathf.Clamp(lift*12f,0,1);
            float swing = Mathf.SmoothStep(0f,1f,u);
            // The crossing speed of the foot at both ends of flight is
            // equal to the ground speed, avoiding a jerk at touchdown.
            float z = step * (2f*press-1f-2f*swing + 2f*(1f-stance)/stance*u*(1f-u)*(1f-2f*u));
            float y = lift * arc * arc * (1.26f - .52f*u);
            var root = body * (_root - new Vector3(0,1.65f,0));
            // At a diagonal trot, land slightly wide of the midline so a
            // trailing forefoot and an advancing hind toe can pass each other.
            float track = Mathf.SmoothStep(.108f,.161f,lift) * (1f-run);
            var sole = _end + new Vector3((_hind?.040f:-.030f)*track*Mathf.Sign(_root.X),0,
                z + rest*(_hind?.28f:-.27f) + (_hind?.060f:-.048f)*track);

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

            float toeOff = Mathf.SmoothStep(.57f,1f,press) * (1f-Mathf.SmoothStep(.10f,.72f,u));
            float pitch = moving * (-.245f*toeOff - .40f*arc*(1f-u)
                                   + .13f*Mathf.SmoothStep(.48f,.75f,u)*(1-Mathf.SmoothStep(.76f,1f,u)));
            float contactPoint = pitch > 0f ? back : toe;
            sole.Y += y + (pitch > 0f ? heelY : ballY);
            pitch += slope;
            float hock = _hind ? moving * (-.39f*toeOff - .51f*arc + .15f*Mathf.Sin(press*Mathf.Pi))
                + slope*.25f : pitch;
            if (!_hind)
            {
                // At a sprint the forearms fold under the chest. Keep both
                // wrists lightly moving, in opposition to the hind limbs.
                float swingArm = Mathf.Cos(Mathf.Tau * (phase-.5f*stance));
                var carried = root + new Vector3(.081f,-.895f+.067f*swingArm,-.38f+.154f*swingArm);
                sole = sole.Lerp(carried,run);
                hock = pitch = Mathf.Lerp(pitch,-.87f+.134f*swingArm,run);
            }
            var pivot = new Vector3(0,-_end.Y,contactPoint);
            var heel = sole + pivot - pivot.Rotated(Vector3.Right,pitch);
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
            _ankle.Rotation = Vector3.Right * (hock - a - b);
            if (_hind) _foot.Rotation = Vector3.Right * (pitch - hock);
        }
    }
}
