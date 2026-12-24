using Godot;
using static Godot.Mathf;

/// <summary>Wren, leaning in to scratch a belly. Staged for the concept with the
/// game's figure and idle action. The hands follow points on the animal.</summary>
internal partial class ThorncrestFriend : Node3D
{
    TravelerRig figure;
    TravelerRig.Limb left,right;
    Transform3D leftIdle,rightIdle;
    Vector3 leftReach,rightReach;

    public override void _Ready()
    {
        figure=new TravelerRig(this);
        left=new(figure,"Hand.L");right=new(figure,"Hand.R");
        for(int j=0;j<figure.Pose.Length;j++)figure.Pose[j]=figure.Clips.Idle.Sample(j,0);
        figure.Resolve();
        leftIdle=left.Contact;rightIdle=right.Contact;
        Vector3 Along(string side)=>(figure.World[figure.Rig.FindBone("Hand"+side)].Origin-figure.World[figure.Rig.FindBone("Forearm"+side)].Origin).Normalized();
        leftReach=Along(".L");rightReach=Along(".R");
    }

    static Basis Axes(Vector3 along,Vector3 palm)
    {
        var a=along.Normalized();var p=palm.Slide(a).Normalized();
        return new Basis(a,p,a.Cross(p));
    }

    // Both targets are where the fingertips touch, in world space.
    internal void Scratch(float time,Vector3 leftSpot,Vector3 rightSpot,Vector3 look)
    {
        var pose=figure.Pose;
        for(int j=0;j<pose.Length;j++)pose[j]=figure.Clips.Idle.Sample(j,time/3);
        float beat=Sin(time*Tau*2.3f);
        figure.Resolve();
        void Bend(int bone,Vector3 euler)
        {
            var body=figure.World[bone].Basis;
            var parent=body*pose[bone].Basis.Inverse();
            pose[bone].Basis=parent.Inverse()*Basis.FromEuler(euler)*body;
            figure.Resolve();
        }
        // Forward is +Z in the figure. Bend at the waist, rub from the shoulders.
        Bend(figure.Spine,new(.20f+.015f*beat,.05f*beat,0));
        Bend(figure.Chest,new(.16f,.07f*beat,.02f*beat));
        var toward=(figure.Rig.GlobalTransform.AffineInverse()*look-figure.World[figure.Head].Origin).Normalized();
        Bend(figure.Neck,new(-.10f,.35f*Clamp(Atan2(toward.X,toward.Z),-1.3f,1.3f),0));
        Bend(figure.Head,new(-.10f,.35f*Clamp(Atan2(toward.X,toward.Z),-1.3f,1.3f),.04f*beat));
        var into=figure.Rig.GlobalTransform.AffineInverse();
        void Hand(TravelerRig.Limb arm,Transform3D idle,Vector3 along,Vector3 spot,float side)
        {
            var hand=into*spot;
            var reach=new Vector3(-side*.25f,-.10f,1).Normalized();
            var turn=Axes(reach,new Vector3(0,-1,-.25f))*Axes(along,new Vector3(-side,0,0)).Inverse();
            arm.Reach(new Transform3D(turn*idle.Basis,hand-reach*.13f+Vector3.Up*.035f),new Vector3(side*.8f,-.7f,-.3f));
        }
        float l=Sign(leftIdle.Origin.X);
        Hand(left,leftIdle,leftReach,leftSpot,l);
        Hand(right,rightIdle,rightReach,rightSpot,-l);
        figure.Apply();
    }
}
