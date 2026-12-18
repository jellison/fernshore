using Godot;
using static Godot.Mathf;

/// <summary>World locomotion stays on the parent. This rig only poses the painted meshes.</summary>
public partial class RaptorVisual : Node3D
{
    private Node3D body, neck, head, jaw, tail, tip;
    private Vector3 rest;
    private Side left, right;
    private float time, cycle, moving, alert, coil, finish, search, strike, gape;
    private string lastState;

    public override void _Ready()
    {
        var model = GD.Load<PackedScene>("res://Art/Raptor.glb").Instantiate<Node3D>();
        AddChild(model);
        Node3D Joint(string name) => (Node3D)model.FindChild(name, true, false);
        body = Joint("Body");
        rest = body.Position;
        neck = Joint("Neck");
        head = Joint("Head");
        jaw = Joint("Jaw");
        tail = Joint("Tail");
        tip = Joint("TailTip");
        left = new Side(model, "L", -1);
        right = new Side(model, "R", 1);
        var coat = new ShaderMaterial { Shader = GD.Load<Shader>("res://Art/RaptorPlumage.gdshader") };
        foreach (var part in model.FindChildren("*", "MeshInstance3D", true, false))
        {
            var mesh = (MeshInstance3D)part;
            mesh.Layers = 3;
            if (mesh.Name != "EyeL" && mesh.Name != "EyeR")
                mesh.MaterialOverride = coat;
        }
    }

    public void Pose(float dt, float speed, string action, float progress)
    {
        if (body == null) return;
        float t = Clamp(progress, 0, 1);
        dt = Clamp(dt, 0, .1f);
        time += dt;

        // The warning rears and fans the arms. Coil tight to the ground for
        // the last beat of the windup, then unfurl along the committed line.
        float Aim(float x, float target, float rate) =>
            lastState == null ? target : MoveToward(x, target, rate * dt);
        alert = Aim(alert, action == "warning" ? 1 : 0, 5.6f);
        coil = Aim(coil, action == "windup" ? .44f + .56f * SmoothStep(.1f,.86f,t) : 0, 9.5f);
        strike = Aim(strike, action == "lunge" ? .55f + .45f * Sin(Pi*t) : 0, 11);
        finish = Aim(finish, action == "recover" ? 1 - SmoothStep(.18f,.95f,t) : 0, 8);
        search = Aim(search, action == "distracted" ? 1 : 0, 3);
        float open = action switch {
            "warning" => .29f + .48f * Sin(Pi*t),
            "windup" => .08f + .30f * t,
            "lunge" => .06f + .78f * (1 - SmoothStep(.47f,.94f,t)),
            "chase" => .18f,
            _ => .038f + .018f * Sin(3.4f*time)
        };
        gape = Aim(gape, open, 8);
        lastState = action;

        speed = Clamp(Abs(speed),0,14);
        moving = MoveToward(moving, Clamp(speed*1.5f,0,1), dt*6.5f);
        float run = SmoothStep(1.7f,7,speed);
        float rate = Clamp(.52f + speed*.239f,.67f,2.95f);
        cycle = (cycle + rate * dt) % 1;
        float beat = Tau * cycle;
        float wave = moving * Cos(beat);
        float breath = Sin(time*2.63f);
        float land = .95f - .55f*run;
        float bob = .011f * breath + moving * (.021f + .051f*run) * Cos(beat*2 + land)
            - .065f*run + .074f*alert - .229f*coil + .102f*strike - .151f*finish;
        float nod = .004f*breath - .069f*run + .146f*alert - .18f*coil - .13f*strike - .129f*finish;
        body.Position = rest + new Vector3(.03f * wave, bob, .058f*coil - .055f*strike);
        body.Rotation = new(nod, -.043f*wave, -.04f*wave);
        tail.Rotation = new(-.91f*nod + .018f*breath, .118f*wave + .047f*Sin(time*1.66f),0);
        tip.Rotation = new(.018f*Sin(beat)*moving, .066f*Sin(time*1.66f-.69f)-.045f*wave,0);
        float idle = action is "patrol" or "return" or "distracted" ? 1 : 0;
        float scan = idle * (.14f + .25f*search) * Sin(time*1.84f);
        neck.Rotation = new(.016f*breath - .17f*run + .06f*alert - .28f*coil
            - .17f*strike - .19f*finish - .22f*search, scan+.042f*wave,0);
        head.Rotation = new(-.017f*breath + .112f*run - .17f*alert + .24f*coil
            + .06f*strike + .14f*finish + .078f*Sin(time*2.94f)*search, scan*.65f, -.046f*wave);
        jaw.Rotation = new(-gape,0,0);
        float blink = Clamp(Abs((time % 4.81f)-3.78f)*14,.055f,1);
        float stance = Clamp(1.17f*rate / Max(.1f,speed),.24f,.59f);
        float reach = Min(.591f,speed*stance*.5f/rate);
        float raise = moving*(.171f+.241f*run);
        left.Pose(cycle,stance,reach,raise,body.Position-rest,wave,blink,alert,coil,strike,finish);
        right.Pose((cycle+.5f)%1,stance,reach,raise,body.Position-rest,wave,blink,alert,coil,strike,finish);
    }

