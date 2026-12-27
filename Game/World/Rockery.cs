using Godot;
using System;
using System.Collections.Generic;
using static System.MathF;

public partial class Flora
{
    // Room for a pack animal between any two solids, and between a solid and a face.
    // The route planner asks for 2.01 m. Every ledge has few ways up, so the rest is
    // there to keep each of them easy to walk, also with a tame behind.
    internal const float Passage=2.9f;
    internal const float LowestSolid=.65f,TallestLoose=.40f;
    // Fixed ranges of slots. Changing one group cannot renumber another.
    const int Outcrops=4,PerOutcrop=4,LooseBoulders=6,Solids=Outcrops*PerOutcrop+LooseBoulders;
    const int CobblesEach=3,StonesEach=4,CobbleBeds=7,CobblesPerBed=4,StrayStones=48;
    const int FirstCobble=Solids,FirstBed=FirstCobble+Solids*CobblesEach,
        FirstStone=FirstBed+CobbleBeds*CobblesPerBed,FirstStray=FirstStone+Solids*StonesEach,
        // See FaceRocks.cs and Rubble.cs for the rest.
        FirstFace=FirstStray+StrayStones;
    internal const int RockSlots=FirstFace+FaceSolids+Scree+Talus;
    // Rolls that belong to no single rock. A roll may never share its number
    // with a rock, or the two would come out alike.
    const int Groups=RockSlots,Edges=4096;

    private sealed class LaidRock
    {
        public Rock Rock;
        public Transform3D Pose;
        public CollisionShape3D Hit,Core;
        // What stops a player, where that is more than the rock: triangles to touch
        // and the corners of a smaller solid well inside them, which only meets a
        // body that something has put into the rock.
        public Vector3[] Shell,Heart;
        // The shell seen from above.
        public Vector2[] Outline;
        public MultiMesh Buffer;
        public int Slot,Covers;
        // Stones under the leveling brush are raked away like the plants.
        public bool Raked;
        public Transform3D Display=>Covers==0 && !Raked?Pose:new(Basis.Identity,new(Pose.Origin.X,-23,Pose.Origin.Z));
        public void Show()=>Buffer?.SetInstanceTransform(Slot,Display);
    }
    readonly List<LaidRock> _rocks=new();
    Dictionary<RockKind,RockShape[]> _shapes;
    Grove _outcrop;

    internal IEnumerable<Rock> RocksIn(Vector2I tile)
    {
        if(_sections!=null && _sections.TryGetValue(tile,out var section))
            foreach(var r in section._rocks)yield return r.Rock;
    }
    // Where a rock is drawn now, or null while a floor or raked ground hides it.
    internal Transform3D? RockPose(Rock rock)
    {
        if(!_sections.TryGetValue(Rock.TileOf(rock.Id),out var section))return null;
        var item=section._rocks.Find(r=>r.Rock.Id==rock.Id);
        return item==null || item.Raked || item.Covers>0?null:item.Pose;
    }
    internal RockShape ShapeOf(Rock rock)=>_shapes[rock.Kind][rock.Shape];

    // One small generator per slot. A rejected rock or an extra roll in one
    // slot leaves every other slot as it was.
    struct Roll
    {
        ulong _state;
        public Roll(int seed,Vector2I tile,int slot)
        {
            _state=(uint)seed*0x9E3779B97F4A7C15ul ^ 0x526F636Bul;
            _state^=(uint)tile.X;Next();
            _state^=(uint)tile.Y;Next();
            _state^=(uint)slot;Next();
        }
        ulong Next()
        {
            _state+=0x9E3779B97F4A7C15ul;
            ulong n=_state;
            n=(n^(n>>30))*0xBF58476D1CE4E5B9ul;
            n=(n^(n>>27))*0x94D049BB133111EBul;
            return _state=n^(n>>31);
        }
        public float Unit()=>(Next()>>40)*(1f/(1<<24));
        public float In(float lo,float hi)=>lo+(hi-lo)*Unit();
        public int Below(int n)=>(int)((Next()>>33)*(ulong)n>>31);
        public Vector2 Around(float lo,float hi)=>Steady.FromAngle(Unit()*Tau)*In(lo,hi);
    }

