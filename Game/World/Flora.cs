using Godot;
using System;
using System.Collections.Generic;
using static System.MathF;

/// <summary>
/// Seeded coastal woodland. The geometry library is shared by spatial batches;
/// only solid trunks and large stones take part in physics.
/// </summary>
public partial class Flora : Node3D
{
    private enum Form
    {
        Pine, Spruce, Fir, Oak, Birch, Boulder, Granite,
        Driftwood, Pebbles, Shrub, Grass, Straw, Sedge, Fern, Daisy, Bellflower,
        Heather, Cushion // PROTOTYPE, see PeaksFlora.cs.
    }
    private const float Cell = Coast.Tile;
    private static readonly Vector3 Up = Vector3.Up;

    private readonly record struct Plant(Transform3D Pose, CollisionShape3D Hit, int Covers=0){
        public Transform3D Display=>Covers==0?Pose:new Transform3D(Basis.Identity,new Vector3(Pose.Origin.X,-23,Pose.Origin.Z));
    }
    private readonly record struct Obstacle(float X, float Z, float Radius,int Tree);
    readonly List<(Batch Batch,int Slot)> trunks=new();
    readonly HashSet<int> felled=new();
    internal Mesh TimberMesh(int variant)=>_library[(Form)(variant%5)];
    internal int TreeCount=>trunks.Count;
    internal Transform3D TreePose(long key){
        var owner=TreeOwner(key,out int id);
        var (batch,slot)=owner.trunks[id];
        return batch.Items[slot].Pose;
    }
    internal void SetFelled(long key,bool down,bool animate){
        CutVersion++;
        TreeOwner(key,out int id)?.SetLocalFelled(id,down,animate);
    }
    // Counts every change to the standing trunks.
    internal int CutVersion {get;private set;}
    void SetLocalFelled(int id,bool down,bool animate){
        if(down==felled.Contains(id))return;
        if(down)felled.Add(id);else felled.Remove(id);
        var (batch,slot)=trunks[id];
        var tree=batch.Items[slot] with {Covers=down?1:0};
        batch.Items[slot]=tree;
        tree.Hit.SetDeferred(CollisionShape3D.PropertyName.Disabled,down);
        batch.Buffer?.SetInstanceTransform(slot,tree.Display);
        if(down&&animate)Fall(batch.Buffer.Mesh,tree.Pose);
    }
    internal void Fall(Mesh mesh,Transform3D pose){
        var trunk=new MeshInstance3D{Mesh=mesh,Transform=pose};
        AddChild(trunk);
        var axis=pose.Basis.X.Normalized();
        var tween=trunk.CreateTween();
        tween.TweenMethod(Callable.From<float>(angle=>trunk.Basis=new Basis(axis,angle)*pose.Basis),
            0f,Mathf.Pi*.49f,1.15).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        tween.TweenInterval(.85);
        tween.TweenProperty(trunk,"transparency",1f,.45);
        tween.TweenCallback(Callable.From(trunk.QueueFree));
    }
    private sealed class Batch
    {
        public readonly List<Plant> Items = new();
        public MultiMesh Buffer;
    }

    private readonly Dictionary<(Form, int, int), Batch> _batches = new();
    private readonly List<(Batch Batch,int Slot,float Radius,float Height)> _bodies = new();
    private Dictionary<Form, Mesh> _library = new();
    // Index solid footprints separately from render batches. A route search
    // probes many successive points, typically within the same few metres.
    private readonly Dictionary<(int, int),List<Obstacle>> _obstacles = new();
    private static int Bin(float coordinate) => (int)Floor(coordinate / 8f);
    private void Index(Obstacle o)
    {
        for (int i=Bin(o.X-o.Radius); i<=Bin(o.X+o.Radius); i++)
        for (int j=Bin(o.Z-o.Radius); j<=Bin(o.Z+o.Radius); j++)
        {
            if (!_obstacles.TryGetValue((i,j),out var bucket))
                _obstacles[(i,j)] = bucket = new();
            bucket.Add(o);
        }
    }
    private Func<float, float, float> _height;
    private System.Random _rng = new(0);
    private StaticBody3D _solids;

