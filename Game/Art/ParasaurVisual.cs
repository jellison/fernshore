using Godot;

/// <summary>Art only. The mover supplies its actual horizontal speed in metres per second.</summary>
public partial class ParasaurVisual : Node3D
{
    private Node3D _body, _tail, _neck, _head, _leftEye, _rightEye, _rider, _saddle;
    private Vector3 _bodyRest;
    private Leg _frontL, _frontR, _hindL, _hindR;
    private float _time, _cycle, _moving;
    private bool _mounted;
    private bool _equipped = true;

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
        _saddle = Part("Saddle");
        _rider = Part("Traveler");
        var hide = new ShaderMaterial { Shader = GD.Load<Shader>("res://Art/ScaleHide.gdshader") };
        foreach (Node node in art.FindChildren("*", "MeshInstance3D", true, false))
        {
            if (node is not MeshInstance3D part || node == _saddle || node == _rider ||
                node == _leftEye || node == _rightEye) continue;
            part.SetSurfaceOverrideMaterial(0, hide);
        }
        _hindL = new Leg(Part("ThighL"), Part("ShinL"), Part("HockL"));
        _hindR = new Leg(Part("ThighR"), Part("ShinR"), Part("HockR"));
        _frontL = new Leg(Part("ShoulderL"), Part("ElbowL"), Part("WristL"));
        _frontR = new Leg(Part("ShoulderR"), Part("ElbowR"), Part("WristR"));
        SetRider(_mounted);
        SetTack(_equipped);
    }

    public void SetRider(bool mounted)
    {
        _mounted = mounted;
        if (_rider != null) _rider.Visible = mounted;
    }

    public void SetTack(bool equipped)
    {
        _equipped = equipped;
        if (_saddle != null) _saddle.Visible = equipped;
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
        _body.Position = _bodyRest + Vector3.Up * bob;
        _body.Rotation = new Vector3(.008f * breath, .014f * swing, .024f * swing);
        _hindL.Stride(_cycle, step, lift, stance, bob);
        _hindR.Stride((_cycle + .5f) % 1f, step, lift, stance, bob);
        _frontL.Stride((_cycle + .55f) % 1f, step, lift * .83f, stance, bob);
        _frontR.Stride((_cycle + .05f) % 1f, step, lift * .83f, stance, bob);

        _tail.Rotation = new Vector3(.018f * breath, .08f * Mathf.Sin(_time * 1.15f) - .095f * swing, 0);
        _neck.Rotation = new Vector3(.023f * breath - .079f * _moving, -.018f * swing, 0);
        _head.Rotation = new Vector3(.041f * Mathf.Sin(_time * .97f) + .019f * swing,
            .095f * Mathf.Sin(_time * .72f) * (1f - .7f * _moving), -.022f * swing);
        float blink = Mathf.Clamp(Mathf.Abs((_time % 4.87f) - 3.4f) * 11f, .05f, 1f);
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

        public void Stride(float phase, float distance, float lift, float stance, float bob)
        {
            float swing = Mathf.Max(0f, (phase - stance) / (1f - stance)) * Mathf.Pi;
            float z = phase <= stance ? 2 * phase / stance - 1 : Mathf.Cos(swing);
            float y = lift * Mathf.Sin(swing);
            Vector2 d = _rest + new Vector2(y - bob, distance * z);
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
