using Godot;
using System;

/// <summary>Additional actions used by StrideCheck, on the same imported rig as regular play.</summary>
internal static class TravelerChecks
{
    private const float Step=1f/60;
    private static void Require(bool ok,string detail)
    {
        if(!ok)throw new InvalidOperationException("Traveler: "+detail);
    }

    private static Vector3 Grip(Skeleton3D rig,int sign)
    {
        int hand=rig.FindBone(sign>0?"Hand.L":"Hand.R");
        var skin=rig.GlobalTransform*rig.GetBoneGlobalPose(hand)*rig.GetBoneGlobalRest(hand).AffineInverse();
        return skin*new Vector3(sign*.318f,.800f,.058f);
    }

    internal static void Run(Node3D scene)
    {
        var body=new CharacterBody3D();
        scene.AddChild(body);
        try
        {
            var walker=new WalkerVisual();
            body.AddChild(walker);
            var rig=walker.Rig;
            Vector3 Pivot(string joint) =>
                (rig.GlobalTransform*rig.GetBoneGlobalPose(rig.FindBone(joint))).Origin-body.GlobalPosition;
            void Tick(Vector3 velocity,bool air=false,bool dodge=false)
            {
                body.Position+=velocity*Step;
                walker.Animate(Step,velocity.Length(),air,dodge);
                for(int j=0;j<rig.GetBoneCount();j++)
                    Require(rig.GetBonePose(j).IsFinite(),"nonfinite pose at "+rig.GetBoneName(j));
            }

            float maxGap=0;
            void Armed(Vector3 direction,bool aiming,float pitch)
            {
                walker.HoldPipe(true,aiming,0,pitch);
                int contacts=0;
                var sight=Vector3.Forward.Rotated(Vector3.Right,pitch);
                for(int i=0;i<105;i++)
                {
                    Tick(direction*4.7f);
                    if(i<35)continue;
                    if(walker.Footfall)contacts++;
                    var tube=(MeshInstance3D)walker.FindChild("ReedPipe",true,false);
                    Require(tube!=null && tube.IsVisibleInTree(),"equipped pipe disappeared");
                    if(aiming)Require(-tube.GlobalBasis.Z.Normalized().Dot(sight)>.998f,
                        "pipe no longer points along the sight line");
                    float left=Grip(rig,1).DistanceTo(tube.ToGlobal(Vector3.Forward*.399f));
                    float right=Grip(rig,-1).DistanceTo(tube.ToGlobal(Vector3.Forward*.145f));
                    maxGap=Mathf.Max(maxGap,Mathf.Max(left,right));
                }
                Require(direction==Vector3.Zero ? contacts==0 : contacts>=2,
                    "unexpected footfalls while holding the pipe");
            }
            Armed(Vector3.Zero,false,0);
            Armed(Vector3.Forward,true,0);
            Armed(Vector3.Right,true,-.68f);
            Armed(Vector3.Back,true,.39f);
            Armed(Vector3.Left,true,.17f);
            Require(maxGap<.012f,"pipe separated from hands");
            walker.HoldPipe(false,false,0);
            for(int i=0;i<40;i++)Tick(Vector3.Zero);
            Require(!((Node3D)walker.FindChild("ReedPipe",true,false)).Visible,"holstered pipe remained visible");
            foreach(string key in new[]{"hammer","hoe","bloom"})
            {
                for(int i=0;i<55;i++)
                {
                    walker.Carry(key,Mathf.Sin(i*Mathf.Pi/54));
                    Tick(Vector3.Forward*4.7f);
                    if(i<8)continue;
                    var item=(MeshInstance3D)walker.FindChild("Carried",true,false);
                    Require(item.IsVisibleInTree() && item.Mesh==FieldKit.Shape(key),key+" did not equip");
                    Require(item.GlobalPosition.DistanceTo(Grip(rig,-1))<.002f,key+" separated from palm");
                }
            }
            walker.Carry(null,0);
            for(int i=0;i<16;i++)Tick(Vector3.Zero);
            Require(!((Node3D)walker.FindChild("Carried",true,false)).Visible,"stowed tool remained visible");
            GD.Print("PASS  Three hand items stayed within 2 mm of the palm during running and use");
            Vector3 top=default;
            for(int i=0;i<=60;i++){
                walker.HoldAxe(true,i/60f);
                Tick(Vector3.Zero);
                var axe=walker.FindChild("FlintAxe",true,false) as MeshInstance3D;
                Require(axe!=null&&axe.IsVisibleInTree(),"missing axe");
                Require(Grip(rig,-1).DistanceTo(axe.GlobalPosition)<.012f,"axe left the palm");
                var blade=axe.ToGlobal(new Vector3(-.14f,0,-.25f));
                if(i==17)top=blade;
                if(i==30)Require(top.Y-blade.Y>.32f&&top.Z-blade.Z>.42f,"axe did not swing down and forward");
            }
            walker.HoldAxe(false,1);Tick(Vector3.Zero);
            Require(!((Node3D)walker.FindChild("FlintAxe",true,false)).Visible,"stowed axe remained visible");
            GD.Print("PASS  Third-person axe swings down and forward with a stable grip");
            for(int i=0;i<=60;i++){
                walker.HoldSpear(true,i/60f);
                Tick(Vector3.Zero);
                var spear=walker.FindChild("FlintSpear",true,false) as MeshInstance3D;
                Require(spear!=null&&spear.IsVisibleInTree(),"missing spear");
                Require(Grip(rig,-1).DistanceTo(spear.GlobalPosition)<.012f,"spear left the palm");
                var tip=spear.ToGlobal(new Vector3(0,0,-1.38f));
                if(i==11)top=tip;
                if(i==24)Require(top.Z-tip.Z>.55f,"spear did not thrust forward");
            }
            walker.HoldSpear(false,1);Tick(Vector3.Zero);
            Require(!((Node3D)walker.FindChild("FlintSpear",true,false)).Visible,"stowed spear remained visible");
            GD.Print("PASS  Third-person spear stays in the palm through the jab");
            for(int i=0;i<12;i++)Tick(Vector3.Left*10,dodge:true);
            Require(Pivot("Pelvis").Y<.867f,"dodge never lowered the hips");
            for(int i=0;i<40;i++)Tick(Vector3.Forward*4.7f);
            for(int i=0;i<25;i++)
            {
                Tick(Vector3.Forward*4.7f,air:true);
                Require(!walker.Footfall,"played a step in the air");
                if(i>10)Require(Mathf.Min(Pivot("Foot.L").Y,Pivot("Foot.R").Y)>.16f,
                    "feet still running while airborne");
            }
            int steps=0;
            for(int i=0;i<90;i++)
            {
                Tick(Vector3.Forward*4.7f);
                if(walker.Footfall)steps++;
            }
            Require(steps>=3,"missing contacts after landing");
            GD.Print($"PASS  Traveler strafe, reverse, dodge, jump, landing and reed pipe · peak settled grip offset {maxGap*1000:0.0} mm");
        }
        finally {body.Free();}
    }
}