    void StartRocks(int seed)
    {
        _outcrop=new Grove(seed^0x3C6EF);
        var stone=Woodland.Material("Rock");
        _shapes=new();
        foreach(var kind in Enum.GetValues<RockKind>())_shapes[kind]=RockShape.Pool(kind,stone);
    }

    Rock Cut(ref Roll roll,Vector2I key,int slot,RockKind kind,Vector2 at,float size,int turn=0)
    {
        // Take turns, so that a loose group never holds two of a kind.
        int set=Mathf.PosMod(key.X,3)+3*Mathf.PosMod(key.Y,3);
        int choices=RockShape.PerTile(kind);
        int shape=(set+turn)%RockShape.Sets*choices+(slot+slot/choices)%choices;
        float yaw=roll.In(0,Tau);
        var stretch=new Vector3(roll.In(.88f,1.12f),roll.In(.84f,1.1f),roll.In(.88f,1.12f));
        // Anything that blocks the way has to look like it does, and
        // anything that doesn't stays below the knee.
        float tall=size*_shapes[kind][shape].Height;
        if(kind>=RockKind.Boulder)stretch.Y=Max(stretch.Y,LowestSolid/tall);
        else stretch.Y=Min(stretch.Y,TallestLoose/tall);
        return new(Rock.IdAt(key,slot),kind,shape,at,yaw,size,stretch);
    }

    // A few circles cover the hull. Passage and routes use the same ones.
    internal Vector3[] Footprint(Rock rock)
    {
        var shape=ShapeOf(rock);
        int count=shape.Width>.86f?1:shape.Width>.62f?2:3;
        var basis=rock.Basis;
        var circles=new Vector3[count];
        for(int i=0;i<count;i++)
        {
            var c=basis*new Vector3((count==1?0:i/(count-1f)-.5f)*(1-shape.Width),0,0);
            circles[i]=new(rock.Position.X+c.X,rock.Position.Y+c.Z,0);
        }
        foreach(var point in shape.Hull)
        {
            var p=basis*point;
            var flat=rock.Position+new Vector2(p.X,p.Z);
            int nearest=0;
            float gap=float.PositiveInfinity;
            for(int i=0;i<count;i++)
            {
                float d=flat.DistanceTo(new(circles[i].X,circles[i].Y));
                if(d<gap){gap=d;nearest=i;}
            }
            circles[nearest].Z=Max(circles[nearest].Z,gap);
        }
        return circles;
    }

    LaidRock Raise(Rock rock,Vector3[] circles)
    {
        foreach(var c in circles)Index(new Obstacle(c.X,c.Y,c.Z,-1));
        return Lay(rock);
    }

    void EmbodyRocks()
    {
        foreach(var item in _rocks)
        {
            if(!item.Rock.Solid)continue;
            // In place first, so that physics takes it in once.
            CollisionShape3D Embody(Shape3D shape)
            {
                var hit=new CollisionShape3D{Shape=shape,Position=item.Pose.Origin};
                _solids.AddChild(hit);
                return hit;
            }
            if(item.Shell!=null)
            {
                var shell=new ConcavePolygonShape3D();
                shell.SetFaces(item.Shell);
                item.Hit=Embody(shell);
                item.Core=Embody(new ConvexPolygonShape3D{Points=item.Heart});
                continue;
            }
            var basis=item.Rock.Basis;
            item.Hit=Embody(new ConvexPolygonShape3D{Points=Array.ConvertAll(ShapeOf(item.Rock).Hull,p=>basis*p)});
        }
    }

