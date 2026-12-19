using Godot;
using System;
using System.Collections.Generic;
using static System.MathF;

// Run the standalone scene headlessly. This exercises the actual pose
// drivers on a flat course, without loading a world or a player profile.
public partial class StrideCheck : Node3D
{
    const int Hz = 60;
    public override void _Ready()
    {
        try
        {
            GD.Print("Steady forward travel at 60 Hz. 1 s warmup, 4 s recorded per gait.");
            GD.Print("Ranges measure peak-to-peak vertical motion. Knee gap is the minimum vertical distance below the hip.");
            GD.Print("Rear sweep is the ankle's farthest point behind its hip. Contact uses the rest sole within 2 cm of the plane.");
            GD.Print("Drift is median horizontal travel per frame at the lowest heel or toe during successive contact samples.");
            foreach (var speed in new[]{4.7f,7.5f}) Measure(new WalkerVisual(),speed,"Pelvis","Boot",-.16f,.068f);
            foreach (var speed in new[]{5.7f,10f}) Measure(new ParasaurVisual(),speed,"Body","Heel",-.447f,.09f);
            foreach (var speed in new[]{2.0f,6.65f}) Measure(new RaptorVisual(),speed,"Body","Foot",-.31f,.035f);
            CheckBracken();
            GD.Print("PASS  Six forward gaits and both hind feet per gait.");
            GetTree().Quit();
        }
        catch(Exception ex)
        {
            GD.PrintErr("FAIL  "+ex);
            GetTree().Quit(1);
        }
    }

    // Exercise the mounted Blender skeleton, including reversing a sprint
    // during its lift. Positions below are relative to the actor so forward
    // travel cannot disguise a jump in the saddle socket.
    void CheckBracken()
    {
        var actor=new CharacterBody3D();
        var mount=new BrackenVisual();
        AddChild(actor);
        actor.AddChild(mount);
        mount.SetRider(true);
        var rig=mount.Rig;
        Node3D Find(string name)=>(Node3D)mount.FindChild(name,true,false);
        var saddle=Find("Saddle");
        var rider=Find("Traveler");
        var waist=Find("RiderSpine");
        var gear=Find("Panniers");
        void Require(bool ok,string message){if(!ok)throw new Exception("Bracken: "+message);}
        Require(rig.GetBoneCount()==28 && saddle.IsVisibleInTree() && rider.IsVisibleInTree(),
            "missing skeleton, saddle or rider");
        var grip=saddle.GlobalTransform.AffineInverse()*rider.GlobalTransform;
        var last=saddle.GlobalPosition-actor.Position;
        var lastWaist=waist.GlobalPosition-actor.Position;
        float peak=0,upper=0,twist=0,speed=0;
        float prior=0;
        int taps=0,mid=0,sign=0;
        const float dt=1f/Hz;
        int hand=rig.FindBone("Hand.L"),other=rig.FindBone("Hand.R");
        float height(int bone)=>(rig.GlobalTransform*rig.GetBoneGlobalPose(bone)).Origin.Y-actor.Position.Y;
        void Ride(float target,int ticks){
            for(int i=0;i<ticks;i++){
                speed=Mathf.MoveToward(speed,target,27*dt);
                actor.Position+=Vector3.Forward*speed*dt;
                mount.Animate(dt,speed);
                var seat=saddle.GlobalPosition-actor.Position;
                var spine=waist.GlobalPosition-actor.Position;
                peak=Max(peak,seat.DistanceTo(last));
                upper=Max(upper,spine.DistanceTo(lastWaist));
                twist=Max(twist,Abs(mount.SprintBlend-prior));
                if(mount.SprintBlend>.02f&&mount.SprintBlend<.98f)mid++;
                if(mount.Footfall)taps++;
                last=seat;lastWaist=spine;prior=mount.SprintBlend;
                Require((saddle.GlobalTransform.AffineInverse()*rider.GlobalTransform).Origin.DistanceTo(grip.Origin)<.001f,
                    "rider separated from saddle");
                Require(seat.IsFinite() && spine.IsFinite() && seat.Y>1.95f && seat.Y<2.97f,"invalid seat path");
                for(int j=0;j<rig.GetBoneCount();j++)
                    Require(rig.GetBonePose(j).IsFinite(),"invalid skeletal pose");
                if(target==10 && i>54)Require(Min(height(hand),height(other))>.38f,
                    "sprint forelimbs never tucked");
                if(target<=5.7f && i>60 && Min(height(hand),height(other))<.19f)sign++;
            }
        }
        Ride(0,45); Ride(1.3f,135);
        Require(mount.TrotBlend==0 && taps>=2,"missing walk cycle");
        Ride(5.7f,90);
        Require(mount.TrotBlend>.99f && mount.SprintBlend<.01f && sign>8,"missing four-legged trot");
        Ride(10,100);
        Require(mount.SprintBlend>.99f && mid>=13,"missing transition into sprint");
        Ride(5.7f,70);
        Require(mount.SprintBlend<.01f && mid>=26,"missing transition out of sprint");
        Ride(10,15); Ride(5.7f,10); Ride(10,24); Ride(0,70);
        GD.Print($"Bracken · 60 Hz · peak seat step {peak*1000:0.0} mm, waist {upper*1000:0.0} mm, peak sprint weight change {twist:0.000}, {mid} partial poses, {taps} hind contacts");
        Require(peak<.095f && upper<.112f && twist<.08f,"abrupt seat or gait blend");
        mount.SetRider(false);
        mount.SetGear("harness",24);
        Require(!saddle.Visible && !rider.Visible && !waist.Visible && gear.Visible,"gear or dismount");
        mount.SetGear(null,0);
        Require(!gear.Visible,"cargo remained on animal without gear");
        foreach(var stage in new[]{"critical","stable","wounded","well","dead"}){
            for(int i=0;i<95;i++)mount.Animate(dt,0,stage);
            Require(Find("Wound").IsVisibleInTree()==(stage=="critical"),"wound state "+stage);
            Require(Find("Dressing").IsVisibleInTree()==(stage is "stable" or "wounded"),"wrap state "+stage);
            Require(rig.IsVisibleInTree()==(stage!="dead"),"visibility in "+stage);
        }
        actor.Free();
        GD.Print("PASS  Bracken walk, trot, lift, sprint, return, reversal, rider, gear and recovery");
    }

