using Godot;
using static System.MathF;

/// <summary>
/// Keep the baked heel-to-toe roll and adapt the leg above it to the coast.
/// Each sole is a compact set of support points from the actual rest mesh.
/// The weighted hide, saddle, collision body and game velocity stay independent.
/// </summary>
internal sealed class ParasaurFeet
{
    // Sampled along the lower envelope over the range of ankle pitches,
    // in the skeleton's bind space (+Z toward the bill).
    static readonly Vector3[] Fore={
        new(.3092f,.0233f,1.3242f),new(.3246f,.0152f,1.3442f),new(.4052f,.0097f,1.4432f),
        new(.2432f,.0096f,1.4952f),new(.4030f,.0089f,1.4985f),new(.3347f,.0085f,1.5145f),
        new(.3253f,.0126f,1.5374f),new(.3203f,.0167f,1.5456f),new(.3273f,.0224f,1.5539f),
        new(.3282f,.0373f,1.5621f)};
    static readonly Vector3[] Hind={
        new(.3701f,.0349f,-.3396f),new(.3164f,.0278f,-.3212f),new(.3551f,.0166f,-.2878f),
        new(.2166f,.0093f,.0146f),new(.4758f,.0090f,.0015f),new(.3416f,.0098f,.0967f),
        new(.3587f,.0136f,.1127f),new(.3472f,.0142f,.1170f),new(.3308f,.0190f,.1249f),
        new(.3531f,.0261f,.1342f),new(.3371f,.0330f,.1396f),new(.3456f,.0393f,.1426f)};
    internal static Vector3[] Sole(bool hind)=>hind?Hind:Fore;
    readonly Skeleton3D rig;
    readonly Leg[] legs;
    sealed class Leg
    {
        public readonly int End,Lower,Joint,Upper,Base;
        public readonly bool Hind;
        public readonly Vector3[] Sole;
        public float Lift;
        public Leg(Skeleton3D rig,bool hind,string side)
        {
            Hind=hind;
            End=rig.FindBone((hind?"Foot":"Hand")+side);
            Lower=rig.GetBoneParent(End);
            Joint=rig.GetBoneParent(Lower);
            Upper=rig.GetBoneParent(Joint);
            Base=rig.GetBoneParent(Upper);
            var inverse=rig.GetBoneGlobalRest(End).AffineInverse();
            Sole=System.Array.ConvertAll(ParasaurFeet.Sole(hind),v=>{
                if(side==".R")v.X=-v.X;
                return inverse*v;
            });
        }
    }
    public ParasaurFeet(Skeleton3D skeleton)
    {
        rig=skeleton;
        legs=new[]{new Leg(rig,true,".L"),new Leg(rig,true,".R"),new Leg(rig,false,".L"),new Leg(rig,false,".R")};
    }

    public void Conform(System.Func<float,float,float,float> ground,float dt,bool reset,float down,float sprint)
    {
        var world=rig.GlobalTransform;
        Vector3 up=world.Basis.Transposed()*Vector3.Up;
        foreach(var leg in legs){
            if(down>=1 || !leg.Hind && sprint>=1){leg.Lift=0;continue;}
            var foot=rig.GetBoneGlobalPose(leg.End);
            float clearance=1, gap=1;
            foreach(var sample in leg.Sole){
                Vector3 p=foot*sample;
                clearance=Min(clearance,p.Y);
                Vector3 w=world*p;
                gap=Min(gap,w.Y-(ground?.Invoke(w.X,w.Z,world.Origin.Y)??0f));
            }
            // Fade corrections in flight. During a cross-fade the interpolated
            // pose can put the sole below zero, even on perfectly flat ground.
            float blend=(1-down)*(1-Mathf.SmoothStep(.035f,.20f,clearance));
            float want=System.Math.Clamp(Max(.002f,clearance)-gap,-.128f,.175f)*blend;
            float k=reset?1:1-Exp(-(gap<0?72:36)*dt);
            leg.Lift=Mathf.Lerp(leg.Lift,want,k);
            if(Abs(leg.Lift)>.0005f)Place(leg,up*leg.Lift);
        }
    }

    void Place(Leg leg,Vector3 offset)
    {
        var a=rig.GetBoneGlobalPose(leg.Upper);
        var b=rig.GetBoneGlobalPose(leg.Joint);
        var c=rig.GetBoneGlobalPose(leg.Lower);
        Vector3 u=b.Origin-a.Origin, v=c.Origin-b.Origin;
        Vector3 axis=c.Origin+offset-a.Origin;
        float l=u.Length(), r=v.Length();
        float distance=System.Math.Clamp(axis.Length(),Abs(l-r)+.002f,l+r-.001f);
        axis=axis.Normalized();
        Vector3 pole=u.Slide(axis);
        if(pole.LengthSquared()<.00001f)return;
        // Keep the articulation already chosen by the artist. Reaching an
        // extreme step may leave air under a toe, but cannot stretch a shin.
        float along=.5f*(distance+(l*l-r*r)/distance);
        Vector3 bend=axis*along+pole.Normalized()*Sqrt(Max(0,l*l-along*along));
        a.Basis=new Basis(new Quaternion(u.Normalized(),bend.Normalized()))*a.Basis;
        b.Basis=new Basis(new Quaternion(v.Normalized(),(axis*distance-bend).Normalized()))*b.Basis;
        b.Origin=a.Origin+bend;
        c.Origin=a.Origin+axis*distance;
        rig.SetBonePose(leg.Upper,rig.GetBoneGlobalPose(leg.Base).AffineInverse()*a);
        rig.SetBonePose(leg.Joint,a.AffineInverse()*b);
        rig.SetBonePose(leg.Lower,b.AffineInverse()*c);
    }
}
