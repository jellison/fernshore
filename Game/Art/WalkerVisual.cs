using Godot;

/// <summary>On-foot traveler. The owning character handles facing, motion, and visibility.</summary>
public partial class WalkerVisual : Node3D
{
    private Node3D _spine, _cape;
    private Vector3 _rest;
    private Side _left, _right;
    private float _phase, _clock, _pace;

    public override void _Ready()
    {
        var art = GD.Load<PackedScene>("res://Art/Walker.glb").Instantiate<Node3D>();
        AddChild(art);
        _spine = (Node3D)art.FindChild("Spine", true, false);
        _rest = _spine.Position;
        _cape = (Node3D)art.FindChild("Cape", true, false);
        _left = new Side(art, "L");
        _right = new Side(art, "R");
    }

    public void Animate(double dt, float speed)
    {
        if (_spine == null) return;
        float delta = (float)dt;
        _clock += delta;
        _pace = Mathf.MoveToward(_pace, Mathf.Abs(speed), delta * 24f);
        float moving = Mathf.Clamp(_pace * 1.55f, 0f, 1f);
        float running = Mathf.SmoothStep(1.65f, 4.6f, _pace);
        float rate = Mathf.Clamp(.73f + _pace * .27f, .73f, 2.65f);
        float stance = Mathf.Clamp(.577f * rate / Mathf.Max(.1f, _pace), .21f, .53f);
        float step = Mathf.Min(.29f, _pace * stance / (2f * rate));
        _phase = (_phase + delta * rate) % 1f;
        // Lower the hips slightly when the feet are far apart, then rise on push-off.
        float extremity = Mathf.Cos((_phase - stance * .5f) * Mathf.Tau * 2);
        float down = step * step * .76f;
        float bob = -down * (.59f - .41f * extremity);
        float breath = Mathf.Sin(_clock * 2.35f);
        _spine.Position = _rest + Vector3.Up * (bob + .005f * breath);
        _spine.Rotation = new Vector3(.013f * breath - .045f * moving - .14f * running,
            -.105f * moving * Mathf.Cos(_phase * Mathf.Tau), .023f * moving * Mathf.Sin(_phase * Mathf.Tau));
        _cape.Rotation = Vector3.Right * (-.21f * moving - .42f * running
            + .045f * moving * extremity + .022f * breath);
        _left.Stride(_phase, stance, step, moving, running, bob);
        _right.Stride((_phase + .5f) % 1f, stance, step, moving, running, bob);
    }

    private sealed class Side
    {
        private readonly Node3D _arm, _fore, _thigh, _shin, _boot;
        private readonly Vector3 _hip;
        private readonly Vector2 _rest;
        private readonly float _a, _b, _angleA, _angleB;
        public Side(Node3D art, string suffix)
        {
            Node3D Part(string name) => (Node3D)art.FindChild(name + suffix, true, false);
            _arm = Part("Arm");
            _fore = Part("Fore");
            _thigh = Part("Thigh");
            _hip = _thigh.Position;
            _shin = Part("Shin");
            _boot = Part("Boot");
            var u = new Vector2(_shin.Position.Y, _shin.Position.Z);
            var v = new Vector2(_boot.Position.Y, _boot.Position.Z);
            _rest = u + v;
            _a = u.Length();
            _b = v.Length();
            _angleA = u.Angle();
            _angleB = v.Angle();
        }

        public void Stride(float phase, float stance, float step, float moving, float running, float bob)
        {
            float swing = Mathf.Pi * Mathf.Max(0f, (phase - stance) / (1f - stance));
            float z = phase < stance ? 2 * phase / stance - 1 : Mathf.Cos(swing);
            float lift = Mathf.Sin(swing) * moving;
            float rise = lift * (.104f + .168f * running) * (1f + .23f * z);
            // Solve each knee from the required ankle position. Arms counter the legs.
            var d = _rest + new Vector2(rise - bob, z * step);
            float cos = (d.LengthSquared() - _a * _a - _b * _b) / (2 * _a * _b);
            float knee = -Mathf.Acos(Mathf.Clamp(cos, -1, 1));
            float hip = d.Angle() - Mathf.Atan2(_b * Mathf.Sin(knee), _a + _b * Mathf.Cos(knee));
            float a = Mathf.Wrap(hip - _angleA, -Mathf.Pi, Mathf.Pi);
            float b = Mathf.Wrap(knee - _angleB + _angleA, -Mathf.Pi, Mathf.Pi);
            _thigh.Position = _hip + Vector3.Up * bob;
            _thigh.Rotation = Vector3.Right * a;
            _shin.Rotation = Vector3.Right * b;
            _boot.Rotation = Vector3.Right * (-a - b - lift * (.18f + .35f * running));
            float armSwing = Mathf.Cos(Mathf.Tau * (phase - stance * .5f - .25f));
            _arm.Rotation = Vector3.Right * (armSwing * (.46f + .28f * running) * moving - .19f * running);
            _fore.Rotation = Vector3.Right * (.17f * moving + .53f * running);
        }
    }
}
