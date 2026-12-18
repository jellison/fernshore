using Godot;
using static Godot.Mathf;

/// <summary>On-foot traveler. Motion is in metres and cycles per second.</summary>
public partial class WalkerVisual : Node3D
{
    Node3D _spine, _pelvis, _cape, _head, _pipe;
    Vector3 _rest, _previous, _mouth;
    Side _left, _right;
    float _phase, _clock, _pace, _air, _grip, _pitch, _kick, _raise;
    bool _moving, _held, _aim;
    Vector3 _direction = Vector3.Forward;

    public override void _Ready()
    {
        var art = GD.Load<PackedScene>("res://Art/Walker.glb").Instantiate<Node3D>();
        AddChild(art);
        Node3D Part(string name) => (Node3D)art.FindChild(name, true, false);
        _spine = Part("Spine");
        _rest = _spine.Position;
        _pelvis = Part("Pelvis");
        _head = Part("Head");
        _cape = Part("Cape");
        _pipe = Part("ReedPipe");
        _pipe.Visible = false;
        _mouth = _pipe.Position;
        _left = new Side(art, "L", -1);
        _right = new Side(art, "R", 1);
        _previous = GlobalPosition;
    }

    public void HoldPipe(bool held, bool aim, float kick, float pitch = 0)
    {
        _held = held;
        _aim = held && aim;
        _pitch = pitch;
        _kick = Clamp(kick, 0, 1);
    }

    public void Animate(double dt, float speed, bool airborne = false)
    {
        if (_spine == null || dt <= 0) return;
        float delta = (float)dt;
        _clock += delta;
        _air = MoveToward(_air, airborne ? 1 : 0, delta * 9);
        _grip = MoveToward(_grip, _held ? 1 : 0, delta * 8);
        _raise = MoveToward(_raise, _aim || _kick > 0 ? 1 : 0, delta * 10);
        speed = Min(Abs(speed), 8);
        _pace = MoveToward(_pace, speed, delta * 25);
        float weight = SmoothStep(0, .9f, _pace);
        float run = SmoothStep(1.35f, 4.45f, _pace);
        float dash = SmoothStep(4.45f, 7.5f, _pace);

        var root = GlobalTransform;
        var local = root.Basis.Inverse() * (root.Origin - _previous);
        float rise = local.Y;
        _previous = root.Origin;
        float length = local.Length();
        local.Y = 0;
        bool tracking = length < 12 * delta && local.LengthSquared() > .000001f && speed > .03f;
        Vector3 travel = tracking ? local.Normalized() : Vector3.Forward;
        _direction = _direction.Lerp(travel, 1 - Exp(-24 * delta));
        float uphill = tracking ? Clamp(rise / length, -.36f, .36f) : 0;

        // A running cycle has two short contacts separated by flight. Keep a
        // consistent distance per contact, lengthening the swing at a sprint.
        float cadence = .62f + Min(_pace, 2) * .22f + run * .49f + dash * .27f;
        float stance = Clamp((.63f + .11f * run + .07f * dash) * cadence / Max(.1f, _pace), .175f, .62f);
        float span = _pace * stance / cadence;
        if (_moving || weight > 0)
            _phase = (_phase + delta * cadence * (1 - .84f * _air)) % 1;
        _moving = weight > 0;
        float beat = Cos(_phase * Tau * 2);
        float sway = Cos(_phase * Tau);
        float reach = Sin(_phase * Tau);
        float footed = weight * (1 - _air);
        float breath = Sin(_clock * 2.3f);
        float bob = Lerp(-.044f + .024f * beat, -.094f - (.041f + .011f * dash) * beat, run);
        Vector3 offset = new(-sway * (.034f - .02f * run) * footed,
            bob * footed + .003f * breath - .058f * _air, 0);
        _pelvis.Position = _spine.Position = _rest + offset;
        float twist = reach * weight * -_direction.Z;
        _pelvis.Rotation = new(.03f * weight, .119f * twist, -.044f * sway * footed);
        float lean = (.036f + .118f * run + .067f * dash) * weight;
        _spine.Rotation = new(.011f * breath + lean * _direction.Z + .024f * beat * footed - _air * .12f,
            -twist * (.135f + .058f * run) * (1 - .72f * _grip),
            .033f * sway * footed - lean * _direction.X);
        // Counter-rotate the neck so the eyes stay level through each stride.
        _head.Quaternion = Quaternion.Identity.Slerp(_spine.Quaternion.Inverse(), .84f + .16f * _grip)
            * new Quaternion(Vector3.Right, _raise * Clamp(_pitch, -.65f, .65f) + .016f * breath);
        _cape.Rotation = new(-.19f * weight - .39f * run - .092f * dash
            + .082f * footed * Sin(_phase * Tau * 2 - .7f) + .016f * breath - .24f * _air,
            .08f * twist, .04f * sway * footed);
        _pipe.Visible = _held;
        _pipe.Position = _mouth + (1 - _raise) * new Vector3(.076f, -.188f, -.09f);
        float neck = Clamp(_pitch, -.65f, .65f);
        _pipe.Rotation = new((1 - _raise) * -.37f + _raise * Clamp(_pitch - neck, -.4f, .4f)
            + .026f * _kick, .29f * (1 - _raise), 0);
        Move(_left, _phase);
        Move(_right, (_phase + .5f) % 1);

        void Move(Side side, float phase)
        {
            side.Leg(phase, stance, span, weight, run, dash, _air, _direction,
                root, tracking, uphill);
            side.Arm(phase, weight, run, dash, _air, _grip, _pipe);
        }
    }

