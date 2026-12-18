using Godot;
using System;
using static Godot.Mathf;

// The spine carries the two girdles. Foot contacts drive them independently.
// Surface correctives live in rest space and follow the appropriate bone,
// so a contracted muscle travels with the limb when the leg swings.
internal sealed partial class StrideSkin
{
    private ParasaurBack back;
    public ParasaurBack Anatomy => back;

    internal sealed class ParasaurBack
    {
        readonly StrideSkin rig;
        readonly int chest, ribs, lumbar, hip, nape, throat, belly, tailBase;
        readonly Node3D skull;
        readonly Transform3D skullInv;
        readonly int body,neck,baseTail;
        readonly Side left, right;
        readonly Vector3 center = new(0,1.65f,0);
        float inhalation, expansion, drop, headLift, breathClock;
        float breathVelocity, tissueVelocity;
        Transform3D chestOffset=Transform3D.Identity, hipOffset=Transform3D.Identity;

        int Bone(string name) => rig.Add(name,Transform3D.Identity);
        void Write(int id, Transform3D matrix) => rig.skeleton.SetBonePose(id,matrix);
        static Transform3D About(Vector3 pivot, Basis basis, Vector3 shift=default) =>
            new(basis,pivot-basis*pivot+shift);
        static Basis Resize(Vector3 scale) => Basis.Identity.Scaled(scale);
        static float Area(float x,float y,float w,float h)
        {
            float r=x*x/(w*w)+y*y/(h*h);
            return 1-SmoothStep(.02f,1,r);
        }

        sealed class Side
        {
            public readonly int upper, lower, shank, arm, elbow;
            public readonly int scapula, shoulder, glute, flexor, extensor, calf;
            public readonly int sign;
            public float hind,front,drive,step,arch;
            public Side(ParasaurBack r, string side,int direction)
            {
                var id=r.rig.ids;
                sign=direction;
                upper=id["Thigh"+side]; lower=id["Shin"+side]; shank=id["Hock"+side];
                arm=id["Shoulder"+side]; elbow=id["Elbow"+side];
                scapula=r.Bone("Scapula"+side); shoulder=r.Bone("Triceps"+side);
                glute=r.Bone("HipFan"+side); flexor=r.Bone("Flexor"+side);
                extensor=r.Bone("Extensor"+side); calf=r.Bone("Calf"+side);
            }
            // Muscle engagement starts before contact and the body still
            // carries momentum after the toes leave the ground. A circular
            // Gaussian has matching derivatives over the stride boundary.
            static float Pressure(float phase,float stance,float peak)
            {
                float width=Tau*Max(.071f,stance*.217f);
                return Exp((Cos(Tau*(phase-peak*stance))-1f)/(width*width));
            }
            public void Contact(float phase,float fore,float stance,float run,float moving)
            {
                float p=phase%1, f=fore%1;
                hind=Pressure(p,stance,.39f)*moving;
                drive=Pressure(p,stance,.77f)*moving;
                front=Pressure(f,stance,.42f)*moving*(1-run);
                step=Sin(Tau*(p-stance*.53f))*moving;
                arch=Sin(Tau*(f-stance*.5f))*moving;
            }
        }

        public ParasaurBack(StrideSkin source)
        {
            rig=source;
            body=source.ids["Body"]; neck=source.ids["Neck"]; baseTail=source.ids["Tail"];
            skull=(Node3D)rig.root.FindChild("Head",true,false);
            skullInv=(rig.root.GlobalTransform.AffineInverse()*skull.GlobalTransform).AffineInverse();
            chest=Bone("Thorax"); ribs=Bone("Ribs"); lumbar=Bone("Lumbar"); hip=Bone("Sacrum");
            nape=Bone("Atlas"); throat=Bone("Cervical"); belly=Bone("Abdomen");
            tailBase=Bone("TailBase");
            left=new Side(this,"L",-1); right=new Side(this,"R",1);
        }

        public Transform3D Hips(Transform3D trunk) => trunk * hipOffset;
        public Transform3D Shoulders(Transform3D trunk) => trunk * chestOffset;
        public Transform3D TailAnchor => hipOffset;
        public Transform3D NeckAnchor => chestOffset;

