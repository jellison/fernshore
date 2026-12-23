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
            GD.Print("Three seconds per gait at 60 Hz after warmup. Ranges sample skinned sole heights. Contact samples are within 22 mm of level ground. Drift is median horizontal travel per contact frame.");
            foreach(float speed in new[]{1.3f,5.7f,10f})Measure(new BrackenVisual(),speed);
            CheckHerd();
            CheckHunter();
            foreach(float speed in new[]{1.55f,3.6f,6.65f,10f})Measure(new RaptorVisual(),speed);
            foreach(float speed in new[]{1.35f,4.7f,7.5f})Measure(new WalkerVisual(),speed);
            TravelerChecks.Run(this);
            CheckBracken();
            GD.Print("PASS  Ten gaits, herd postures and mounted transitions");
            Expedition.Quit(GetTree());
        }
        catch(Exception ex)
        {
            GD.PrintErr("FAIL  "+ex);
            Expedition.Quit(GetTree(),1);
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
        var waist=((MountedTraveler)rider).Rig;
        int spineId=waist.FindBone("Chest");
        // The last section of Reedcrest's crest is rigid on Skull.
        // Measure clearance to the hood, including the rider's sprint lean.
        int skull=rig.FindBone("Skull"), hood=waist.FindBone("Head");
        var skullRest=rig.GetBoneGlobalRest(skull).AffineInverse();
        var hoodRest=waist.GetBoneGlobalRest(hood).AffineInverse();
        float closest=float.PositiveInfinity;
        float Gap(){
            var head=waist.GlobalTransform*waist.GetBoneGlobalPose(hood)*hoodRest;
            var face=head*new Vector3(0,1.605f,0);
            var crest=rig.GlobalTransform*rig.GetBoneGlobalPose(skull)*skullRest;
            var tip=crest*new Vector3(0,3.823f,.756f);
            var basePoint=crest*new Vector3(0,3.53f,1.87f);
            return face.DistanceTo(Geometry3D.GetClosestPointToSegment(face,tip,basePoint));
        }
        Vector3 Chest()=>(waist.GlobalTransform*waist.GetBoneGlobalPose(spineId)).Origin-actor.Position;
        var gear=Find("Panniers");
        void Require(bool ok,string message){if(!ok)throw new Exception("Bracken: "+message);}
        Require(rig.GetBoneCount()==28 && saddle.IsVisibleInTree() && rider.IsVisibleInTree(),
            "missing skeleton, saddle or rider");
        var grip=saddle.GlobalTransform.AffineInverse()*rider.GlobalTransform;
        var last=saddle.GlobalPosition-actor.Position;
        var lastWaist=Chest();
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
                closest=Min(closest,Gap());

                var seat=saddle.GlobalPosition-actor.Position;
                var spine=Chest();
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
        Require(closest>.45f,"crest entered the rider clearance zone");
        GD.Print($"PASS  Mounted hood to crest centerline at least {closest*1000:0} mm through gait changes");
        GD.Print($"Bracken · 60 Hz · peak seat step {peak*1000:0.0} mm, waist {upper*1000:0.0} mm, peak sprint weight change {twist:0.000}, {mid} partial poses, {taps} hind contacts");
        Require(peak<.095f && upper<.112f && twist<.08f,"abrupt seat or gait blend");
        mount.SetRider(false);
        var timber=(MeshInstance3D)Find("Timber");
        var cloth=(MeshInstance3D)Find("Mantle");
        Require(cloth.Skin!=null && cloth.Skin.GetBindCount()==rig.GetBoneCount(),"missing mantle weights");
        var loads=new HashSet<Mesh>();
        foreach(string kind in new[]{"saddle","harness"})
        {
            mount.SetGear(kind,0);
            Require(!timber.Visible && timber.Mesh==null,"empty pack still displays a load");
            foreach(int n in new[]{12,13})
            {
                mount.SetGear(kind,n);
                Require(timber.Visible && loads.Add(timber.Mesh),"incorrect load variant");
                Require(saddle.Visible==(kind=="saddle") && Find("PackFrame").Visible==(kind=="harness"),
                    "saddle and pack frame state");
                if(kind=="saddle")Require(timber.Mesh.GetAabb().Position.Z>0,"load in front of saddle");
            }
        }
        GD.Print("PASS  Fitted cloth, separate saddle and pack load meshes at 0, 12 and 13 timber");
        mount.SetGear("harness",24);
        Require(!saddle.Visible && !rider.Visible && !waist.IsVisibleInTree() && gear.Visible,"gear or dismount");
        mount.SetGear(null,0);
        Require(!gear.Visible && !cloth.Visible && !timber.Visible,"cargo remained on animal without gear");
        foreach(var stage in new[]{"critical","stable","wounded","well","dead"}){
            for(int i=0;i<95;i++)mount.Animate(dt,0,stage);
            Require(Find("Wound").IsVisibleInTree()==(stage=="critical"),"wound state "+stage);
            Require(Find("Dressing").IsVisibleInTree()==(stage is "stable" or "wounded"),"wrap state "+stage);
            Require(rig.IsVisibleInTree()==(stage!="dead"),"visibility in "+stage);
        }
        foreach(string name in new[]{"Wound","Dressing"}){
            var wrap=(MeshInstance3D)Find(name);
            Require(wrap.GetParent()==rig && wrap.Skin?.GetBindCount()==rig.GetBoneCount(),
                name+" must deform with the existing Parasaur skeleton");
        }
        foreach(bool loose in new[]{true,false}){
            var drop=new RecoveryArt{Loose=loose};
            actor.AddChild(drop);
            var first=drop.GetChild<MeshInstance3D>(0);
            var second=RecoveryArt.Part(loose?"Pouch":"TrailMarker");
            Require(first.Mesh==second.Mesh && first.Skin==null && first.Mesh.GetSurfaceCount()==1,
                "cache meshes must be shared, rigid and single-surface");
            second.Free();
        }
        GD.Print("PASS  Shared recovery props and fitted first aid on the Parasaur rig");
        actor.Free();
        GD.Print("PASS  Bracken walk, trot, lift, sprint, return, reversal, rider, gear and recovery");
    }

    // Inspect the same four-weight sole vertices that the renderer uses.
    // At toe roll, track the displacement of a single material point over a
    // frame, even when the lowest point changes on the following frame.
    sealed class Feet
    {
        public readonly List<Support> samples=new();
        public readonly Transform3D[] bones;
        public sealed record Support(Vector3 P,int[] Joint,float[] W);
        readonly Skeleton3D rig;
        readonly int foot;
        public float highest=-10,lowest=10;
        public int contacts;
        public readonly List<float> drift=new();
        bool lastTouch;
        Transform3D[] last;

        public Feet(Node3D art,Skeleton3D skel,string side,bool front)
        {
            rig=skel;
            foot=skel.FindBone((front?"Hand":"Foot")+side);
            int toe=skel.FindBone("Toe"+side);
            bones=new Transform3D[rig.GetBoneCount()];
            last=new Transform3D[bones.Length];
            int blended=0;
            foreach(MeshInstance3D part in art.FindChildren("*","MeshInstance3D",true,false))
            {
                var skin=part.Skin;
                if(skin==null || part.GetNodeOrNull<Skeleton3D>(part.Skeleton)!=rig)continue;
                var index=new int[skin.GetBindCount()];
                for(int i=0;i<index.Length;i++)
                {
                    index[i]=skin.GetBindBone(i);
                    if(index[i]<0)index[i]=rig.FindBone(skin.GetBindName(i));
                }
                for(int m=0;m<part.Mesh.GetSurfaceCount();m++)
                {
                    using var data=part.Mesh.SurfaceGetArrays(m);
                    var p=data[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                    var ids=data[(int)Mesh.ArrayType.Bones].AsInt32Array();
                    var weights=data[(int)Mesh.ArrayType.Weights].AsFloat32Array();
                    if(p.Length==0||weights.Length!=4*p.Length)throw new Exception("Expected four skin weights");
                    for(int i=0;i<p.Length;i++)
                    {
                        int j=4*i, significant=0;
                        float sum=0,sole=0;
                        for(int k=j;k<j+4;k++)
                        {
                            int ix=index[ids[k]];
                            if(weights[k]>.05f)significant++;
                            if(ix==foot||ix==toe)sole+=weights[k];
                            sum+=weights[k];
                        }
                        if(Abs(sum-1)>.002f)throw new Exception("Bad weights on "+part.Name);
                        if(significant>1)blended++;
                        if(sole<.45f || p[i].Y>.14f)continue;
                        int[] joints=new int[4];
                        for(int k=0;k<4;k++)joints[k]=index[ids[j+k]];
                        samples.Add(new Support(p[i],joints,weights[j..(j+4)]));
                    }
                }
            }
            if(blended<100 || samples.Count<8)throw new Exception($"Missing skin on {art.GetType().Name}, {side} vertices {samples.Count}, blends {blended}");
        }

        static Vector3 At(Support s,Transform3D[] pose)
        {
            Vector3 p=Vector3.Zero;
            for(int k=0;k<4;k++)if(s.W[k]>0)p+=s.W[k]*(pose[s.Joint[k]]*s.P);
            return p;
        }
        public void Read()
        {
            var world=rig.GlobalTransform;
            for(int j=0;j<bones.Length;j++)
                bones[j]=world*rig.GetBoneGlobalPose(j)*rig.GetBoneGlobalRest(j).AffineInverse();
            Vector3 low=new(0,100,0);
            Support point=null;
            foreach(var sample in samples){
                var p=At(sample,bones);
                if(p.Y<low.Y){low=p;point=sample;}
            }
            if(point==null||!low.IsFinite())throw new Exception("Non-finite skin");
            highest=Max(highest,low.Y);
            lowest=Min(lowest,low.Y);
            bool touch=Abs(low.Y)<.022f;
            if(touch){
                contacts++;
                if(lastTouch)drift.Add(Expedition.Flat(low-At(point,last)).Length()*1000);
            }
            lastTouch=touch;
            Array.Copy(bones,last,bones.Length);
        }
        public string Report(){
            drift.Sort();
            float median=drift.Count==0?float.PositiveInfinity:drift[drift.Count/2];
            return $"{lowest*1000:0.0}..{highest*1000:0.0} mm, {contacts} contacts, {median:0.0} mm drift";
        }
    }

    void Measure(Node3D model,float speed)
    {
        var mover=new CharacterBody3D();
        AddChild(mover);
        mover.AddChild(model);
        if(model is BrackenVisual para)para.SetGear(null,0);
        var rig=model switch {WalkerVisual h=>h.Rig, BrackenVisual b=>b.Rig, RaptorVisual r=>r.Rig,_=>null};
        var feet=new List<Feet>();
        foreach(string side in new[]{".L",".R"})feet.Add(new Feet(model,rig,side,false));
        if(model is BrackenVisual && speed<6)
            foreach(string side in new[]{".L",".R"})feet.Add(new Feet(model,rig,side,true));
        int hip=rig.FindBone("Pelvis");
        float low=10,high=0;
        const float dt=1f/Hz;
        for(int i=-Hz;i<Hz*3;i++)
        {
            mover.Position=Vector3.Forward*((i+Hz+1)*speed*dt);
            switch(model)
            {
                case WalkerVisual walk: walk.Animate(dt,speed); break;
                case BrackenVisual mount: mount.Animate(dt,speed); break;
                case RaptorVisual predator: predator.Pose(dt,speed,"chase",0); break;
            }
            if(i<0)continue;
            float y=rig.GetBoneGlobalPose(hip).Origin.Y;
            low=Min(low,y);high=Max(high,y);
            foreach(var f in feet)f.Read();
        }
        GD.Print($"{model.GetType().Name} at {speed} m/s, {rig.GetBoneCount()} bones, vertical pelvis range {(high-low)*1000:0.0} mm");
        for(int i=0;i<feet.Count;i++){
            var f=feet[i];
            GD.Print($"  {(i<2?"hind ":"fore ")}{(i%2==0?"L":"R")}   "+f.Report());
            if(f.contacts<8 || f.highest<.025f || f.lowest<-.008f || f.drift.Count<5 || f.drift[f.drift.Count/2]>5)
                throw new Exception("Foot support outside tolerance");
        }
        if(high-low<.01f||high-low>.175f)throw new Exception("Pelvis outside expected travel");
        mover.Free();
    }

    void CheckHerd()
    {
        for(int n=0;n<4;n++){
            var actor=new CharacterBody3D();
            AddChild(actor);
            var animal=new BrackenVisual();
            actor.AddChild(animal);
            animal.SetWild(n);
            var rig=animal.Rig;
            int skull=rig.FindBone("Skull");
            float Pose(string mood){
                animal.Posture(mood);
                for(int i=0;i<120;i++)animal.Animate(1.0/Hz,0);
                return rig.GetBoneGlobalPose(skull).Origin.Y;
            }
            float graze=Pose("graze"),watch=Pose("alert"),offer=Pose("approach"),rest=Pose("resting"),stand=Pose("wait");
            GD.Print($"{CoastKit.Names[n]}   skull height in metres   graze {graze:F2}   alert {watch:F2}   offer {offer:F2}   resting {rest:F2}   wait {stand:F2}");
            if(!(graze<offer && offer<stand && stand<watch && rest<stand-.55f))throw new Exception("Missing posture");
            actor.Free();
        }
    }
}
