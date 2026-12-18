using Godot;
using System;
using System.Collections.Generic;
using static Godot.Mathf;
using Slot = Godot.Mesh.ArrayType;

/// <summary>
/// The procedural poses supply joint transforms. Bind the original painted
/// surfaces into a single deforming mesh per animal, once per species.
/// Clothing, eyes, equipment, the jaw and the rider retain their own nodes.
/// </summary>
internal sealed partial class StrideSkin
{
    internal enum Form { Walker, Parasaur, Hunter }
    static readonly Dictionary<Form, ArrayMesh> cache = new();
    readonly Skeleton3D skeleton = new() { Name = "Skeleton" };
    readonly List<Joint> joints = new();
    readonly List<Seam> seams = new();
    readonly Dictionary<string, int> ids = new();
    readonly Node3D root;
    readonly LivePose display;
    readonly Form form;
    readonly int drivers;
    int cape = -1, hem;
    float time;
    int tail = -1, tip = -1, firstLink;
    float segment;
    readonly Quaternion[] lag = new Quaternion[4];
    bool primed;

    record Joint(Node3D Driver, Transform3D Rest);
    // A shared intermediate bone preserves volume around a bent knee or
    // elbow. Both adjoining meshes use exactly the same transition plane.
    record Seam(int Proximal, int Distal, int Bend, Vector3 Axis, float Radius, bool Both);
    int Add(string name, Transform3D rest, Node3D driver = null)
    {
        int i = skeleton.AddBone(name);
        skeleton.SetBoneRest(i, rest);
        skeleton.SetBonePose(i, rest);
        joints.Add(new(driver, rest));
        ids.Add(name, i);
        return i;
    }
    void Span(string parent, string child, float width, Vector3 direction, bool both = true)
    {
        int a = ids[parent], b = ids[child];
        int bend = Add(child+"Blend", joints[b].Rest);
        seams.Add(new(a,b,bend,direction.Normalized(),width,both));
    }

    public StrideSkin(Node3D art, Form shape)
    {
        root = art;
        form = shape;
        bool human = form == Form.Walker, large = form == Form.Parasaur;
        var inv = art.GlobalTransform.AffineInverse();
        void Take(string name)
        {
            var part = (Node3D)art.FindChild(name,true,false);
            Add(name, inv * part.GlobalTransform, part);
        }
        if (human) { Take("Pelvis"); Take("Spine"); Take("Cape"); }
        else
        {
            Take("Body"); Take("Neck"); Take("Tail");
            if (!large) Take("TailTip");
        }
        foreach (string s in new[]{"L","R"})
        {
            Take("Thigh"+s); Take("Shin"+s);
            if (human) Take("Boot"+s);
            else if (large) { Take("Hock"+s); Take("Heel"+s); }
            else { Take("Ankle"+s); Take("Foot"+s); }
            if (large) { Take("Shoulder"+s); Take("Elbow"+s); Take("Wrist"+s); }
            else { Take("Arm"+s); Take("Fore"+s); }
        }
        drivers = joints.Count;
        if (human) Span("Pelvis","Spine",.145f,Vector3.Up);
        else
        {
            Span("Body","Neck",large?.59f:.37f,new(0,.36f,-1));
            Span("Body","Tail",large?.54f:.36f,new(0,-.07f,1));
        }
        foreach (string s in new[]{"L","R"})
        {
            Span(human?"Pelvis":"Body","Thigh"+s,human?.155f:large?.46f:.32f,new(0,-1,-.14f),false);
            Span("Thigh"+s,"Shin"+s,human?.14f:large?.285f:.188f,new(0,-1,large?.18f:.05f));
            if (human) Span("Shin"+s,"Boot"+s,.068f,Vector3.Down);
            else
            {
                var heel = (large?"Hock":"Ankle")+s;
                Span("Shin"+s,heel,large?.19f:.133f,new(0,-1,.13f));
                Span(heel,(large?"Heel":"Foot")+s,large?.145f:.085f,new(0,-1,-.59f));
            }
            if (large)
            {
                Span("Body","Shoulder"+s,.33f,Vector3.Down,false);
                Span("Shoulder"+s,"Elbow"+s,.20f,Vector3.Down);
                Span("Elbow"+s,"Wrist"+s,.13f,new(0,-1,-.43f));
            }
            else
            {
                Span(human?"Spine":"Body","Arm"+s,human?.128f:.169f,Vector3.Down,false);
                Span("Arm"+s,"Fore"+s,human?.104f:.116f,new(0,-1,-.19f));
            }
        }
        if (human)
        {
            cape=ids["Cape"];
            var pivot=joints[cape].Rest;
            pivot.Origin+=new Vector3(0,-.172f,.058f);
            hem=Add("Hem",pivot);
        }
        else
        {
            tail = ids["Tail"];
            if (!large) tip = ids["TailTip"];
            segment = large?.53f:.58f;
            firstLink = joints.Count;
            for (int k=0; k<lag.Length; k++)
            {
                var pivot = joints[tail].Rest;
                pivot.Origin += new Vector3(0,large?-.056f:-.018f,1) * ((k+1)*segment);
                Add($"Caudal{k}",pivot);
            }
        }

        if (large) back=new ParasaurBack(this);
        var surface = (MeshInstance3D)joints[0].Driver;
        var material = surface.GetActiveMaterial(0);
        if (!cache.TryGetValue(form,out var mesh))
            cache.Add(form,mesh=Bind());
        var skin = new Skin();
        for (int i=0;i<joints.Count;i++)
            skin.AddBind(i,joints[i].Rest.AffineInverse());
        art.AddChild(skeleton);
        var hide = new MeshInstance3D {
            Name="Skin", Mesh=mesh, MaterialOverride=material, Skin=skin,
            Layers=surface.Layers, ExtraCullMargin=1.2f, Skeleton=new NodePath("..")
        };
        skeleton.AddChild(hide);
        display=LivePose.Attach(art,skeleton);
        // Preserve the complete transform hierarchy for gear and game code.
        for (int i=0;i<drivers;i++) ((MeshInstance3D)joints[i].Driver).Mesh=null;
    }

