using Godot;
using static System.MathF;

// One rig for the entire herd. Pattern, calls and body language follow the
// persistent animal through offers, accidents, taming and changes of rider.
public partial class BrackenVisual
{
    int coat=-1, skull;
    bool silent;
    AudioStreamPlayer3D voice;
    ShaderMaterial hide;
    string mood="wait";
    float browse, watch, offer, glance;
    public bool CallsMuted {
        get=>silent;
        set { silent=value; if(silent && voice?.Playing==true)voice.Stop(); }
    }

    public void SetWild(int pattern)
    {
        coat=Mathf.Clamp(pattern,0,3);
        hide.SetShaderParameter("coat",coat);
        time=1.731f*coat;
        phase=.213f*coat;
        SetGear(null,0);
        SetRider(false);
    }

    public void Contact(bool alarm=false)
    {
        if(silent || coat<0 || voice?.Playing==true)return;
        if(voice==null){
            voice=new AudioStreamPlayer3D {
                Stream=GD.Load<AudioStreamWav>("res://Audio/call.wav"),
                UnitSize=5, MaxDistance=54, VolumeDb=-4.5f
            };
            rig.AddChild(voice);
        }
        voice.Position=rig.GetBoneGlobalPose(skull).Origin;
        voice.PitchScale=(coat switch { 0=>.87f,1=>.72f,2=>1.12f,_=>.97f })*(alarm?1.22f:1);
        voice.Play();
    }

    public void Posture(string next)=>mood=next;

    void Attitude(float dt,float drive,float settle)
    {
        bool feeding=!mounted && mood=="graze" && drive<.2f;
        bool hazard=mood is "alert" or "flee";
        float step=tracking?dt:1;
        // A grazing animal lifts its neck quickly in response to danger.
        // Give the crest time to settle before it dips down again.
        browse=Mathf.MoveToward(browse,feeding?1:0,step*(feeding?.89f:hazard?2.7f:1.53f));
        watch=Mathf.MoveToward(watch,hazard?1:0,step*2.1f);
        offer=Mathf.MoveToward(offer,mood=="approach"?1:0,step*1.88f);
        glance=Mathf.SmoothStep(0,1,watch)*(1-settle)*(1-.86f*drive);
    }

    Transform3D Gait(int j,float drive,float settle)
    {
        // At a steady pace sample only the actions contributing to the pose.
        Transform3D pose=default;
        if(drive>0){
            if(SprintBlend==1)pose=clips.Run.Sample(j,phase);
            else {
                if(TrotBlend==1)pose=clips.Trot.Sample(j,phase);
                else {
                    pose=clips.Walk.Sample(j,phase);
                    if(TrotBlend>0)pose=pose.InterpolateWith(clips.Trot.Sample(j,phase),TrotBlend);
                }
                if(SprintBlend>0)pose=pose.InterpolateWith(clips.Run.Sample(j,phase),SprintBlend);
            }
        }
        if(drive<1){
            float eat=Mathf.SmoothStep(0,1,browse);
            var idle=eat==1 ? clips.Graze.Sample(j,time/4.1f) : clips.Idle.Sample(j,time/3.2f);
            if(eat>0 && eat<1)idle=idle.InterpolateWith(clips.Graze.Sample(j,time/4.1f),eat);
            pose=drive==0?idle:idle.InterpolateWith(pose,drive);
        }
        if(glance>0)pose=pose.InterpolateWith(clips.Alert.Sample(j,time/2.8f),glance);
        if(offer>0 && (j==neck || j==nape || j==skull))
            pose=pose.InterpolateWith(clips.Reach.Sample(j,time/2.2f),Mathf.SmoothStep(0,1,offer)*(1-.68f*drive));
        if(settle>0)pose=pose.InterpolateWith(clips.Rest.Sample(j,time/1.8f),settle);
        if(j==neck && weak>0)pose.Basis=new Basis(Vector3.Right,.18f*weak)*pose.Basis;
        return pose;
    }
}