    private sealed class Side
    {
        readonly Node3D _arm, _fore, _thigh, _shin, _boot;
        readonly Vector3 _upper, _lower, _hand, _femur, _tibia, _ankle;
        readonly int _sign;
        Vector3 _anchor;
        bool _locked;

        public Side(Node3D art, string suffix, int sign)
        {
            _sign = sign;
            Node3D Part(string name) => (Node3D)art.FindChild(name + suffix, true, false);
            _arm = Part("Arm");
            _fore = Part("Fore");
            _thigh = Part("Thigh");
            _shin = Part("Shin");
            _boot = Part("Boot");
            _femur = _shin.Position;
            _tibia = _boot.Position;
            _ankle = _thigh.Position + _femur + _tibia + _thigh.GetParent<Node3D>().Position;
            _upper = _fore.Position;
            _lower = new(sign * .009f, -.258f, -.092f);
            _hand = new(sign * .014f, -.007f, 0);
        }

        // Analytic two-bone solution. The pole is the desired direction for
        // the knee (or elbow) in the plane perpendicular to the target.
        static void Solve(Vector3 upper, Vector3 lower, Vector3 target, Vector3 pole,
            out Quaternion first, out Quaternion second)
        {
            float a = upper.Length(), b = lower.Length();
            float d = Clamp(target.Length(), Abs(a - b) + .0001f, a + b - .0001f);
            var axis = target.Normalized();
            float along = (a * a - b * b + d * d) / (2 * d);
            var joint = axis * along + pole.Slide(axis).Normalized() * Sqrt(Max(0, a * a - along * along));
            first = new Quaternion(upper.Normalized(), joint.Normalized());
            var end = first.Inverse() * (axis * d - joint);
            second = new Quaternion(lower.Normalized(), end.Normalized());
        }