        public void Load(float dt,float cycle,float fore,float stance,float moving,float run,
                         float effort,float time,float settle)
        {
            float gait=moving*(1-settle);
            left.Contact(cycle,fore,stance,run,gait);
            right.Contact(cycle+.5f,fore+.5f,stance,run,gait);
            float hind=left.hind+right.hind, front=left.front+right.front;
            float torque=left.hind-right.hind, brace=left.front-right.front;
            float drive=left.drive+right.drive;
            float roll=left.step;
            // Pitch later at the shoulders than at the hips. Running on the
            // hind feet frees the chest from the forefoot's contact impulse.
            float rock=.035f*(drive-hind)+.018f*front;
            hipOffset=About(new(0,.055f,.49f),
                Basis.FromEuler(new(.020f*(hind-drive),-.061f*roll,.034f*torque-.027f*roll)),
                new(-.031f*torque,.016f*(drive-hind),0));
            chestOffset=About(new(0,.024f,-.68f),
                Basis.FromEuler(new(-.62f*rock,.073f*roll-.012f*left.arch,-.044f*brace+.025f*roll)),
                new(.026f*roll,-.026f*front+.022f*drive,.014f*(front-hind)));
            headLift=rock;
            // Respiration and belly inertia have separate time constants.
            // A heavily loaded stride draws the abdominal wall in. The release
            // trails the upward motion of the frame.
            breathClock+=dt*(1.78f+3.76f*effort);
            inhalation=Sin(breathClock+.25f*Sin(.74f*time));
            Spring(ref expansion,ref breathVelocity,.016f*inhalation*(1+.72f*effort)-.021f*front,17,dt);
            Spring(ref drop,ref tissueVelocity,-.043f*hind+.032f*drive+.023f*front,23,dt);
        }

        static void Spring(ref float x,ref float v,float target,float rate,float dt)
        {
            // Exact, damped update at fixed target. Also stable after a hitch.
            float a=rate*.63f,b=rate*.776595f,d=x-target;
            float e=Exp(-a*dt),c=Cos(b*dt),s=Sin(b*dt)/b;
            x=target+e*(d*c+(v+a*d)*s);
            v=e*(v*c-(rate*rate*d+a*v)*s);
        }

        // Smooth weights are evaluated once on the original geometry.
        // Adjacent rings get the same result regardless of GLB part.
        public void Paint(int part, Vector3 p,ref int a,ref int b,ref float mix,
                          out int c,out float wc,out int d,out float wd)
        {
            c=d=0; wc=wd=0;
            float x=Abs(p.X),y=p.Y,z=p.Z;
            var side=p.X<0?left:right;
            if (part==body || part==neck || part==baseTail && z<1.45f)
            {
                if (z< -1.52f) { a=nape; b=throat; mix=SmoothStep(-1.87f,-1.52f,z); }
                else if(z<-.76f) { a=throat; b=chest; mix=SmoothStep(-1.52f,-.76f,z); }
                else if(z<-.28f) { a=chest; b=ribs; mix=SmoothStep(-.76f,-.28f,z); }
                else if(z<.19f) { a=ribs; b=lumbar; mix=SmoothStep(-.28f,.19f,z); }
                else if(z<.61f) { a=lumbar; b=hip; mix=SmoothStep(.19f,.61f,z); }
                else if(z<1.13f) { a=hip; b=tailBase; mix=SmoothStep(.61f,1.13f,z); }
                else { a=tailBase; b=baseTail; mix=SmoothStep(1.13f,1.45f,z); }
                float sideMask=SmoothStep(.13f,.39f,x);
                if (z<-.12f)
                {
                    c=side.scapula; wc=.84f*Area(z+.78f+.32f*(1.8f-y),y-1.72f,.52f,.53f)*sideMask;
                }
                else
                {
                    c=side.glute; wc=.71f*Area(z-.56f,y-1.68f,.64f,.61f)*sideMask;
                }
                d=belly; wd=(1-wc)*.92f*Area(z+.01f,y-.97f,1.12f,.65f);
            }
            else if(part==side.upper || part==side.lower)
            {
                if(a==body) a=hip;
                if(b==body) b=hip;
                c=side.glute; wc=.79f*Area(z-.52f,y-1.78f,.54f,.48f);
                float line=z-(.39f+.43f*(y-1.46f));
                d=line>0?side.flexor:side.extensor;
                wd=(1-wc)*.95f*Area(Abs(line)-.18f,y-1.41f,.29f,.354f)*SmoothStep(0,.14f,Abs(line));
                if (y<1.064f)
                {
                    d=side.calf; wd=.9f*Area(z-.52f,y-.816f,.365f,.246f);
                }
            }
            else if(part==side.arm || part==side.elbow)
            {
                if(a==body) a=chest;
                if(b==body) b=chest;
                c=side.scapula; wc=.8f*Area(z+.824f,y-1.762f,.349f,.397f);
                d=side.shoulder; wd=(1-wc)*.9f*Area(z+.74f,y-1.323f,.264f,.375f);
            }
        }

