using Godot;

/// <summary>Art only. The mover supplies its actual horizontal speed in metres per second.</summary>
public partial class ParasaurVisual : Node3D
{
    private Node3D _body, _tail, _neck, _head, _leftEye, _rightEye, _rider, _saddle;
    private Vector3 _bodyRest;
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
        Node3D Part(string name) => (Node3D)art.FindChild(name, true, false);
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
        _hindL = new Leg(Part("ThighL"), Part("ShinL"), Part("HockL"));
        _hindR = new Leg(Part("ThighR"), Part("ShinR"), Part("HockR"));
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

    public void Animate(double delta, float speed)
    {
        if (_body == null) return;
        float dt = (float)delta;
        speed = Mathf.Abs(speed);
        _time += dt;
        _moving = Mathf.MoveToward(_moving, Mathf.Clamp(speed * 1.8f, 0f, 1f), dt * 6f);
        float rate = Mathf.Clamp(speed * .52f, .6f, 2.5f);
        _cycle = (_cycle + dt * rate) % 1f;
        float beat = _cycle * Mathf.Tau;
        float stance = Mathf.Clamp(.99f * rate / Mathf.Max(.1f, speed), .25f, .56f);
        float step = Mathf.Min(.5f, speed * stance * .5f / rate);
        float lift = _moving * (.115f + rate * .044f);
        float breath = Mathf.Sin(_time * 1.81f);
        float bob = .011f * breath - _moving * (.027f + .026f * Mathf.Sin(2 * beat));
        float swing = _moving * Mathf.Cos(beat);
        // Fold the legs using the same inverse kinematics as the walk cycle.
        // Spread the feet a little on the ground as the knees bend.
        float rest = 0f;
        if (_pattern >= 0)
        {
            _kneel = Mathf.MoveToward(_kneel, _mood is "resting" or "guard" ? 1f : 0f, dt * .83f);
            rest = Mathf.SmoothStep(0f, 1f, _kneel);
            bob -= rest * .76f;
        }
        _body.Position = _bodyRest + Vector3.Up * bob;
        _body.Rotation = new Vector3(.008f * breath, .014f * swing, .024f * swing);
        _hindL.Stride(_cycle, step, lift, stance, bob, rest * .28f);
        _hindR.Stride((_cycle + .5f) % 1f, step, lift, stance, bob, rest * .28f);
        _frontL.Stride((_cycle + .55f) % 1f, step, lift * .83f, stance, bob, -rest * .27f);
        _frontR.Stride((_cycle + .05f) % 1f, step, lift * .83f, stance, bob, -rest * .27f);

        _tail.Rotation = new Vector3(.018f * breath, .08f * Mathf.Sin(_time * 1.15f) - .095f * swing, 0);
        _neck.Rotation = new Vector3(.023f * breath - .079f * _moving, -.018f * swing, 0);
        _head.Rotation = new Vector3(.041f * Mathf.Sin(_time * .97f) + .019f * swing,
            .095f * Mathf.Sin(_time * .72f) * (1f - .7f * _moving), -.022f * swing);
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

    // Two-link inverse kinematics in the YZ plane. Preserve each leg's natural bend
    // and counterrotate the ankle so the toes stay flat during the stance phase.
    private sealed class Leg
    {
        private readonly Node3D _upper, _lower, _foot;
        private readonly Vector3 _root;
        private readonly Vector2 _rest;
        private readonly float _a, _b, _angleA, _angleB, _bend;

        public Leg(Node3D upper, Node3D lower, Node3D foot)
        {
            _upper = upper;
            _lower = lower;
            _foot = foot;
            _root = upper.Position;
            var u = new Vector2(lower.Position.Y, lower.Position.Z);
            var v = new Vector2(foot.Position.Y, foot.Position.Z);
            _a = u.Length();
            _b = v.Length();
            _rest = u + v;
            _angleA = u.Angle();
            _angleB = v.Angle();
            _bend = Mathf.Sign(u.Cross(v));
        }

        public void Stride(float phase, float distance, float lift, float stance, float bob, float spread)
        {
            float swing = Mathf.Max(0f, (phase - stance) / (1f - stance)) * Mathf.Pi;
            float z = phase <= stance ? 2 * phase / stance - 1 : Mathf.Cos(swing);
            float y = lift * Mathf.Sin(swing);
            Vector2 d = _rest + new Vector2(y - bob, distance * z + spread);
            float cos = (d.LengthSquared() - _a * _a - _b * _b) / (2 * _a * _b);
            float knee = _bend * Mathf.Acos(Mathf.Clamp(cos, -1, 1));
            float hip = d.Angle() - Mathf.Atan2(_b * Mathf.Sin(knee), _a + _b * Mathf.Cos(knee));
            float a = Mathf.Wrap(hip - _angleA, -Mathf.Pi, Mathf.Pi);
            float b = Mathf.Wrap(knee - _angleB + _angleA, -Mathf.Pi, Mathf.Pi);
            _upper.Position = _root + Vector3.Up * bob;
            _upper.Rotation = Vector3.Right * a;
            _lower.Rotation = Vector3.Right * b;
            _foot.Rotation = Vector3.Right * (-a - b);
        }
    }
}