    // Called on a tile that already has its trees. Rocks have their own random
    // stream and never move a tree. A solid rock keeps half a passage inside its
    // own tile, so two tiles agree on the gap between them in any load order.
    void PlaceRocks(Vector2I key,int seed,Coast.Survey land)
    {
        var corner=(Vector2)key*Coast.Tile;
        float Stony(Vector2 p)=>_outcrop.Density(p.X,p.Y);
        Vector2 Anywhere(ref Roll roll,float inset)=>corner+new Vector2(roll.In(inset,Coast.Tile-inset),roll.In(inset,Coast.Tile-inset));
        bool Inside(Vector2 p,float inset)=>p.X-corner.X>=inset && p.Y-corner.Y>=inset &&
            p.X-corner.X<Coast.Tile-inset && p.Y-corner.Y<Coast.Tile-inset;

        bool Settle(Rock rock)
        {
            // The core of the rock is a cheap first test. Most tries end here.
            if(!Inside(rock.Position,1.5f) || Blocked(rock.Position.X,rock.Position.Y,.2f*rock.Size+Passage))return false;
            var circles=Footprint(rock);
            foreach(var c in circles)
                if(!Inside(new(c.X,c.Y),c.Z+Passage*.5f) || Blocked(c.X,c.Y,c.Z+Passage))return false;
            foreach(var c in circles)
                if(!land.RockGround(c.X,c.Y,c.Z,rock.Kind))return false;
            Raise(rock,circles);
            return true;
        }

        // Faces first, so that free rocks keep their distance from them.
        var face=land.FaceCells();
        FaceRocks(key,seed,land,face);

        // Ledges are narrow, and somebody may want to build there. Mountains have fewer
        // loose boulders, and more rubble below their cliffs.
        float mountain=land.Mountainous(corner.X+Coast.Tile/2,corner.Y+Coast.Tile/2);
        var solids=new Rock?[Solids];
        for(int group=0;group<Outcrops;group++)
        {
            // The group has its own roll, separate from any rock in it.
            var plan=new Roll(seed,key,Groups+group);
            var center=Anywhere(ref plan,3);
            if(plan.Unit()>.66f+.30f*Stony(center)-.30f*mountain)continue;
            int members=1+plan.Below(PerOutcrop);
            for(int i=0;i<members;i++)
            {
                int slot=group*PerOutcrop+i;
                var roll=new Roll(seed,key,slot);
                bool slab=i==0 && roll.Unit()<.24f;
                for(int attempt=0;attempt<14 && solids[slot]==null;attempt++)
                {
                    var p=center+roll.Around(0,i==0?2.5f:3+.32f*attempt);
                    // Mostly small, with an occasional giant.
                    float size=slab?roll.In(2.7f,3.7f):1.05f+1.45f*Steady.Pow(roll.Unit(),i==0?1f:1.9f);
                    var rock=Cut(ref roll,key,slot,slab?RockKind.Slab:RockKind.Boulder,p,size*(1-.022f*attempt));
                    if(Settle(rock))solids[slot]=rock;
                }
            }
        }
        for(int slot=Outcrops*PerOutcrop;slot<Solids;slot++)
        {
            var roll=new Roll(seed,key,slot);
            if(roll.Unit()>.86f-.44f*mountain)continue;
            for(int attempt=0;attempt<20 && solids[slot]==null;attempt++)
            {
                var rock=Cut(ref roll,key,slot,RockKind.Boulder,Anywhere(ref roll,2),roll.In(1.05f,1.8f)*(1-.018f*attempt));
                if(Settle(rock))solids[slot]=rock;
            }
        }

        // Loose rock is not solid, so it may lie anywhere a boulder is not.
        void Drop(ref Roll roll,int slot,RockKind kind,Vector2 at,float size)
        {
            var rock=Cut(ref roll,key,slot,kind,at,size);
            if(!Inside(at,0) || Blocked(at.X,at.Y,rock.Reach*.35f) || !land.RockGround(at.X,at.Y,rock.Reach,kind))return;
            foreach(var other in _rocks)
                if(other.Rock.Solid?other.Outline!=null && Within(other.Outline,at):
                    other.Rock.Position.DistanceTo(at)<.72f*(other.Rock.Reach+rock.Reach))return;
            Lay(rock);
        }
        if(_plan)return;
        Scatter(key,seed,land,face,Drop);
        if(mountain>0)Heaps(key,seed,land,face,Drop);
        for(int slot=FirstCobble;slot<FirstBed;slot++)
            if(solids[(slot-FirstCobble)/CobblesEach] is {} solid)
            {
                var roll=new Roll(seed,key,slot);
                if(roll.Unit()<.78f)Drop(ref roll,slot,RockKind.Cobble,
                    solid.Position+roll.Around(solid.Size*.5f,solid.Size*.5f+.75f),.36f+.5f*roll.Unit());
            }
        for(int slot=FirstBed;slot<FirstStone;slot++)
        {
            var plan=new Roll(seed,key,Groups+Outcrops+(slot-FirstBed)/CobblesPerBed);
            var center=Anywhere(ref plan,1.5f);
            if(plan.Unit()>.84f+.2f*Stony(center))continue;
            var roll=new Roll(seed,key,slot);
            if(roll.Unit()<.8f)Drop(ref roll,slot,RockKind.Cobble,center+roll.Around(.1f,1.7f),.34f+.56f*roll.Unit());
        }
        for(int slot=FirstStone;slot<FirstStray;slot++)
            if(solids[(slot-FirstStone)/StonesEach] is {} solid)
            {
                var roll=new Roll(seed,key,slot);
                Drop(ref roll,slot,RockKind.Stone,
                    solid.Position+roll.Around(solid.Size*.5f,solid.Size*.5f+1.9f),.12f+.22f*roll.Unit());
            }
        for(int slot=FirstStray;slot<FirstFace;slot++)
        {
            var roll=new Roll(seed,key,slot);
            var p=Anywhere(ref roll,.2f);
            if(roll.Unit()<.72f+.22f*Stony(p))Drop(ref roll,slot,RockKind.Stone,p,.11f+.24f*Steady.Pow(roll.Unit(),1.6f));
        }
    }

