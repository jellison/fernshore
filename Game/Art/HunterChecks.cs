using Godot;
using System;
using static System.MathF;

public partial class StrideCheck
{
    // Keep the attack tell, commitment and recovery on the same normalized
    // clock as Hunt. Run against the actual game skeleton and terrain fitting.
    void CheckHunter()
    {
        var body=new CharacterBody3D();
        AddChild(body);
        float slope=0;
        float Ground(float x,float z)=>slope*(Sin(2.8f*z)*.057f+.12f*z+.104f*x);
        var hunter=new RaptorVisual{Ground=Ground};
        body.AddChild(hunter);
        var rig=hunter.Rig;
        const float dt=1f/60;
        int head=rig.FindBone("Skull"),jaw=rig.FindBone("Jaw");
        int left=rig.FindBone("Foot.L"), right=rig.FindBone("Foot.R");
        Vector3 Joint(int j)=>rig.GlobalTransform*rig.GetBoneGlobalPose(j).Origin;
        float Eye()=>Joint(head).Y-body.Position.Y;
        float Gape()=>rig.GetBonePose(jaw).Basis.GetRotationQuaternion()
            .AngleTo(rig.GetBoneRest(jaw).Basis.GetRotationQuaternion());
        void Step(float speed,string state,float t)
        {
            var p=body.Position+Vector3.Forward*speed*dt;
            p.Y=Ground(p.X,p.Z);
            body.Position=p;
            hunter.Pose(dt,speed,state,t);
            for(int j=0;j<rig.GetBoneCount();j++)
                if(!rig.GetBonePose(j).IsFinite())throw new Exception("Invalid hunter pose at "+state);
        }
        void Require(bool ok,string message){if(!ok)throw new Exception("Utahraptor "+message);}
        // On level ground each knee and hock should track its own foot.
        // Allow a little outward motion as the sickle claw comes through.
        var legs=new[]{(left,rig.FindBone("Shin.L"),rig.FindBone("Hock.L")),
                       (right,rig.FindBone("Shin.R"),rig.FindBone("Hock.R"))};
        float spread=0,flare=0;
        foreach(float speed in new[]{0f,1.55f,3.6f,6.65f,10f}){
            for(int i=0;i<120;i++){
                Step(speed,"chase",0);
                spread=Max(spread,Abs(Joint(left).X-Joint(right).X));
                foreach(var (foot,knee,hock) in legs){
                    float x=Joint(foot).X;
                    flare=Max(flare,Max(Abs(Joint(knee).X-x),Abs(Joint(hock).X-x)));
                }
            }
        }
        Require(spread<.405f && flare<.095f,"wide stance or bowed legs during locomotion");
        GD.Print($"Utahraptor   widest foot placement {spread:F3} m, largest lateral knee or hock offset {flare:F3} m");
        for(int i=0;i<72;i++)Step(1.55f,"patrol",0);
        float warning=0,opened=0;
        for(int i=0;i<=135;i++){
            Step(0,"warning",i/135f);
            warning=Max(warning,Eye());opened=Max(opened,Gape());
        }
        Require(warning>1.9f&&opened>.42f,"missing warning");
        for(int i=0;i<88;i++)Step(6.65f,"chase",0);
        for(int i=0;i<=41;i++)Step(0,"windup",i/41f);
        float dip=Eye();
        Require(dip<1.39f,"did not lower the head during the attack tell");
        Step(0,"lunge",0);
        Require(Abs(Eye()-dip)<.003f,"pose discontinuity at takeoff");
        float air=0;
        for(int i=1;i<=19;i++){
            Step(13.5f,"lunge",i/19f);
            air=Max(air,Min(Joint(left).Y,Joint(right).Y)-body.Position.Y);
        }
        float touchdown=Eye();
        Step(0,"recover",0);
        Require(air>.31f&&Abs(Eye()-touchdown)<.003f,"missing flight or landing");
        for(int i=1;i<=93;i++)Step(0,"recover",i/93f);
        Require(Eye()>1.74f&&Gape()<.09f,"did not stand back up");
        float worst=0;
        foreach(float grade in new[]{1f,-1f}){
            slope=grade;
            for(int i=0;i<180;i++){
                Step(6.65f,"chase",0);
                if(i<35)continue;
                foreach(int id in new[]{left,right}){
                    var toe=rig.GetBoneGlobalPose(id);
                    var change=toe.Basis*rig.GetBoneGlobalRest(id).Basis.Inverse();
                    foreach(var offset in new Vector3[]{new(0,-.094f,.212f),new(0,-.094f,0),new(0,-.082f,.315f)}){
                        var pos=rig.GlobalTransform*(toe.Origin+change*offset);
                        worst=Max(worst,Ground(pos.X,pos.Z)-pos.Y);
                    }
                }
            }
        }
        Require(worst<.008f,"sole landmarks below rolling terrain");
        GD.Print($"Utahraptor   skull height {warning:F2} m in warning, {dip:F2} m in windup, both foot pivots clear {air:F2} m at leap apex. Maximum sole landmark penetration on rolling slopes {worst*1000:F2} mm");
        body.Free();
    }
}