    ArrayMesh Bind()
    {
        var points = new List<Vector3>();
        var normals = new List<Vector3>();
        var paint = new List<Color>();
        var xy = new List<Vector2>();
        var z = new List<Vector2>();
        var bones = new List<int>();
        var weights = new List<float>();
        var triangles = new List<int>();
        for (int part=0;part<drivers;part++)
        {
            var mesh = ((MeshInstance3D)joints[part].Driver).Mesh;
            var rest = joints[part].Rest;
            for (int surface=0;surface<mesh.GetSurfaceCount();surface++)
            {
                using var data = mesh.SurfaceGetArrays(surface);
                var pos = data[(int)Slot.Vertex].AsVector3Array();
                var normal = data[(int)Slot.Normal].AsVector3Array();
                var color = data[(int)Slot.Color].AsColorArray();
                var indices = data[(int)Slot.Index].AsInt32Array();
                int start = points.Count;
                for (int k=0;k<pos.Length;k++)
                {
                    Vector3 p = rest*pos[k];
                    points.Add(p);
                    normals.Add(rest.Basis*normal[k]);
                    paint.Add(color[k]);
                    // Painted scale/feather noise uses immutable local coordinates.
                    xy.Add(new(pos[k].X,pos[k].Y));
                    z.Add(new(pos[k].Z,1));
                    int a=part,b=part;
                    float mix=0;
                    if (part==cape)
                    {
                        b=hem;
                        mix=SmoothStep(.018f,.38f,-pos[k].Y);
                    }
                    if (part==tail || part==tip)
                    {
                        float u=Clamp((p.Z-joints[tail].Rest.Origin.Z)/segment-.48f,0,lag.Length);
                        int n=(int)u;
                        a=n>0 ? firstLink+n-1 : tail;
                        b=n==lag.Length ? a : firstLink+n;
                        mix=SmoothStep(0,1,u-n);
                    }
                    foreach (var seam in seams)
                    {
                        if (!seam.Both && part==seam.Proximal)
                        {
                            // Pull the flank slightly with the upper leg.
                            // Fade before the centreline or the saddle.
                            var offset=p-joints[seam.Distal].Rest.Origin;
                            float pull=.31f*(1-SmoothStep(.1f,1.17f,offset.Length()/seam.Radius));
                            if (pull>0 && a==part && pull>mix) { b=seam.Bend; mix=pull; }
                            continue;
                        }
                        if (part!=seam.Distal && !(seam.Both && part==seam.Proximal)) continue;
                        float d=(p-joints[seam.Distal].Rest.Origin).Dot(seam.Axis)/seam.Radius;
                        if (part==seam.Distal ? d>=1 : d<=-1) continue;
                        float t=2*SmoothStep(-1,1,d);
                        a=t<1?seam.Proximal:seam.Bend;
                        b=t<1?seam.Bend:seam.Distal;
                        mix=t<1?t:t-1;
                    }
                    int c=0,extra=0;
                    float wc=0,wd=0;
                    back?.Paint(part,p,ref a,ref b,ref mix,out c,out wc,out extra,out wd);
                    float baseWeight=1-wc-wd;
                    bones.Add(a); bones.Add(b); bones.Add(c); bones.Add(extra);
                    weights.Add(baseWeight*(1-mix)); weights.Add(baseWeight*mix);
                    weights.Add(wc); weights.Add(wd);
                }
                if (indices.Length>0) foreach (int i in indices) triangles.Add(start+i);
                else for (int i=0;i<pos.Length;i++) triangles.Add(start+i);
            }
        }
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Slot.Max);
        arrays[(int)Slot.Vertex]=points.ToArray();
        arrays[(int)Slot.Normal]=normals.ToArray();
        arrays[(int)Slot.Color]=paint.ToArray();
        arrays[(int)Slot.TexUV]=xy.ToArray();
        arrays[(int)Slot.TexUV2]=z.ToArray();
        arrays[(int)Slot.Bones]=bones.ToArray();
        arrays[(int)Slot.Weights]=weights.ToArray();
        arrays[(int)Slot.Index]=triangles.ToArray();
        var result = new ArrayMesh();
        result.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
        return result;
    }

    public void Pose(float delta)
    {
        display?.Mark();
        // Flat bones are already in model space. Keep gameplay and camera
        // transforms out of skinning, including during turns and teleports.
        var inv=root.GlobalTransform.AffineInverse();
        Span<Transform3D> poses=stackalloc Transform3D[drivers];
        for (int i=0;i<drivers;i++)
        {
            poses[i]=inv*joints[i].Driver.GlobalTransform;
            skeleton.SetBonePose(i,poses[i]);
        }
        foreach (var s in seams)
        {
            var baseFrame=poses[s.Proximal];
            var joint=poses[s.Distal];
            var mid=baseFrame.Basis.Orthonormalized().Slerp(joint.Basis.Orthonormalized(),.5f);
            skeleton.SetBonePose(s.Bend,new Transform3D(mid,joint.Origin));
        }
        back?.Apply(poses);
        if (cape>=0)
        {
            // Lag only the free end, keeping the collar on the shoulders.
            time+=delta;
            var scarf=poses[cape];
            float breeze=SmoothStep(.06f,.61f,-scarf.Basis.GetEuler().X);
            var rotation=scarf.Basis.GetRotationQuaternion();
            var flutter=new Quaternion(Vector3.Right,breeze*(-.23f+.075f*Sin(time*17f)+.044f*Sin(time*23f)));
            lag[0]=primed?lag[0].Slerp(rotation*flutter,1-Exp(-14*delta)).Normalized():rotation;
            var point=scarf*(joints[hem].Rest.Origin-joints[cape].Rest.Origin);
            skeleton.SetBonePose(hem,new Transform3D(new Basis(lag[0]),point));
            primed=true;
            return;
        }
        // Propagate changes along the tail, keeping every vertebra attached
        // at its proximal end. Track direction, never lag the world position.
        var previous=poses[tail];
        var target=previous.Basis.GetRotationQuaternion();
        for (int k=0;k<lag.Length;k++)
        {
            int index=firstLink+k;
            var offset=joints[index].Rest.Origin-joints[k==0?tail:index-1].Rest.Origin;
            if (tip>=0 && k==1)
                target*=poses[tail].Basis.GetRotationQuaternion().Inverse()*poses[tip].Basis.GetRotationQuaternion();
            float rate=(form==Form.Parasaur?29:38)-k*3;
            lag[k]=primed?lag[k].Slerp(target,1-Exp(-rate*delta)).Normalized():target;
            target=lag[k];
            previous=new Transform3D(new Basis(target),previous*offset);
            skeleton.SetBonePose(index,previous);
        }
        primed=true;
    }
}
