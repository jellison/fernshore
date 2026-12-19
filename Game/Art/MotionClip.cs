using Godot;
using System;

/// <summary>
/// Samples a Blender action once, in parent-bone space. Playback is indexed
/// by stride phase or (for a single strike) normalized action time. Nothing
/// in this cache refers to a live pawn or changes with the render frame.
/// </summary>
internal sealed class MotionClip
{
    readonly Transform3D[,] poses;
    readonly int frames;
    readonly bool loop;

    public MotionClip(AnimationPlayer player, Skeleton3D skeleton, string name, bool loop=true)
    {
        this.loop=loop;
        var animation=player.GetAnimation(name) ?? throw new InvalidOperationException("Missing action "+name);
        frames=Math.Max(1,Mathf.RoundToInt(animation.Length*60));
        int joints=skeleton.GetBoneCount();
        poses=new Transform3D[frames+1,joints];
        // The importer removes constant rest tracks. Without a reset between
        // actions, a hand rotated by a previous clip can leak into this one.
        player.Stop();
        skeleton.ResetBonePoses();
        player.Play(name);
        int end=loop?frames-1:frames;
        for(int i=0;i<=end;i++)
        {
            player.Seek(i*animation.Length/frames,true);
            for(int j=0;j<joints;j++)poses[i,j]=skeleton.GetBonePose(j);
        }
        if(loop)for(int j=0;j<joints;j++)poses[frames,j]=poses[0,j];
    }

    public Transform3D Sample(int joint,float cycle)
    {
        float t=(loop?cycle-MathF.Floor(cycle):Math.Clamp(cycle,0,1))*frames;
        int i=Math.Min((int)t,frames-1);
        return poses[i,joint].InterpolateWith(poses[i+1,joint],t-i);
    }
}
