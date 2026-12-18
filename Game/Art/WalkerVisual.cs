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

    private StrideSkin _skin;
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
        _skin = new StrideSkin(art, StrideSkin.Form.Walker);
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
        float stance = Clamp((.605f + .115f * run + .075f * dash) * cadence / Max(.1f, _pace), .175f, .62f);
        float span = _pace * stance / cadence;
        if (_moving || weight > 0)
            _phase = (_phase + delta * cadence * (1 - .84f * _air)) % 1;
        _moving = weight > 0;
        // Phase zero is left touchdown. Settle into the loaded leg early,
        // then rise gradually into flight. Shoulders trail the hip turn.
        float stride = _phase * Tau;
        float sway = Cos((_phase - .115f) * Tau);
        float footed = weight * (1 - _air);
        float breath = Sin(_clock * 2.3f);
        float load = Cos(2*stride - 1.3f);
        float walk = -.032f - .018f * Cos((_phase - .042f) * Tau * 2);
        float sink = Lerp(walk, -.060f - .031f * load, run);
        Vector3 offset = new(-sway * (.032f - .019f * run) * footed,
            sink * footed + .003f * breath - .058f * _air, 0);
        _pelvis.Position = _spine.Position = _rest + offset;
        float twist = -Cos(stride+.13f) * weight * -_direction.Z;
        _pelvis.Rotation = new(.033f * weight, .132f * twist, -.048f * sway * footed);
        float lean = (.039f + .153f * run + .064f * dash) * weight * (.53f + .47f * Max(0, -_direction.Z));
        _spine.Rotation = new(.011f * breath + lean * _direction.Z
            - .029f * footed * Cos(2*stride - 2.23f) - _air * .12f,
            Cos(stride-.35f) * (.136f + .075f * run) * footed * -_direction.Z * (1 - .77f * _grip),
            .053f * Sin(stride+.36f) * footed - lean * _direction.X);
        // Counter-rotate the neck so the eyes stay level through each stride.
        _head.Quaternion = Quaternion.Identity.Slerp(_spine.Quaternion.Inverse(), .72f + .28f * _grip)
            * new Quaternion(Vector3.Right, _raise * Clamp(_pitch, -.65f, .65f) + .016f * breath - .021f*Sin(2*stride-.89f)*footed*(1-_grip));
        _cape.Rotation = new(-.14f * weight - .20f * run - .094f * dash
            + .044f * footed * Sin(_phase * Tau * 2 - 1.42f) + .016f * breath - .24f * _air,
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
        _skin.Pose((float)dt);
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

        // X is forward travel, Y is ankle lift above neutral, Z is shoe pitch.
        // Translate the ankle around a fixed point on the sole during rollout.
        static Vector3 Roll(float forward, float pitch)
        {
            float pivot = pitch < 0 ? -.16f : .068f;
            return new(forward - pivot * (1 - Cos(pitch)) - .096f * Sin(pitch),
                .096f * (Cos(pitch) - 1) + pivot * Sin(pitch), pitch);
        }

        public void Leg(float phase, float stance, float span, float weight, float run, float dash,
            float air, Vector3 travel, Transform3D root, bool tracking, float uphill)
        {
            float x = phase / stance;
            float u = Clamp((phase - stance) / (1 - stance), 0, 1);
            float swing = Sin(u * Pi);
            float forward = -travel.Z;
            float running = run * SmoothStep(.05f, .86f, forward);
            float heel = Lerp(.18f, .115f - .060f * dash, running) * weight;
            float toe = Lerp(.48f, .75f + .21f * dash, running) * weight;
            float lead = Lerp(.48f * span, .242f + .012f * dash, running);
            float along = lead - span * x;
            float angle = heel * (1 - SmoothStep(0, .34f, x)) - toe * SmoothStep(.49f, 1, x);
            if (x > 1)
            {
                along = lead - span * (1 - SmoothStep(.08f, .92f, u) + .073f * Sin(Tau * u));
                angle = Lerp(-toe, heel, SmoothStep(.18f, .91f, u)) - .14f * weight * swing;
            }
            float lift = swing * weight * (.042f + .039f * run);
            angle *= forward;
            var roll = Roll(0, angle);
            travel.X *= .53f;
            var goal = _ankle + travel * along;
            goal.X -= _sign * (.025f + .031f * run) * weight * (1 - .54f * swing) * Abs(forward);
            if (Abs(travel.X) > .05f) goal.X = _sign * Max(.036f, _sign * goal.X);
            goal.Y += uphill * along * (1 - .65f * swing);
            if (tracking && x < 1 && air < .01f)
            {
                if (!_locked) _anchor = root * goal;
                var lockPoint = root.AffineInverse() * _anchor;
                if (goal.DistanceSquaredTo(lockPoint) < .08f)
                    goal = goal.Lerp(lockPoint, 1 - SmoothStep(.75f, 1, x));
                else _anchor = root * goal;
                _locked = true;
            }
            else _locked = false;
            goal.Z -= roll.X;
            goal.Y += lift + roll.Y;
            // A complete periodic joint track controls the recovery and
            // loading phases together. Map that pose to a terrain-aware
            // ankle target. Only the final solve adjusts to the slope.
            if (running>0)
            {
                float stride=span/stance;
                var k=RunCycle.At(phase,stride);
                float turn=Tau*phase;
                float femur=k.X, shin=k.X-k.Y;
                float f=.011f*Cos(turn+.13f)+.409f*Sin(femur)+.398f*Sin(shin);
                float y=.835f-.031f*Cos(2*turn-1.3f)+.004f*Cos(turn-.60f)
                    -.409f*Cos(femur)-.398f*Cos(shin);
                float crossing=.5f-.5f*Cos(turn-.62f);
                Vector3 driven = new(_sign*(.061f+.027f*crossing) + travel.X*f,
                    y + uphill*f*(1-.67f*crossing), .036f + travel.Z*f);
                angle=Lerp(angle,k.Z - uphill*.65f,running);
                goal=goal.Lerp(driven,running);
            }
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
            // Arms travel opposite the legs. The elbow opens on the way
            // back and folds after the hand passes the hip.
            // Shoulder, elbow and wrist pass their extremes at different
            // times. Leave room for the elbow behind the ribs.
            float u = Tau*(phase-.295f);
            float reach = Cos(u);
            float shoulderAngle = .062f + .746f*reach + .076f*Sin(2*u+.47f);
            float flex = 1.02f + .30f*Cos(u-.54f) + .093f*Cos(2*u+.86f);
            float cross = .12f + .14f*Cos(u-.5f);
            float swing = Sin(Tau * (phase - .09f));
            float rotation = Lerp(.394f * swing, shoulderAngle * (.79f + .24f * dash), run);
            var arm = Quaternion.FromEuler(new Vector3(weight * rotation + _sign * .44f * air,
                _sign * cross * weight, _sign * (.036f * weight + air * .17f)));
            var fore = new Quaternion(Vector3.Right, weight * Lerp(.131f + .075f * swing,
                flex + .051f * dash, run));
            if (grip > 0)
            {
                var handle = pipe.ToGlobal(new Vector3(0, 0, _sign > 0 ? -.114f : -.35f));
                var target = _arm.GetParent<Node3D>().ToLocal(handle) + _hand - _arm.Position;
                Solve(_upper, _lower, target, new Vector3(_sign * .57f, -1, .35f), out var shoulder, out var elbow);
                arm = arm.Slerp(shoulder, grip);
                fore = fore.Slerp(elbow, grip);
            }
            _arm.Quaternion = arm;
            _fore.Quaternion = fore;
        }
    }
}
