using Godot;
using static Godot.Mathf;

/// <summary>The same clothed, skinned traveler as on foot. Its origin is the saddle's hip socket.</summary>
internal partial class MountedTraveler : Node3D
{
    private TravelerRig figure;
    private TravelerRig.Limb left,right;
    private float lastY,rise,lean;
    private bool tracking;
    internal Skeleton3D Rig => figure?.Rig;

    public override void _Ready()
    {
        for(Node p=GetParent();p!=null;p=p.GetParent())
            if(p is Expedition { Dedicated:true })return;
        figure=new TravelerRig(this);
        left=new(figure,"Hand.L");
        right=new(figure,"Hand.R");
        VisibilityChanged+=()=>tracking=false;
        Ride(0,0,0);
    }

    public void Ride(float dt,float run,float time)
    {
        if(figure==null)return;
        var seat=GetParent<Node3D>();
        float y=seat.Position.Y;
        bool continuous=tracking && dt>0 && dt<.15f && Abs(y-lastY)<.20f;
        rise=continuous ? Lerp(rise,Clamp((y-lastY)/dt,-1,1),1-Exp(-19*dt)) : 0;
        lean=continuous ? Lerp(lean,run,1-Exp(-13*dt)) : run;
        lastY=y;
        tracking=true;
        var poses=figure.Pose;
        var clips=figure.Clips;
        for(int j=0;j<poses.Length;j++)
        {
            var sitting=clips.Seat.Sample(j,time*.5f);
            poses[j]=lean>0?sitting.InterpolateWith(clips.SeatRun.Sample(j,time*.5f),lean):sitting;
        }

        // Absorb a little of the vertical and rocking motion through the waist.
        // Keep both boots planted in their stirrups and hands on the leather.
        figure.Resolve();
        var a=left.Contact;
        var b=right.Contact;
        var tilt=seat.GlobalRotation;
        float pitch=Clamp(.74f*tilt.X+.045f*rise,-.20f,.26f);
        float bank=Clamp(.74f*tilt.Z,-.18f,.18f);
        var correction=Basis.FromEuler(new Vector3(pitch,-.48f*seat.Rotation.Y,bank));
        ref var waist=ref poses[figure.Spine];
        var body=figure.World[figure.Pelvis].Basis;
        waist.Basis=body.Inverse()*correction*body*waist.Basis;
        figure.Resolve();
        left.Reach(a);
        right.Reach(b);
        figure.Apply();
    }
}