        Transform3D Frame(ReadOnlySpan<Transform3D> pose,int id) => pose[id]*rig.joints[id].Rest.AffineInverse();
        public void Apply(ReadOnlySpan<Transform3D> pose)
        {
            var trunk=pose[body];
            var baseFrame=trunk.TranslatedLocal(-center);
            var rear=Hips(trunk).TranslatedLocal(-center);
            var front=Shoulders(trunk).TranslatedLocal(-center);
            Write(hip,rear); Write(chest,front);
            var cage=front.InterpolateWith(baseFrame,.66f);
            Write(ribs,cage*About(new(0,1.98f,-.28f),
                Resize(new(1+expansion*1.72f,1+expansion*.66f,1-.37f*expansion))));
            Write(lumbar,baseFrame.InterpolateWith(rear,.42f)*About(new(0,1.64f,.22f),
                new Basis(Vector3.Right,-.62f*headLift),new(0,-drop*.37f,0)));
            Write(belly,baseFrame*About(new(0,1.66f,.03f),
                Resize(new(1-.33f*expansion+.57f*drop,1,1)),new(0,drop-.56f*expansion,.42f*drop)));
            var head=rig.root.GlobalTransform.AffineInverse()*skull.GlobalTransform*skullInv;
            var cervical=Frame(pose,neck);
            Write(nape,head.InterpolateWith(cervical,.19f));
            var pivot=new Vector3(0,2.12f,-1.49f);
            var relative=(front.Basis.Transposed()*cervical.Basis).GetEuler();
            var curve=new Vector3(.074f*relative.Y,.086f*relative.X+.032f*inhalation+.43f*headLift,0);
            Write(throat,cervical*About(pivot,Basis.FromEuler(relative*.19f),curve));
            var tail=Frame(pose,baseTail);
            Write(tailBase,rear.InterpolateWith(tail,.67f));
            Drive(left,pose,front,rear);
            Drive(right,pose,front,rear);
        }

        void Drive(Side s,ReadOnlySpan<Transform3D> pose,Transform3D fore,Transform3D rear)
        {
            float sign=s.sign;
            var femur=Frame(pose,s.upper);
            var humerus=Frame(pose,s.arm);
            float extension=(rear.Basis.Transposed()*femur.Basis).GetEuler().X;
            float reach=(fore.Basis.Transposed()*humerus.Basis).GetEuler().X;
            var shoulder=rig.joints[s.arm].Rest.Origin;
            var excursion=fore.AffineInverse()*pose[s.arm].Origin-shoulder;
            // The flat blade travels along the ribcage rather than swinging
            // about the humerus. Its upper border lifts when the foot loads.
            var glide=new Vector3(sign*(.043f*s.front+.013f*Abs(reach)),
                .082f*s.front-.055f*reach,.51f*excursion.Z-.112f*reach);
            Write(s.scapula,fore*About(shoulder,new Basis(Vector3.Right,-.38f*reach),glide));
            Write(s.shoulder,humerus*About(new(.367f*sign,1.29f,-.736f),
                Resize(new(1+.21f*s.front,1-.085f*s.front,1+.125f*s.front))));
            // The fan attaches to the iliac crest. Protracting the leg draws
            // its lower edge forward. The outer extensors widen under load.
            var h=rig.joints[s.upper].Rest.Origin;
            Write(s.glute,rear*About(h,new Basis(Vector3.Right,.39f*extension),
                new(sign*(.052f*s.hind+.018f*s.drive),.052f*s.hind,-.081f*extension)));
            float flex=Clamp(.62f*extension+.48f*s.drive,-.33f,1f);
            float push=Clamp(.76f*s.hind+.56f*s.drive-.45f*extension,-.33f,1f);
            Write(s.flexor,Contract(femur,new(.441f*sign,1.45f,.566f),flex,sign));
            Write(s.extensor,Contract(femur,new(.441f*sign,1.45f,.184f),push,sign));
            Write(s.calf,Contract(Frame(pose,s.lower),new(.51f*sign,.811f,.519f),
                .93f*s.drive+.34f*s.hind-.19f*extension,sign));
        }
        static Transform3D Contract(Transform3D frame,Vector3 p,float force,float side)
        {
            // Approximate volume conservation as the muscle shortens.
            float width=1+.132f*force;
            return frame*About(p,Resize(new(width,1/(width*width),width)),
                new(side*.016f*force,.015f*force,0));
        }
    }
}