    LaidRock Lay(Rock rock)
    {
        var item=new LaidRock{Rock=rock};
        _rocks.Add(item);
        Seat(item);
        return item;
    }

    // Solid rocks stay upright and sink to their lowest edge. Loose ones lie
    // with the ground beneath them.
    void Seat(LaidRock item)
    {
        var rock=item.Rock;
        var (x,z)=(rock.Position.X,rock.Position.Y);
        float y=_height(x,z);
        var basis=rock.Basis;
        if(rock.InFace && rock.Solid)y-=rock.Sunk;
        else if(rock.Solid)
        {
            float low=y;
            for(int i=0;i<8;i++)low=Min(low,_height(x+.8f*rock.Reach*Steady.Cos(i*Tau/8),z+.8f*rock.Reach*Steady.Sin(i*Tau/8)));
            // Near a rim the ground can drop away under one end.
            foreach(var point in ShapeOf(rock).Hull)
            {
                if(point.Y>=0)continue;
                var p=basis*point;
                low=Min(low,_height(x+p.X,z+p.Z)-p.Y);
            }
            y=low;
        }
        else
        {
            float step=Max(.15f,rock.Reach*.8f);
            var normal=new Vector3(y-_height(x+step,z),step,y-_height(x,z+step)).Normalized();
            basis=new Basis(new Quaternion(Up,normal))*basis;
        }
        item.Pose=new(basis,new(x,y,z));
        if(item.Hit!=null)item.Hit.Position=item.Pose.Origin;
        if(item.Core!=null)item.Core.Position=item.Pose.Origin;
        item.Show();
    }

    // Ferns and grass in the lee of a boulder share the tile's plant batches.
    void EdgePlants(int seed,Coast.Survey land)
    {
        foreach(var item in _rocks)
        {
            if(!item.Rock.Solid || item.Rock.InFace)continue;
            var roll=new Roll(seed,Rock.TileOf(item.Rock.Id),Edges+item.Rock.Slot);
            int count=2+roll.Below(4);
            for(int i=0;i<count;i++)
            {
                var p=item.Rock.Position+roll.Around(item.Rock.Reach*.86f,item.Rock.Reach*1.12f);
                if(_height(p.X,p.Y)<1.5f || land.OnFace(p.X,p.Y))continue;
                float kind=roll.Unit();
                var form=kind<.42f?Form.Fern:kind<.66f?Form.Grass:kind<.84f?Form.Straw:Form.Daisy;
                Place(form,p.X,p.Y,roll.In(.55f,1.05f),angle:roll.In(0,Tau));
            }
        }
    }