        public void Leg(float phase, float stance, float span, float weight, float run, float dash,
            float air, Vector3 travel, Transform3D root, bool tracking, float uphill)
        {
            // Mid-stance occurs at phase zero. Roll around the heel and toe
            // rather than rotating the boot about an ankle buried in the floor.
            float time = (phase + stance * .5f) % 1;
            float x = time / stance;
            float u = Clamp((time - stance) / (1 - stance), 0, 1);
            float swing = Sin(u * Pi);
            float heel = (.18f - .1f * run) * weight;
            float toe = (.48f + .32f * run) * weight;
            float angle = heel * (1 - SmoothStep(0, .32f, x)) - toe * SmoothStep(.56f, 1, x);
            float lead = .48f - .077f * run;
            float along = (lead - x) * span;
            if (time >= stance)
            {
                // Heel folds upward first. The knee then passes the planted
                // leg, the shoe swings forward and retracts before contact.
                float pass = SmoothStep(.12f, .88f, u);
                along = span * (lead - 1 + pass - (.085f + .09f * run) * Sin(Tau * u));
                angle = Lerp(-toe, heel, SmoothStep(.24f, .87f, u)) - (.13f + .15f * run) * swing;
            }

            // A side step keeps the feet apart. During reverse motion transfer
            // weight toe-first, with the heel coming up in the swing.
            float forward = -travel.Z;
            angle *= forward;
            travel.X *= .53f;
            float elevation = swing * weight * (.07f + .196f * run + .074f * dash)
                * (1 + (.25f + .27f * run) * Cos(u * Pi));
            float pivot = angle < 0 ? -.16f : .068f;
            float rocker = pivot * (1 - Cos(angle)) + .096f * Sin(angle);
            float height = .096f * (Cos(angle) - 1) + pivot * Sin(angle);
            var goal = _ankle + travel * along;
            goal.X -= _sign * (.025f + .031f * run) * weight * (1 - .54f * swing) * Abs(forward);
            if (Abs(travel.X) > .05f) goal.X = _sign * Max(.036f, _sign * goal.X);
            goal.Y += uphill * along;
            if (tracking && time < stance && air < .01f)
            {
                if (!_locked) _anchor = root * goal;
                var lockPoint = root.AffineInverse() * _anchor;
                if (goal.DistanceSquaredTo(lockPoint) < .08f)
                    goal = goal.Lerp(lockPoint, 1 - SmoothStep(.75f, 1, x));
                else _anchor = root * goal;
                _locked = true;
            }
            else _locked = false;
            goal.Z += rocker;
            goal.Y += elevation + height;
            goal = goal.Lerp(_ankle + new Vector3(0, _sign < 0 ? .19f : .32f, _sign < 0 ? -.34f : .34f), air);
            angle = Lerp(angle, _sign < 0 ? -.09f : -.85f, air);
            var pelvis = _thigh.GetParent<Node3D>().Transform;
            var ankle = pelvis.AffineInverse() * goal - _thigh.Position;
            Solve(_femur, _tibia, ankle, new Vector3(_sign * .118f, 0, -1), out var hip, out var knee);
            _thigh.Quaternion = hip;
            _shin.Quaternion = knee;
            _boot.Quaternion = (pelvis.Basis.GetRotationQuaternion() * hip * knee).Inverse()
                * Quaternion.FromEuler(new Vector3(angle, -_sign * .055f, 0));
        }

        public void Arm(float phase, float weight, float run, float dash, float air, float grip, Node3D pipe)
        {
            float swing = Sin(Tau * phase - .12f);
            float rotation = (.48f + .27f * run + .12f * dash) * swing - .065f * run;
            var arm = Quaternion.FromEuler(new Vector3(weight * rotation + _sign * .44f * air,
                _sign * .17f * weight, _sign * (.079f * weight + air * .17f)));
            var fore = new Quaternion(Vector3.Right, weight * (.13f + .67f * run + .14f * dash + swing * .074f));
            if (grip > 0)
            {
                var handle = pipe.ToGlobal(new Vector3(0, 0, _sign > 0 ? -.114f : -.35f));
                var target = _arm.GetParent<Node3D>().ToLocal(handle) + _hand - _arm.Position;
                Solve(_upper, _lower, target, new Vector3(_sign * .57f, -1, .35f), out var a, out var b);
                arm = arm.Slerp(a, grip);
                fore = fore.Slerp(b, grip);
            }
            _arm.Quaternion = arm;
            _fore.Quaternion = fore;
        }
    }
}