    private float Pick(float min, float max) => min + (max - min) * (float)_rng.NextDouble();
    private static Vector3 Radial(float angle) => new(Cos(angle), 0, Sin(angle));

    // Each obstacle can overlap several bins. Only visit it in the bin
    // containing its center so each nearby trunk is targeted once.
    internal void NearbyTrees(Vector3 pos,float reach,List<long> result){
        result.Clear();
        if(_sections==null){FindTrees(pos,reach,0,result);return;}
        for(int x=(int)Floor((pos.X-reach)/Cell);x<=(int)Floor((pos.X+reach)/Cell);x++)
        for(int z=(int)Floor((pos.Z-reach)/Cell);z<=(int)Floor((pos.Z+reach)/Cell);z++){
            var key=new Vector2I(x,z);
            if(_sections.TryGetValue(key,out var section))section.FindTrees(pos,reach,TreeBase(key),result);
        }
    }

    void FindTrees(Vector3 pos,float reach,long start,List<long> result){
        for(int i=Bin(pos.X-reach);i<=Bin(pos.X+reach);i++)
        for(int j=Bin(pos.Z-reach);j<=Bin(pos.Z+reach);j++){
            if(!_obstacles.TryGetValue((i,j),out var bucket))continue;
            foreach(var o in bucket)
                if(o.Tree>=0&&Bin(o.X)==i&&Bin(o.Z)==j&&!felled.Contains(o.Tree))
                    result.Add(start+o.Tree);
        }
    }

    // Everything solid whose middle lies in a square or this close to it.
    internal void EachSolid(Vector2 corner,float side,float margin,Action<float,float,float> visit)
    {
        var low=corner-Vector2.One*margin;
        var high=corner+Vector2.One*(side+margin);
        if(_sections!=null)
        {
            var min=Coast.TileAt(low);
            var max=Coast.TileAt(high);
            for(int j=min.Y;j<=max.Y;j++)
            for(int i=min.X;i<=max.X;i++)
                if(_sections.TryGetValue(new(i,j),out var section))section.EachSolid(corner,side,margin,visit);
            return;
        }
        for(int i=Bin(low.X);i<=Bin(high.X);i++)
        for(int j=Bin(low.Y);j<=Bin(high.Y);j++)
        {
            if(!_obstacles.TryGetValue((i,j),out var bucket))continue;
            foreach(var o in bucket)
                if(Bin(o.X)==i && Bin(o.Z)==j && (o.Tree<0 || !felled.Contains(o.Tree)))visit(o.X,o.Z,o.Radius);
        }
    }

    public bool Blocked(float x, float z, float radius)
    {
        if(_sections!=null)
        {
            // The largest solid footprint reaches less than two metres.
            float reach=radius+2;
            var min=Coast.TileAt(new(x-reach,z-reach));
            var max=Coast.TileAt(new(x+reach,z+reach));
            for(int j=min.Y;j<=max.Y;j++)
            for(int i=min.X;i<=max.X;i++)
                if(_sections.TryGetValue(new(i,j),out var section) && section.Blocked(x,z,radius))return true;
            return false;
        }
        for (int i=Bin(x-radius); i<=Bin(x+radius); i++)
        for (int j=Bin(z-radius); j<=Bin(z+radius); j++)
        {
            if (!_obstacles.TryGetValue((i,j),out var bucket)) continue;
            foreach (var o in bucket)
            {
                if(o.Tree>=0&&felled.Contains(o.Tree))continue;
                var dx = x - o.X;
                var dz = z - o.Z;
                var r = radius + o.Radius;
                if (dx * dx + dz * dz < r * r) return true;
            }
        }
        return false;
    }