    // What the rocks of the mountains are tinted with. Heath.gdshader gives the cliffs
    // there the same cooler gray.
    static readonly Color HighStone=new(.84f,.90f,.97f);
    void DrawRocks(Coast.Survey land)
    {
        var batches=new Dictionary<(RockKind Kind,int Shape),List<LaidRock>>();
        foreach(var item in _rocks)
        {
            var key=(item.Rock.Kind,item.Rock.Shape);
            if(!batches.TryGetValue(key,out var batch))batches[key]=batch=new();
            batch.Add(item);
        }
        foreach(var ((kind,shape),batch) in batches)
        {
            var mesh=new MultiMesh{TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,UseCustomData=true,
                // Without this the compatibility renderer multiplies COLOR by zero.
                UseColors=true,Mesh=_shapes[kind][shape].Mesh,InstanceCount=batch.Count};
            for(int i=0;i<batch.Count;i++)
            {
                var item=batch[i];
                item.Buffer=mesh;item.Slot=i;item.Show();
                // Weathering follows from the identity, not from the shape.
                var roll=new Roll((int)(item.Rock.Id>>32),Rock.TileOf(item.Rock.Id),(int)item.Rock.Id);
                mesh.SetInstanceColor(i,Colors.White.Lerp(HighStone,land.Mountainous(item.Rock.Position.X,item.Rock.Position.Y)));
                // A negative last value marks a rock that stands in a face, off the damp ground.
                var own=new Color(roll.Unit(),roll.Unit(),roll.Unit(),.01f+.99f*roll.Unit());
                if(item.Rock.InFace && item.Rock.Solid)own.A=-own.A;
                mesh.SetInstanceCustomData(i,own);
            }
            float range=kind switch{RockKind.Stone=>38,RockKind.Cobble=>66,_=>0};
            AddChild(new MultiMeshInstance3D{Multimesh=mesh,Name=$"{kind}_{shape}",
                CastShadow=kind==RockKind.Stone?GeometryInstance3D.ShadowCastingSetting.Off:GeometryInstance3D.ShadowCastingSetting.On,
                VisibilityRangeEnd=range,VisibilityRangeEndMargin=range>0?4:0});
        }
    }

    // A rock large enough to hide something on the ground beside it.
    internal bool Stony(float x,float z,float radius)
    {
        if(_sections!=null)
        {
            var min=Coast.TileAt(new(x-radius-1,z-radius-1));
            var max=Coast.TileAt(new(x+radius+1,z+radius+1));
            for(int j=min.Y;j<=max.Y;j++)
            for(int i=min.X;i<=max.X;i++)
                if(_sections.TryGetValue(new(i,j),out var section) && section.Stony(x,z,radius))return true;
            return false;
        }
        foreach(var item in _rocks)
            if(item.Rock.Kind==RockKind.Cobble && item.Rock.Position.DistanceTo(new(x,z))<radius+item.Rock.Reach)return true;
        return false;
    }

    // A floor or a wall never sits on a boulder, but it may cover loose rock.
    void CoverRocks(Site site,int delta)
    {
        foreach(var item in _rocks)
        {
            if(item.Rock.Solid || !site.Near(item.Rock.Position,item.Rock.Reach))continue;
            item.Covers+=delta;
            item.Show();
        }
    }

    void MoveRocks(Vector2 center,float radius,Func<Vector3,bool> affected)
    {
        foreach(var item in _rocks)
        {
            if(item.Raked)continue;
            var at=item.Rock.Position;
            float reach=item.Rock.Solid?item.Rock.Reach:0;
            if(affected!=null)
            {
                bool touched=affected(item.Pose.Origin);
                for(int i=0;i<8 && item.Rock.Solid && !touched;i++)
                    touched=affected(item.Pose.Origin+Radial(i*Tau/8)*reach*.8f);
                if(!touched)continue;
            }
            else if(center.DistanceTo(at)>radius+(item.Rock.Solid?reach+1.42f:.25f))continue;
            if(item.Rock.Solid)Seat(item);
            else {item.Raked=true;item.Show();}
        }
    }
}