    private sealed class Side
    {
        private readonly Node3D thigh, shin, ankle, foot, arm, fore, eye;
        private readonly float sign, lenA, lenB, baseA, baseB;
        private readonly Vector2 restToe, metatarsal;
        private readonly Vector3 hip;

        public Side(Node3D model, string suffix, float side)
        {
            Node3D Joint(string name) => (Node3D)model.FindChild(name+suffix,true,false);
            thigh = Joint("Thigh");
            shin = Joint("Shin");
            ankle = Joint("Ankle");
            foot = Joint("Foot");
            arm = Joint("Arm");
            fore = Joint("Fore");
            eye = Joint("Eye");
            sign = side;
            hip = thigh.Position;
            Vector2 YZ(Node3D n) => new(n.Position.Y,n.Position.Z);
            var a = YZ(shin);
            var b = YZ(ankle);
            lenA = a.Length();
            lenB = b.Length();
            baseA = a.Angle();
            baseB = b.Angle();
            metatarsal = YZ(foot);
            restToe = a + b + metatarsal;
        }

        public void Pose(float phase,float stance,float reach,float lift,Vector3 delta,
                         float wave,float blink,float alert,float coil,float strike,float finish)
        {
            // Solve the knee after choosing the angle of the metatarsus. The
            // ball of the foot travels backward at terrain speed in stance.
            float flight = Pi * Max(0,(phase-stance)/(1-stance));
            float distance = reach * (phase<=stance ? phase*2/stance-1 : Cos(flight));
            float height = lift * Sin(flight);
            float kick = sign < 0 ? strike : 0;
            float trail = sign > 0 ? strike : 0;
            distance = Lerp(distance,-.742f*kick+.691f*trail,strike);
            height = Lerp(height,.571f*kick+.17f*trail,strike);
            distance += sign*(.09f + .17f*coil + .088f*finish) * (1-Clamp(reach*2,0,1));
            float pitch = -.53f*distance + .37f*height;
            var target = restToe + new Vector2(height-delta.Y,distance-delta.Z) - metatarsal.Rotated(pitch);
            float knee = -Acos(Clamp((target.LengthSquared()-lenA*lenA-lenB*lenB)/(2*lenA*lenB),-1,1));
            float femur = target.Angle() - Atan2(lenB*Sin(knee),lenA+lenB*Cos(knee));
            float u = Wrap(femur - baseA, -Pi, Pi);
            float v = Wrap(knee - baseB + baseA, -Pi, Pi);
            thigh.Position = hip+delta;
            thigh.Rotation = new(u,0,0);
            shin.Rotation = new(v,0,0);
            ankle.Rotation = new(pitch-u-v,0,0);
            foot.Rotation = new(-pitch-.75f*height+.738f*kick,0,0);
            eye.Scale = new(1,blink,1);
            float fan = .98f*alert + .35f*coil + .79f*strike + .316f*finish;
            arm.Rotation = new(.115f*wave*sign + .98f*strike - .19f*coil, -.13f*sign*fan, .88f*sign*fan);
            fore.Rotation = new(.047f*wave*sign+.17f*alert+.26f*coil-.363f*strike,-sign*fan*.47f,0);
        }
    }
}
