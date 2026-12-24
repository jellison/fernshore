using Godot;
using System.Collections.Generic;

/// <summary>Concept playback for the Thorncrest. Compiled only in the disposable
/// copy made by Concepts/Thorncrest/shoot.py. It has no AI, collision or save.</summary>
internal partial class ThorncrestActor : Node3D
{
    // Ground covered by one cycle. Keep in step with GAITS and SCALE in Tools/.
    internal static readonly Dictionary<string,float> Stride=new(){["Walk"]=1.841f,["Trot"]=2.336f,["Charge"]=3.493f,["Push"]=1.487f};
    static readonly HashSet<string> Once=new(){"Thrust","Shake","Flop","Rise"};
    static readonly Transform3D Seat=new Transform3D(new Basis(Vector3.Up,Mathf.Pi),new Vector3(0,2.306f,-.059f)).TranslatedLocal(Vector3.Up*.150f);
    readonly Dictionary<string,(MotionClip Clip,float Seconds)> clips=new();
    internal Skeleton3D Rig;
    internal MountedTraveler Rider;
    Node3D frame,seat;
    MeshInstance3D cloth;
    int spine,chest;
    Transform3D spineRest,chestRest;

    public override void _Ready()
    {
        AddChild(frame=new Node3D());
        var model=GD.Load<PackedScene>("res://Thorncrest.glb").Instantiate<Node3D>();
        model.RotateY(Mathf.Pi);
        frame.AddChild(model);
        Rig=(Skeleton3D)model.FindChildren("*","Skeleton3D",true,false)[0];
        var player=(AnimationPlayer)model.FindChildren("*","AnimationPlayer",true,false)[0];
        player.CallbackModeProcess=AnimationMixer.AnimationCallbackModeProcess.Manual;
        foreach(string name in player.GetAnimationList())
            clips[name]=(new MotionClip(player,Rig,name,!Once.Contains(name)),(float)player.GetAnimation(name).Length);
        player.Stop();player.Active=false;
        foreach(MeshInstance3D mesh in model.FindChildren("*","MeshInstance3D",true,false)){
            mesh.Layers=3;mesh.ExtraCullMargin=3;
            Inkwood.Apply(mesh,.045f);
        }
        spine=Rig.FindBone("Spine");chest=Rig.FindBone("Chest");
        spineRest=Rig.GetBoneGlobalRest(spine).AffineInverse();
        chestRest=Rig.GetBoneGlobalRest(chest).AffineInverse();
    }

    internal void Saddle(bool mounted)
    {
        if(seat!=null){seat.Visible=cloth.Visible=mounted;return;}
        if(!mounted)return;
        var tack=GD.Load<PackedScene>("res://ThorncrestTack.glb").Instantiate<Node3D>();
        var source=(MeshInstance3D)tack.FindChild("Blanket",true,false);
        Rig.AddChild(cloth=new MeshInstance3D{Mesh=source.Mesh,Skin=source.Skin,Skeleton="..",Layers=3,
            MaterialOverride=FieldKit.Paint,ExtraCullMargin=3});
        tack.Free();
        frame.AddChild(seat=new Node3D());
        var kit=GD.Load<PackedScene>("res://Art/TrailGear.glb").Instantiate<Node3D>();
        foreach(string part in new[]{"Tree","Bags"})
            seat.AddChild(new MeshInstance3D{Mesh=((MeshInstance3D)kit.FindChild(part,true,false)).Mesh,Layers=3,MaterialOverride=FieldKit.Paint});
        kit.Free();
        seat.AddChild(Rider=new MountedTraveler{Position=new(0,.246f,-.033f)});
    }

    internal float Length(string clip)=>clips[clip].Seconds;
    internal Vector3 Bone(string name)=>Rig.GlobalTransform*Rig.GetBoneGlobalPose(Rig.FindBone(name)).Origin;
    internal Vector3 Ahead=>-frame.GlobalBasis.Z;

    /// <summary>Phases are in cycles, so a gait can be driven by distance.</summary>
    internal void Pose(string a,float phase,string b=null,float other=0,float weight=0,float dt=1/30f,float run=0,float time=0)
    {
        for(int j=0;j<Rig.GetBoneCount();j++){
            var pose=clips[a].Clip.Sample(j,phase);
            if(b!=null && weight>0)pose=pose.InterpolateWith(clips[b].Clip.Sample(j,other),weight);
            Rig.SetBonePose(j,pose);
        }
        if(seat==null)return;
        var back=Rig.GetBoneGlobalPose(spine)*spineRest;
        var front=Rig.GetBoneGlobalPose(chest)*chestRest;
        // MountedTraveler reads its lean from the seat, which must face the actor's way.
        var local=frame.GlobalTransform.AffineInverse()*Rig.GlobalTransform;
        seat.Transform=local*back.InterpolateWith(front,.4f)*Seat;
        Rider?.Ride(dt,run,time);
    }

    /// <summary>Where a point on the resting skin has moved to.</summary>
    internal Vector3 Skin(string bone,Vector3 rest)
    {
        int j=Rig.FindBone(bone);
        return Rig.GlobalTransform*(Rig.GetBoneGlobalPose(j)*(Rig.GetBoneGlobalRest(j).AffineInverse()*rest));
    }

    internal void Level()=>frame.Rotation=Vector3.Zero;

    /// <summary>Rest the soles on the local ground plane.</summary>
    internal void Plant(Coast land,Vector2 at,float heading)
    {
        var f=new Vector2(-Mathf.Sin(heading),-Mathf.Cos(heading));
        var r=new Vector2(-f.Y,f.X);
        float Y(float ahead,float side){var p=at+f*ahead+r*side;return land.Height(p.X,p.Y);}
        float front=(Y(.95f,.65f)+Y(.95f,-.65f))/2,rear=(Y(-.55f,.6f)+Y(-.55f,-.6f))/2;
        float bank=(Y(.2f,.7f)-Y(.2f,-.7f))/1.4f;
        Position=new(at.X,Mathf.Lerp(rear,front,.37f)+.012f,at.Y);
        Rotation=new(0,heading,0);
        frame.Rotation=new(Mathf.Atan((front-rear)/1.5f),0,Mathf.Atan(bank));
    }
}