    public void Populate(int seed, Func<float, float, float> height,
        Func<float, float, bool> clear, Func<float, float, float> trailDistance = null, bool wilderness=false)
    {
        foreach (Node child in GetChildren())
        {
            RemoveChild(child);
            child.QueueFree();
        }
        _batches.Clear();trunks.Clear();felled.Clear();
        _obstacles.Clear();
        _height = height;
        if (_library.Count == 0) CreateLibrary();
        _rng = new System.Random(seed ^ 0x1FE427B);
        _solids = new StaticBody3D { Name = "Forest", CollisionLayer = 2, CollisionMask = 0 };
        AddChild(_solids);
        float phase = Pick(-60, 60);
        // The grove map samples a separate random field so changing the tree
        // budget cannot move the openings in the canopy. Use old coastal masks
        // for previous saves to preserve every trunk and collision shape.
        var grove = wilderness ? new Grove(seed) : null;
        float Forest(float x, float z) => wilderness ? grove.Density(x,z) :
            Sin(.142f * x + phase) * Cos(.163f * z + phase * 2) + .48f * Sin((x - z) * .236f);

        // Check the whole footprint. In particular, do not pinch off a narrow path.
        bool Room(float x, float z, float r)
        {
            if (clear(x, z) || Blocked(x, z, wilderness ? Max(r,1.15f)+2.1f : r+.32f)) return false;
            for (int i = 0; i < 8; ++i)
            {
                var edge = Radial(i * Tau / 8) * r;
                if (clear(x + edge.X, z + edge.Z)) return false;
            }
            return true;
        }

        // Jitter candidates in a grid. Low-frequency masks create groves,
        // sunny glades and patches of exposed stone instead of even rows.
        for (float px = -114; px < 114; px += 3.6f)
        for (float pz = -114; pz < 114; pz += 3.6f)
        {
            float x = px + Pick(.12f, 3.48f), z = pz + Pick(.12f, 3.48f);
            if (clear(x, z)) continue;
            float y = height(x, z);
            if (y < -1.3f) continue;
            float density = Forest(x, z);
            float roll = Pick(0, 1);
            if (roll < (wilderness ? .032f+.043f*Max(0,-density) : y < 1.75f ? .19f : .055f))
            {
                float scale = Pick(.52f, 1.54f) * (y < .65f ? 1.5f : 1f);
                if (!Room(x, z, 1.08f * scale)) continue;
                Place(_rng.Next(2) == 0 ? Form.Boulder : Form.Granite, x, z, scale, .87f, .84f);
            }
            else if (y >= 1.8f && roll < (wilderness ? .42f+.53f*density : .50f+.29f*density))
            {
                bool broad = wilderness ?
                    grove.Density(z,-x)+Pick(-.62f,.62f) > .30f+.035f*(y-12) :
                    y < 7 && Sin(x * .104f - phase) + Cos(z * .11f) + Pick(-1, 1) > .8f;
                float scale = Pick(.65f, 1.35f);
                if (!Room(x, z, scale * (broad ? 1.75f : 1.28f))) continue;
                var kind = broad ? (Form)_rng.Next((int)Form.Oak, (int)Form.Birch + 1)
                                 : (Form)_rng.Next((int)Form.Pine, (int)Form.Fir + 1);
                Place(kind, x, z, scale, broad ? .31f : .23f, broad ? 4.1f : 6.7f);
            }
        }

        Embody();
        Details(-111,-111,111,111,phase,Forest,clear,trailDistance);
        DrawBatches();
    }

