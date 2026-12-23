using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Concept playback for the Quillcrest. Compiled only in the disposable
/// copy made by Concepts/Quillcrest/shoot.py. It has no AI, collision or save.</summary>
internal partial class QuillcrestActor : Node3D
{
    // Ground covered by one cycle. Keep in step with GAITS and SCALE in Tools/.
    static readonly Dictionary<string,float> Stride=new(){["Walk"]=.420f,["Run"]=1.250f};
    static readonly string[] Once={"Hop","Flop"};
    static PackedScene scene;
    static Dictionary<string,(MotionClip Clip,float Seconds)> clips;
    internal Skeleton3D Rig;
    Node3D frame;
    readonly Coast land;
    readonly float size;
    internal Vector2 At;
    internal float Heading,Want,Speed;
    string now="Idle",before="Idle";
    float phase,old,fade=1;

    internal QuillcrestActor(Coast land,float size=1){this.land=land;this.size=size;}

    public override void _Ready()
    {
        scene??=GD.Load<PackedScene>("res://Quillcrest.glb");
        AddChild(frame=new Node3D());
        var model=scene.Instantiate<Node3D>();
        model.RotateY(Mathf.Pi);
        frame.AddChild(model);
        frame.Scale=Vector3.One*size;
        Rig=(Skeleton3D)model.FindChildren("*","Skeleton3D",true,false)[0];
        var player=(AnimationPlayer)model.FindChildren("*","AnimationPlayer",true,false)[0];
        player.CallbackModeProcess=AnimationMixer.AnimationCallbackModeProcess.Manual;
        clips??=player.GetAnimationList().ToDictionary(n=>(string)n,n=>(new MotionClip(player,Rig,n,!Once.Contains((string)n)),(float)player.GetAnimation(n).Length));
        player.Stop();player.Active=false;
        foreach(MeshInstance3D mesh in model.FindChildren("*","MeshInstance3D",true,false)){
            mesh.Layers=3;mesh.ExtraCullMargin=2;
            Inkwood.Apply(mesh,.030f);
        }
    }

    internal static float Length(string clip)=>clips[clip].Seconds;
    internal Vector3 Bone(string name)=>Rig.GlobalTransform*Rig.GetBoneGlobalPose(Rig.FindBone(name)).Origin;

    internal void Put(Vector2 at,float heading,string clip="Idle",float start=0)
    {
        Show();At=at;Heading=Want=heading;now=before=clip;phase=start;fade=1;Speed=0;Step(0);
    }

    /// <summary>Change action. The last one freezes and blends out.</summary>
    internal void Play(string clip,float start=0)
    {
        if(clip==now)return;
        before=now;old=phase;now=clip;phase=start;fade=0;
    }

    internal void Go(float speed,float heading)
    {
        Speed=speed;Want=heading;
        Play(speed>1.6f?"Run":"Walk",phase%1);
    }

    internal void Halt(string clip,float start=0){Speed=0;Play(clip,start);}

    internal void Step(float dt)
    {
        float turn=Mathf.Wrap(Want-Heading,-Mathf.Pi,Mathf.Pi),rate=(now=="Run"?7:3.2f)*dt;
        Heading+=Math.Clamp(turn,-rate,rate);
        At+=new Vector2(-Mathf.Sin(Heading),-Mathf.Cos(Heading))*Speed*dt;
        phase+=Stride.TryGetValue(now,out float stride)?Speed*dt/(stride*size):dt/clips[now].Seconds;
        fade=Math.Min(1,fade+dt/.13f);
        Sample(now,phase,before,old,Mathf.SmoothStep(0,1,fade));
        float Y(float x,float z)=>land.Height(At.X+x,At.Y+z);
        Position=new(At.X,Y(0,0)+.008f,At.Y);
        var up=new Vector3(Y(-.3f,0)-Y(.3f,0),.6f,Y(0,-.3f)-Y(0,.3f)).Normalized();
        var ahead=new Vector3(-Mathf.Sin(Heading),0,-Mathf.Cos(Heading)).Slide(up).Normalized();
        Basis=Basis.LookingAt(ahead,up);
    }

    /// <summary>One exact pose at the given place, for the design views.</summary>
    internal void Still(string clip,float at,Vector3 position)
    {
        Show();Position=position;Rotation=Vector3.Zero;Sample(clip,at,clip,at,1);
    }

    void Sample(string a,float at,string b,float other,float weight)
    {
        for(int j=0;j<Rig.GetBoneCount();j++){
            var pose=clips[a].Clip.Sample(j,at);
            if(weight<1)pose=clips[b].Clip.Sample(j,other).InterpolateWith(pose,weight);
            Rig.SetBonePose(j,pose);
        }
    }
}