    sealed class Foot
    {
        public readonly Node3D Shoe, Hip, Knee;
        readonly Vector3 toe, heel;
        Vector3 lastToe, lastHeel;
        bool planted;
        public int Contact, Landings;
        public float Highest, Lowest;
        public readonly List<float> Drift = new();

        public Foot(Node3D model,string side,string foot,float front,float rear)
        {
            Node3D Find(string name) => (Node3D)model.FindChild(name+side,true,false);
            Shoe=Find(foot);
            Hip=Find("Thigh");
            Knee=Find("Shin");
            toe=new(0,-Shoe.GlobalPosition.Y,front);
            heel=new(0,-Shoe.GlobalPosition.Y,rear);
        }

        public void Read()
        {
            Vector3 a=Shoe.ToGlobal(toe), b=Shoe.ToGlobal(heel);
            float h=Min(a.Y,b.Y);
            Highest=Max(Highest,h);
            Lowest=Min(Lowest,h);
            bool near=Abs(h)<.02f;
            if (near)
            {
                Contact++;
                if (!planted) Landings++;
                else
                {
                    Vector3 d=a.Y<b.Y?a-lastToe:b-lastHeel;
                    Drift.Add(new Vector2(d.X,d.Z).Length());
                }
            }
            planted=near;
            lastToe=a;
            lastHeel=b;
        }
    }

    // Sample the rendered skin's actual four-weight vertices. A rigid
    // movement of the entire actor cannot change the measured distances.
    sealed class SurfaceCheck
    {
        readonly Skeleton3D rig;
        readonly Skin skin;
        readonly int[] ids;
        readonly float[] weights;
        readonly Vector3[] points;
        readonly int shoulder,haunch,flank,opposite;
        float shortest=float.MaxValue, longest, narrow=float.MaxValue, wide;
        public SurfaceCheck(Skeleton3D skeleton,MeshInstance3D mesh)
        {
            rig=skeleton;
            skin=mesh.Skin;
            using var a=mesh.Mesh.SurfaceGetArrays(0);
            ids=a[(int)Mesh.ArrayType.Bones].AsInt32Array();
            weights=a[(int)Mesh.ArrayType.Weights].AsFloat32Array();
            points=a[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            shoulder=Point("ScapulaL");
            haunch=Point("HipFanL");
            flank=Point("Ribs",-1);
            opposite=Point("Ribs",1);
            foreach(string name in new[]{"Cervical","Thorax","Lumbar","Sacrum","Abdomen",
                    "FlexorR","ExtensorR","CalfL","TricepsL","ScapulaR","HipFanR"})
                Point(name);
        }
        int Point(string name, int side=0)
        {
            int id=rig.FindBone(name),sample=-1;
            float strongest=.1f;
            for(int j=0;j<ids.Length;j++)
            {
                if(ids[j]!=id || weights[j]<=strongest || side*points[j/4].X<.0f) continue;
                if(side!=0 && Abs(points[j/4].X)<.43f) continue;
                strongest=weights[j];sample=j/4;
            }
            return sample<0?throw new Exception("Missing skin influence "+name):sample;
        }
        Vector3 Pose(int v)
        {
            var result=Vector3.Zero;
            for(int j=4*v;j<4*v+4;j++)
            {
                int id=ids[j];
                result+=weights[j]*(rig.GetBonePose(id)*(skin.GetBindPose(id)*points[v]));
            }
            if(!result.IsFinite()) throw new Exception("Non-finite skin sample");
            return result;
        }
        public void Read()
        {
            float span=Pose(shoulder).DistanceTo(Pose(haunch));
            float width=Pose(flank).DistanceTo(Pose(opposite));
            shortest=Min(shortest,span); longest=Max(longest,span);
            narrow=Min(narrow,width); wide=Max(wide,width);
        }
        public void Check()
        {
            GD.Print($"  Skin   shoulder-to-haunch span change {100*(longest-shortest):0.0} cm   rib width change {100*(wide-narrow):0.0} cm");
            if(longest-shortest<.025f || wide-narrow<.006f)
                throw new Exception("Trunk moving as a rigid unit");
        }
    }