    private void Details(int left,int top,int right,int bottom,float phase,
        Func<float,float,float> forest,Func<float,float,bool> clear,Func<float,float,float> trailDistance,
        Func<float,float,bool> bare=null)
    {
        // Local offsets avoid accumulating floating-point error in distant tiles.
        bool tile=right-left==Coast.Tile;
        int ox=tile?left:0,oz=tile?top:0;
        for (float px=left-ox;px<right-ox;px+=.71f)
        for (float pz=top-oz;pz<bottom-oz;pz+=.71f)
        {
            float x=ox+px+Pick(0,.71f),z=oz+pz+Pick(0,.71f);
            if(tile && (x>=right || z>=bottom))continue;
            float y = _height(x, z);
            if (y < .04f || bare?.Invoke(x, z) == true) continue;
            float trail = trailDistance?.Invoke(x, z) ?? 20;
            if (trail < 1.32f) continue;
            float r = Pick(0, 1);
            if (Coast.Mountainous && !Coast.Grassy && y > 30)
            {
                double luck=Math.Sin(x*78.233+z*12.9898)*43758.547;
                if(luck-Math.Floor(luck) > Max(Growth(y), .30f*(1-Math.Clamp((y-Coast.TreeLine)/(Coast.SnowLine-Coast.TreeLine-22),0,1)))) continue;
            }
            if (y < 1.42f)
            {
                if (r < .0024f && y > .45f && !clear(x, z))
                {
                    // Parallel to the local waterline.
                    float dx = _height(x + .6f, z) - _height(x - .6f, z);
                    float dz = _height(x, z + .6f) - _height(x, z - .6f);
                    Place(Form.Driftwood, x, z, Pick(.6f, 1), angle: Atan2(dx, dz));
                }
                else if (r < .034f) Place(Form.Pebbles, x, z, Pick(.6f, 1.5f));
                else if (r < .106f && y > .95f) Place(Form.Sedge, x, z, Pick(.46f, .95f));
                continue;
            }
            float fleck = Sin(.64f * x + phase) * Cos(.54f * z) + .42f * Sin(x * 1.8f - z * .84f);
            bool meadow = clear(x, z);
            bool fringe = trail < 2.24f;
            if (fringe && r > .32f) continue;
            float scale = Pick(.63f, 1.36f) * (fringe ? .45f : meadow ? .86f : 1f);
            if (r < .013f)
                Place(Form.Pebbles, x, z, scale);
            else if (!meadow && !fringe && r < .029f && fleck > .12f)
                Place(Form.Shrub, x, z, scale);
            else if (!fringe && r < .065f && fleck < -.18f)
                Place(Form.Fern, x, z, scale);
            else if (!fringe && r < .21f && fleck > .66f)
                Place(forest(x,z) > .12f ? Form.Bellflower : Form.Daisy, x, z, scale);
            else if (r < .62f + .28f * fleck)
                Place(fleck < -.44f ? Form.Straw : Form.Grass, x, z, scale * (1 + .16f * fleck));
        }

    }

