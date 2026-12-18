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

    private StrideSkin _skin;
    public override void _Ready()
    {
        trackMotion = GetParent() is CharacterBody3D;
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
        _skin = new StrideSkin(model, StrideSkin.Form.Hunter);
    }

    // A height sampler keeps visual foot placement independent from the
    // collision capsule. Preview scenes can still pose the model on a plane.
    public System.Func<float, float, float> Ground { get; set; }
    private float heading, turn, tailLag, strideSpeed, bank, scanAmount, stride, brake, slope;
    private bool trackMotion;

    public void Pose(float dt, float speed, string action, float progress)
    {
        if (body == null) return;
        dt = Clamp(dt,0,.1f);
        float t = Clamp(progress,0,1);
        time += dt;
        float Approach(float a,float b,float rate) =>
            lastState==null ? b : Lerp(a,b,1-Exp(-dt*rate));
        var frame = GlobalTransform;
        float yaw = Atan2(frame.Basis.Z.X,frame.Basis.Z.Z);
        float angle = Wrap(yaw-heading,-Pi,Pi);
        heading = yaw;
        float angular = dt>0 && lastState!=null && Abs(angle)<1 ? angle/dt : 0;
        turn = Approach(turn,Clamp(angular/5.4f,-1,1),13);
        tailLag = Approach(tailLag,turn,7.8f);
        bool leaping = action=="lunge";
        // The leap has its own takeoff, airborne and landing phases. Its high
        // velocity must never drive a 13.5 m/s walking cycle.
        float pace = leaping ? 0 : Clamp(Abs(speed),0,7.4f);
        float previous = strideSpeed;
        strideSpeed = Approach(strideSpeed,pace,19);
        brake = Approach(brake,Clamp((previous-pace)*.24f,-.54f,1),11);
        float running = SmoothStep(1.6f,6.65f,strideSpeed);
        bank = Approach(bank,turn*(.034f+.165f*running),9.5f);
        float activity = Clamp(strideSpeed*1.6f+.79f*Abs(turn),0,1);
        moving = Approach(moving,activity,20);
        float rate = .532f+.148f*strideSpeed+.69f*Abs(turn)*(1-running);
        if (!leaping)
            cycle = (cycle + dt * rate * Max(moving,.05f)) % 1;
        // Walk with overlapping supports. At speed a stride includes two
        // suspended phases, separated by roughly 1.4 m on each supporting leg.
        float length = strideSpeed / rate;
        float stance = Min(Lerp(.607f,.32f,running),Lerp(1.14f,1.4f,running)/Max(1,length));
        stride = Approach(stride,length*stance*.5f,31);
        float beat = Tau*cycle;
        float weight = moving*Cos(beat-.87f);
        float hipTwist = -moving*Cos(beat+.14f);
        // Land, yield quickly under load, then drive out of the step. The
        // flight apex falls shortly before the other foot begins to load.
        float halfStep = (cycle*2)%1;
        float load = halfStep < .29f ? SmoothStep(-.17f,.29f,halfStep)
            : halfStep < .83f ? 1-SmoothStep(.29f,.83f,halfStep)
            : SmoothStep(.83f,1.29f,halfStep);
        float heave = moving*Lerp(-.031f,.068f,running)*(.5f-load);
        float rock = moving*(.023f*Sin(2*beat-.65f)+.005f*Sin(4*beat+.1f));
        float breath = Sin(time*2.63f);

        // The head and mantle advertise the same timing as the combat code.
        // Hold the last part of the crouch and release in a single bound.
        alert = Approach(alert,action=="warning" ? 1 : 0,10);
        coil = Approach(coil,action=="windup" ? .46f+.54f*SmoothStep(.09f,.79f,t) : 0,leaping?27:12);
        strike = Approach(strike,leaping ? 1-SmoothStep(.79f,1,t) : 0,32);
        float air = leaping ? 4*t*(1-t) : 0;
        finish = Approach(finish, action=="recover" ? 1-SmoothStep(.07f,.86f,t) : 0,15);
        search = Approach(search,action=="distracted" ? 1 : 0,5);
        scanAmount = Approach(scanAmount,action is "patrol" or "return" or "distracted" ? 1 : 0,8);
        float open = action switch {
            "warning" => .24f+.41f*Sin(Pi*t)+.064f*Sin(5*Pi*t),
            "windup" => .092f+.29f*t,
            "lunge" => .045f+.72f*(1-SmoothStep(.43f,.9f,t)),
            "chase" => .16f,
            _ => .038f+.019f*Sin(3.4f*time)
        };
        gape = Approach(gape,open,23);
        lastState = action;

        float scan = scanAmount*(.116f+.25f*search)*Sin(time*1.79f);
        float bob = (.011f-.006f*moving)*breath + heave
            - .039f*running + .065f*alert - .226f*coil + .188f*air
            - .164f*finish - .055f*Abs(brake);
        if(Ground!=null){
            var ahead = frame.Origin-frame.Basis.Z;
            var behind = frame.Origin+frame.Basis.Z;
            float grade = (Ground(ahead.X,ahead.Z)-Ground(behind.X,behind.Z))*.5f;
            slope = Approach(slope,Clamp(grade,-.29f,.29f),11);
        }
        float nod = slope*.74f + .006f*breath - .077f*running + .128f*alert - .163f*coil
            - .115f*strike -.138f*finish -.042f*brake + rock;
        float sweep = .082f*hipTwist;
        var delta = new Vector3(-weight*(.052f-.022f*running)-.19f*bank,bob,
            .063f*coil-.101f*strike-.068f*brake+.012f*moving*Sin(2*beat+.2f));
        body.Position = rest+delta;
        body.Rotation = new(nod,sweep-.091f*turn,.045f*weight+bank);
        // A long counterweight. Delay the distal response to the hip and
        // suppress vertical oscillation at the root as the trunk pitches.
        tail.Rotation = new(-.99f*nod+.71f*slope+.018f*breath+.36f*heave,
            -.121f*hipTwist+.032f*Sin(time*1.66f)-.30f*turn,-.45f*bank);
        tip.Rotation = new(.029f*moving*Sin(2*beat-1.12f),
            .039f*Sin(time*1.66f-.69f)+.055f*moving*Sin(beat-1.05f)-.31f*tailLag,0);

        // Both trunk and neck pitch move the eyes. Compensate at the base
        // of the neck using its 72 cm horizontal reach, then hold the skull
        // level independently. Preserve the large intentional attack cues.
        float headLift = -.018f*breath - 1.18f*heave - 1.66f*rock;
        float pan = -1.81f*sweep-.036f*weight;
        neck.Rotation = new(.021f*breath-.116f*running+.062f*alert-.284f*coil
            -.16f*strike-.188f*finish-.18f*search+headLift,
            scan+pan+.155f*turn,-.047f*weight-.48f*bank);
        head.Rotation = new(-.01f*breath+.15f*running-.162f*alert+.245f*coil
            +.049f*strike+.142f*finish+.074f*Sin(time*2.94f)*search-headLift-rock,
            scan*.57f+.048f*turn-pan-sweep,-.43f*bank);
        jaw.Rotation = new(-gape,0,0);
        float blink = Clamp(Abs((time % 4.81f)-3.78f)*17,.065f,1);
        var step = new Gait(frame,Ground,trackMotion,pace<.05f&&air==0,stance,stride,running,moving,delta,
            hipTwist,weight,blink,alert,coil,strike,air,finish,bank,leaping?t:1,dt);
        left.Pose(cycle,in step);
        right.Pose((cycle+.5f)%1,in step);
        _skin.Pose(dt);
    }

    private readonly record struct Gait(Transform3D Frame,System.Func<float,float,float> Ground,
        bool Track,bool Stopping,float Stance,float Reach,float Run,float Moving,Vector3 Delta,
        float Twist,float Weight,float Blink,float Alert,float Coil,float Strike,
        float Air,float Finish,float Bank,float Progress,float Dt);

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

        private bool planted;
        private Vector3 contact,correction;

        // Poses in the free part of a stride. Z is in half-strides, Y
        // is clearance above the rolling claw, angles in degrees from
        // horizontal for the toes and from vertical for the metatarsus.
        private readonly record struct Key(float At, Vector4 Pose);
        private static readonly Key[] Flight = {
            new(0,   new(1,     0,      0,  -9)), // Last flat contact
            new(.08f,new(1.29f, .012f,-17, -21)), // Push through the claws
            new(.18f,new(1.47f, .048f,-49, -29)), // Trail the body
            new(.30f,new(1.25f, .133f,-75, -28)),
            new(.43f,new(.69f,  .175f,-73, -11)), // Fold and lead with the knee
            new(.54f,new(.057f, .137f,-54,  25)),
            new(.66f,new(-.588f,.103f,-22,  49)),
            new(.78f,new(-1.126f,.135f, 6,  52)), // Unfold ahead of the hip
            new(.89f,new(-1.26f,.063f, 11,  46)),
            new(1,   new(-1,    0,      0,  40))  // Pull back into contact
        };

        private static Vector4 Swing(float u,float stance)
        {
            int i=0;
            while (i<Flight.Length-2 && u>Flight[i+1].At) i++;
            var a=Flight[i]; var b=Flight[i+1];
            // Hermite tangents at both contacts match the ground velocity.
            Vector4 Velocity(int j) {
                if(j==0 || j==Flight.Length-1)
                    return new(2*(1-stance)/stance,0,0,(j==0?-84:11)*(1-stance)/stance);
                var l=Flight[j-1]; var r=Flight[j+1];
                return (r.Pose-l.Pose)/(r.At-l.At);
            }
            float span=b.At-a.At;
            float t=(u-a.At)/span;
            return a.Pose.Lerp(b.Pose,t*t*(3-2*t)) +
                span*t*(1-t)*((1-t)*Velocity(i)-t*Velocity(i+1));
        }

        public void Pose(float phase,in Gait g)
        {
            float s = g.Stance;
            float supportPhase = Min(1,phase/s);
            float swing = Clamp((phase-s)/(1-s),0,1);
            var key = Swing(swing,s);
            float d = phase<=s ? 2*supportPhase-1 : key.X;
            float lift = g.Moving*Sin(Pi*swing);
            float travel = d*g.Reach+sign*(.129f+.113f*g.Coil+.089f*g.Finish)*(1-g.Moving);
            // Leave clearance for the long claws even while the heel curls
            // forward. Articulate through the ball instead of lifting a flat
            // foot straight up under the belly.
            float footAngle = DegToRad(key.Z)*Lerp(.33f,1,g.Run)*g.Moving;
            float rise = Max(0,-.35f*Sin(footAngle)+.068f*(Cos(footAngle)-1));
            float height = rise + Max(0,key.Y)*Lerp(.43f,1,g.Run)*g.Moving;
            float hock = phase<=s ? 40+supportPhase*(11+supportPhase*(-85+25*supportPhase)) : key.W;
            if(g.Air>0 || g.Strike>.001f){
                bool lead = sign<0;
                float extension = SmoothStep(.05f,.72f,g.Progress);
                float kicked = lead ? -.37f-.394f*extension : .67f-.42f*extension;
                travel = Lerp(travel,kicked,g.Strike);
                height += g.Air*(lead?.568f:.345f);
                footAngle += g.Air*(lead?.43f:-.68f);
            }
            Vector3 offset = g.Delta;
            offset.Y += sign*(.195f*g.Bank+.012f*g.Weight);
            offset.Z -= sign*.020f*g.Twist;
            var baseHip = hip+offset;
            var ball = hip + new Vector3(-sign*.091f*g.Moving,restToe.X,restToe.Y+travel);
            // Anchor the toe to a point on the coast during support. Never
            // drag a previous anchor through a teleport or a sharp pivot.
            bool settled = (g.Stopping||g.Moving<.79f) && height<.01f;
            bool support = g.Track && (settled||phase<=s) && g.Air==0;
            if(support && planted){
                var diff = g.Frame.Inverse()*contact-ball;
                diff.Y = 0;
                // Release a strained plant during a pivot rather than
                // allowing the legs to cross or snapping to a new position.
                float limit = settled ? .1444f : .035f;
                // An interrupted chase can leave a foot well behind the hip.
                // Let the animal brace there through its windup instead of
                // sliding that foot back into a symmetrical standing pose.
                bool brace = g.Stopping && Abs(diff.X)<.12f &&
                    Abs(ball.Z+diff.Z)<.81f && Abs(diff.Z)<1.15f;
                if(brace || diff.LengthSquared()<limit)correction=diff;
                else support=false;
            }
            if(!support||!planted) {
                float release = g.Air>0 ? Lerp(7,23,SmoothStep(0,.35f,g.Progress)) : 23;
                correction *= Exp(-release*g.Dt);
            }
            ball+=correction;
            if(support&&!planted)contact=g.Frame*ball;
            planted=support;
            if(g.Ground!=null){
                Vector3 pos = g.Frame*ball;
                var front = pos-g.Frame.Basis.Z*.32f;
                float land = g.Ground(pos.X,pos.Z);
                float tilt = Clamp(Atan2(g.Ground(front.X,front.Z)-land,.32f),-.41f,.41f);
                ball.Y += Clamp(land-g.Frame.Origin.Y,-.24f,.24f)-.005f;
                footAngle += tilt*(1-lift);
            }
            ball.Y += height;
            float pitch = Lerp(-.59f*(ball.Z-restToe.Y)+.17f*lift,
                DegToRad(hock)-.5424f,g.Run*g.Moving*(1-g.Strike))+.13f*g.Coil;
            // Rotate the entire sagittal plane toward the planted foot before
            // solving the two long bones from the desired hock position.
            float roll = Atan2(ball.X-baseHip.X, Max(.16f,baseHip.Y-ball.Y));
            var toe = (ball-baseHip).Rotated(Vector3.Back,-roll);
            var goal = new Vector2(toe.Y,toe.Z)-metatarsal.Rotated(pitch);
            float knee = -Acos(Clamp((goal.LengthSquared()-lenA*lenA-lenB*lenB)/(2*lenA*lenB),-1,1));
            float femur = goal.Angle()-Atan2(lenB*Sin(knee),lenA+lenB*Cos(knee));
            float u = Wrap(femur-baseA,-Pi,Pi);
            float v = Wrap(knee-baseB+baseA,-Pi,Pi);
            thigh.Position = baseHip;
            thigh.Basis = new Basis(Vector3.Back,roll) * new Basis(Vector3.Right,u);
            shin.Rotation = new(v,0,0);
            ankle.Rotation = new(pitch-u-v,0,0);
            foot.Basis = new Basis(Vector3.Right,-pitch) * new Basis(Vector3.Back,-roll)
                * new Basis(Vector3.Right,footAngle);
            eye.Scale = new(1,g.Blink,1);
            // Tuck the wrists on the drive, letting the outer feathers
            // follow the shoulder instead of swinging the arm as a unit.
            float drive = g.Moving*Cos(Tau*(phase+.019f));
            float wrist = g.Moving*Cos(Tau*(phase-.10f));
            float fan = .94f*g.Alert+.285f*g.Coil+.65f*g.Strike+.34f*g.Finish;
            arm.Rotation = new(-Lerp(.14f,.285f,g.Run)*drive+1.10f*g.Strike-.151f*g.Coil-.09f*g.Run,
                -sign*(.13f*fan+.095f*g.Run),.884f*sign*fan+.34f*g.Bank+sign*(.245f+.112f*wrist)*g.Run);
            fore.Rotation = new(.185f*g.Run+.17f*wrist+.174f*g.Alert+.244f*g.Coil-.36f*g.Strike,
                -sign*fan*.47f,0);
        }
    }
}