    void Measure(Node3D model,float speed,string body,string foot,float front,float rear)
    {
        var mover=new CharacterBody3D();
        AddChild(mover);
        mover.AddChild(model);
        if (model is ParasaurVisual ride) ride.SetRider(true);
        var rig = (Skeleton3D)model.FindChild("Skeleton",true,false);
        var skin = rig.GetNode<MeshInstance3D>("Skin");
        if (skin.Skin.GetBindCount()!=rig.GetBoneCount() || rig.GetBoneCount()<20)
            throw new Exception("Missing skin bindings");
        using (var data=skin.Mesh.SurfaceGetArrays(0))
        {
            var weights=data[(int)Mesh.ArrayType.Weights].AsFloat32Array();
            int blended=0;
            for (int v=0;v<weights.Length;v+=4)
            {
                if (Abs(weights[v]+weights[v+1]+weights[v+2]+weights[v+3]-1)>.001f) throw new Exception("Invalid joint weights");
                if (weights[v]>.05f && weights[v+1]>.05f) blended++;
            }
            if (blended<100) throw new Exception("No flexible joints");
        }
        var surface=model is ParasaurVisual?new SurfaceCheck(rig,skin):null;
        var trunk=(Node3D)model.FindChild(body,true,false);
        var head=(Node3D)model.FindChild("Head",true,false);
        var feet=new[]{new Foot(model,"L",foot,front,rear),new Foot(model,"R",foot,front,rear)};
        float low=10,high=0,eyeLow=10,eyeHigh=0,kneeGap=10,kneeY=0,back=0;
        const float dt=1f/Hz;
        const int samples=Hz*4;
        for(int i=-Hz;i<samples;i++)
        {
            mover.Position=Vector3.Forward*((i+Hz+1)*speed*dt);
            switch(model)
            {
                case WalkerVisual walk: walk.Animate(dt,speed); break;
                case ParasaurVisual mount: mount.Animate(dt,speed); break;
                case RaptorVisual predator: predator.Pose(dt,speed,"chase",0); break;
            }
            if(i<0) continue;
            surface?.Read();
            low=Min(low,trunk.GlobalPosition.Y);
            high=Max(high,trunk.GlobalPosition.Y);
            eyeLow=Min(eyeLow,head.GlobalPosition.Y);
            eyeHigh=Max(eyeHigh,head.GlobalPosition.Y);
            foreach(var f in feet)
            {
                f.Read();
                kneeGap=Min(kneeGap,f.Hip.GlobalPosition.Y-f.Knee.GlobalPosition.Y);
                kneeY=Max(kneeY,f.Knee.GlobalPosition.Y);
                back=Max(back,f.Shoe.GlobalPosition.Z-f.Hip.GlobalPosition.Z);
                if(!f.Shoe.GlobalTransform.IsFinite() || !head.GlobalTransform.IsFinite() || !trunk.GlobalTransform.IsFinite())
                    throw new Exception("Non-finite pose");
            }
        }

        string gait=$"{model.GetType().Name} {speed:0.00} m/s";
        GD.Print($"{gait}   body range {(high-low)*100:0.0} cm   head range {(eyeHigh-eyeLow)*100:0.0} cm   peak knee {100*kneeY:0.0} cm   knee gap {100*kneeGap:0.0} cm   rear sweep {100*back:0.0} cm");
        // Guard against the high-knee recovery and vertical oscillation
        // that made the old running poses read like marching.
        if (high-low>.095f || eyeHigh-eyeLow>.13f || kneeGap < (model is WalkerVisual ? .20f : .12f))
            throw new Exception($"{gait} exceeded the vertical pose envelope.");
        if (model is WalkerVisual && speed>=7 && back<.51f)
            throw new Exception("Shortened heel recovery at a sprint.");
        foreach(var f in feet)
        {
            f.Drift.Sort();
            float drift=f.Drift.Count==0?float.NaN:f.Drift[f.Drift.Count/2];
            GD.Print($"  {f.Shoe.Name}   landings {f.Landings}   contact {100f*f.Contact/samples:0}%   drift {1000*drift:0.0} mm   sole {100*f.Lowest:0.0} to {100*f.Highest:0.0} cm");
            if (f.Landings<2 || f.Contact<samples*.08f || f.Highest<.04f || f.Lowest<-.05f || !float.IsFinite(drift) || drift>.025f)
                throw new Exception($"{gait} {f.Shoe.Name} failed support or swing check.");
        }
        surface?.Check();
        mover.Free();
    }
}