    private void DrawBatches()
    {
        foreach (var entry in _batches)
        {
            var (form, _, _) = entry.Key;
            var batch = entry.Value;
            var mesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = _library[form],
                InstanceCount = batch.Items.Count
            };
            for (int i = 0; i < batch.Items.Count; ++i)
                mesh.SetInstanceTransform(i, batch.Items[i].Pose);
            batch.Buffer = mesh;
            bool detail = form >= Form.Driftwood;
            AddChild(new MultiMeshInstance3D
            {
                Multimesh = mesh,
                Name = $"{form}_{entry.Key.Item2}_{entry.Key.Item3}",
                CastShadow = detail ? GeometryInstance3D.ShadowCastingSetting.Off
                                    : GeometryInstance3D.ShadowCastingSetting.On,
                VisibilityRangeEnd = detail ? 52 : 0,
                VisibilityRangeEndMargin = detail ? 4 : 0,
                ExtraCullMargin = detail ? .35f : 0
            });
        }
    }

    private sealed class Grove
    {
        readonly float[,] shade = new float[32,32];
        public Grove(int seed)
        {
            var scatter = new System.Random(seed ^ 0x2187B5);
            for(int x=0;x<32;x++)
            for(int z=0;z<32;z++) shade[x,z]=scatter.NextSingle()*2-1;
        }
        float At(float x,float z)
        {
            int i=(int)Floor(x), j=(int)Floor(z);
            float u=x-i, v=z-j;
            i&=31;j&=31;
            int next=(i+1)&31, row=(j+1)&31;
            float a=Mathf.Lerp(shade[i,j],shade[next,j],u);
            float b=Mathf.Lerp(shade[i,row],shade[next,row],u);
            return Mathf.Lerp(a,b,v);
        }
        public float Density(float x,float z)=>
            At(.04f*x,.04f*z)*1.76f + At(.098f*z+13,.098f*x+7)*.66f;
    }

    // Tree cover before any tile is loaded. Negative ground is open.
    internal float Cover(float x,float z)=>_grove.Density(x,z);

    private void Place(Form form, float x, float z, float size,
        float radius = 0, float height = 0, float? angle = null)
    {
        var point = new Vector3(x, _height(x, z), z);
        var rotation = new Basis(Up, angle ?? Pick(0, Tau));
        if (form >= Form.Driftwood)
        {
            // Fit the footprint to sloping beaches and hillsides, including
            // individual blades and pebbles away from each clump's center.
            const float step = .22f;
            var normal = new Vector3(
                _height(x - step, z) - _height(x + step, z),
                step * 2,
                _height(x, z - step) - _height(x, z + step)).Normalized();
            rotation = new Basis(new Quaternion(Up, normal)) * rotation;
        }
        var pose = new Transform3D(rotation.Scaled(Vector3.One * size), point);
        if (radius > 0)Index(new Obstacle(x, z, size * radius,form<Form.Boulder?trunks.Count:-1));
        Stand(form, pose, radius * size, height * size);
    }

    private void Stand(Form form, Transform3D pose, float radius = 0, float height = 0)
    {
        float x = pose.Origin.X, z = pose.Origin.Z;
        int cx = (int)Floor(x / Cell), cz = (int)Floor(z / Cell);
        var key = (form, cx, cz);
        if (!_batches.TryGetValue(key, out Batch batch))
            _batches.Add(key, batch = new Batch());
        if(form<Form.Boulder)trunks.Add((batch,batch.Items.Count));
        if (radius > 0) _bodies.Add((batch,batch.Items.Count,radius,height));
        batch.Items.Add(new Plant(pose, null));
    }

    // Planting only decides. The bodies are made afterwards on the main thread.
    private void Embody()
    {
        foreach (var (batch,slot,radius,height) in _bodies)
        {
            var plant = batch.Items[slot];
            var hit = new CollisionShape3D
            {
                Shape = new CylinderShape3D { Radius = radius, Height = height + .45f },
                Position = plant.Pose.Origin + Up * ((height - .45f) * .5f)
            };
            batch.Items[slot] = plant with { Hit = hit };
            _solids.AddChild(hit);
        }
        _bodies.Clear();
    }

    // Preserve the actual seeded plant below overlapping buildings. Removing a
    // floor over a foundation must not bring the grass back through the base.
    internal void Cover(Site site,int delta){
        if(site.Kind==Piece.Roof)return;
        if(_sections!=null)
        {
            foreach(var section in _sections.Values)section.Cover(site,delta);
            return;
        }
        CoverRocks(site,delta);
        var center=site.Xz;
        foreach(var (key,batch) in _batches){
            var (kind,cx,cz)=key;
            if(kind<Form.Driftwood || center.X<cx*Cell-3 || center.X>(cx+1)*Cell+3 ||
               center.Y<cz*Cell-3 || center.Y>(cz+1)*Cell+3)continue;
            for(int i=0;i<batch.Items.Count;i++){
                var plant=batch.Items[i];var at=plant.Pose.Origin;
                if(!site.Near(new(at.X,at.Z),kind==Form.Shrub?.78f:.33f))continue;
                var now=plant with {Covers=plant.Covers+delta};
                batch.Items[i]=now;
                if(plant.Covers==0 || now.Covers==0)batch.Buffer.SetInstanceTransform(i,now.Display);
            }
        }
    }

    public void GroundChanged(Vector2 center, float radius) => GroundChanged(center,radius,null);

    // Full snapshots can touch thousands of samples. Inspect the batch list
    // once instead of applying one brush per restored vertex.
    internal void GroundChanged(Func<Vector3,bool> affected) => GroundChanged(default,0,affected);

    private void GroundChanged(Vector2 center,float radius,Func<Vector3,bool> affected)
    {
        if(_sections!=null)
        {
            foreach(var section in _sections.Values)section.GroundChanged(center,radius,affected);
            return;
        }
        MoveRocks(center,radius,affected);
        foreach (var pair in _batches)
        {
            var (_, cx, cz) = pair.Key;
            // A modified vertex affects every triangle sharing it, up to
            // a full one-meter grid diagonal outside the brush.
            var margin = radius + 1.42f;
            if (affected == null && (center.X < cx * Cell - margin || center.X > (cx + 1) * Cell + margin ||
                center.Y < cz * Cell - margin || center.Y > (cz + 1) * Cell + margin))
                continue;

            var batch = pair.Value;
            for (int i = batch.Items.Count - 1; i >= 0; --i)
            {
                var item = batch.Items[i];
                var position = item.Pose.Origin;
                float distance2 = 0;
                if (affected != null)
                {
                    if (!affected(position)) continue;
                }
                else
                {
                    distance2 = center.DistanceSquaredTo(new Vector2(position.X,position.Z));
                    if (distance2 > margin * margin) continue;
                }
                float dy = _height(position.X, position.Z) - position.Y;
                if (distance2 > (radius + .25f) * (radius + .25f) && Abs(dy) < .001f) continue;
                if (item.Hit != null)
                {
                    var shift = Up * dy;
                    var pose = item.Pose;
                    pose.Origin += shift;
                    item.Hit.Position += shift;
                    batch.Items[i] = item with {Pose=pose};
                    batch.Buffer?.SetInstanceTransform(i, batch.Items[i].Display);
                }
                else
                {
                    // The leveling brush clears soft plants. Swap removal
                    // keeps the MultiMesh's live instances in a compact prefix.
                    int last = batch.Items.Count - 1;
                    batch.Items[i] = batch.Items[last];
                    batch.Buffer.SetInstanceTransform(i, batch.Items[i].Display);
                    batch.Items.RemoveAt(last);
                    batch.Buffer.VisibleInstanceCount = last;
                }
            }
        }
    }

    private void CreateLibrary()
    {
        var solid = Woodland.Material("Wood");
        solid.SetShaderParameter("bast", GD.Load<Texture2D>("res://World/Bast.png"));
        var stone = Woodland.Material("Stone");
        var soft = Woodland.Material("FloraGrass");
        var leaves = new ShaderMaterial { Shader = GD.Load<Shader>("res://World/Overhang.gdshader") };
        leaves.SetShaderParameter("spray", GD.Load<Texture2D>("res://World/Spray.png"));
        foreach (Form form in Enum.GetValues<Form>())
        {
            if(form>=Form.Heather && !Coast.Mountainous)continue;
            // Stable prototype geometry across world seeds.
            var shape = new FloraShape(1177 + 139 * (int)form);
            switch (form)
            {
                case Form.Pine: shape.Pine(new("163c38"),new("477448"), 9.7f, 1.76f); break;
                case Form.Spruce: shape.Pine(new("143338"),new("396449"), 11.8f, 1.63f); break;
                case Form.Fir: shape.Pine(new("213d37"),new("657940"), 7.8f, 1.53f); break;
                case Form.Oak: shape.Broadleaf(new("173d37"),new("5e853e")); break;
                case Form.Birch: shape.Broadleaf(new("263e31"),new("9c974a")); break;
                case Form.Boulder: shape.Blob(new Vector3(0,.25f,0),new(1.14f,.76f,.84f), new("333c49"),new("888b7d"), true); break;
                case Form.Granite: shape.Blob(new Vector3(0,.29f,0),new(1.02f,.95f,.9f), new("303b46"),new("7c8581"), true); break;
                case Form.Driftwood: shape.Log(); break;
                case Form.Pebbles: shape.Pebbles(); break;
                case Form.Shrub: shape.Shrub(); break;
                case Form.Fern: shape.Fern(); break;
                case Form.Grass: shape.Grass(new("214b3d"),new("91aa4d"), .31f); break;
                case Form.Straw: shape.Grass(new("435537"),new("bda451"), .37f); break;
                case Form.Sedge: shape.Grass(new("545736"),new("a59c68"), .54f); break;
                case Form.Daisy: shape.Flowers(new("c3b992")); break;
                case Form.Bellflower: shape.Flowers(new("817f99")); break;
                case Form.Heather: shape.Grass(new("3b4a33"),new("a5788c"),.21f); break;
                case Form.Cushion: shape.Blob(new(0,.03f,0),new(.34f,.15f,.29f),new("36492a"),new("6f7f48")); break;
            }
            bool rock = form is Form.Boulder or Form.Granite or Form.Pebbles;
            _library.Add(form, shape.Create(rock ? stone : form >= Form.Grass ? soft : solid, leaves));
        }
    }
}
