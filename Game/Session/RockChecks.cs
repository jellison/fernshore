using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

public partial class Expedition
{
    // Trunks and boulders of the practice coast, as every existing save has them.
    const ulong CoastSolids=0xd17b070a16e4e077;
    // The ground, trunks and rocks of three continents, down to the last bit. A
    // host and its guests each work these out from the seed, on different
    // machines. Once worlds of this format are out, this number must not change.
    // Every ramp of the land is in it, wherever it lies, because one that came out
    // differently would move all those planned after it.
    const ulong ContinentGround=0x471975be5d51da78;
    // The same seeds at even weights. Two of the three start on another beach, away
    // from the mountains, so other tiles are read, and all of them from another origin.
    // The tops of their mountains are in it too, and a place where the biomes meet.
    const ulong SharedGround=0xcc00f22347f4a451;
    ulong SeededGround(IEnumerable<int> seeds,Dictionary<Coast.Biome,int> weights)
    {
        ulong hash=14695981039346656037;
        void Add(float v)=>hash=(hash^(uint)BitConverter.SingleToInt32Bits(v))*1099511628211;
        foreach(int seed in seeds)
        {
            Rebuild(seed,true,"Quarry",weights:weights);
            var middle=Coast.TileAt(Land.Landing-Land.Seaward*120);
            Add(Land.Landing.X);Add(Land.Landing.Y);
            // And every mountain top, with the cliffs below it.
            var tops=Land.HeightsOf(Land.Home).Mountains;
            foreach(var top in tops){Add(top.Green.X);Add(top.Green.Y);Add(top.Height);}
            // Down from the first top toward the start to where the woods begin.
            var border=new List<Vector2>();
            if(tops.Length>0)
            {
                var p=tops[0].Green;var way=p.DirectionTo(Land.Landing);
                while(Land.BiomeAt((int)p.X,(int)p.Y)==Coast.Biome.Mountains)p+=way*4;
                border.Add(p);
            }
            foreach(var key in (from z in Enumerable.Range(-4,9) from x in Enumerable.Range(-4,9) select middle+new Vector2I(x,z))
                .Concat(from top in tops from z in Enumerable.Range(-2,5) from x in Enumerable.Range(-2,5) select Coast.TileAt(top.Green)+new Vector2I(x,z))
                .Concat(from p in border from z in Enumerable.Range(-2,5) from x in Enumerable.Range(-2,5) select Coast.TileAt(p)+new Vector2I(x,z)))
            {
                var ground=new Coast.Survey(Land,key);
                for(int j=0;j<Coast.Tile;j++)for(int i=0;i<Coast.Tile;i++)Add(ground[key.X*Coast.Tile+i,key.Y*Coast.Tile+j]);
                foreach(var o in Trees.SolidsIn(key,seed,ground)){Add(o.X);Add(o.Y);Add(o.Z);}
                // A save knows a tree by its spot. The distance asks for it without the tile.
                foreach(var view in new[]{ground,Coast.Survey.Glance(Land,key)})
                    for(int slot=0;slot<Flora.TreeSlots;slot++)
                        if(Trees.TreeAt(key,slot,view,out var t)){Add(slot);Add(t.Kind);Add(t.X);Add(t.Y);Add(t.Z);Add(t.Size);Add(t.Turn);}
            }
            foreach(var ramp in Land.LandformOf(Land.Home).Ramps)
                foreach(var p in ramp.Line){Add(p.X);Add(p.Y);Add(Land.WorldHeight(p.X,p.Y,true));}
            // Loose stones too, in the tiles every world opens with.
            for(int z=-4;z<4;z++)for(int x=-4;x<4;x++)foreach(var r in Trees.RocksIn(new(x,z))){Add(r.Position.X);Add(r.Position.Y);Add(r.Size);Add(r.Yaw);}
        }
        return hash;
    }
    ulong SolidGround()
    {
        ulong hash=14695981039346656037;
        for(int z=-216;z<=216;z++)
        for(int x=-216;x<=216;x++)
            hash=(hash^(Trees.Blocked(x*.5f,z*.5f,.35f)?1u:0u))*1099511628211;
        return hash;
    }

    public async Task<int> CheckRocks()
    {
        if(!IsTesting)throw new InvalidOperationException();
        int checks=0;
        void Check(bool ok,string message){Expect(ok,message);checks++;}
        void MoveTo(Vector2 p){
            Walker.Position=Arriving(p);
            Walker.Velocity=Vector3.Zero;
            StreamWorld(true);
        }

        Rebuild(417);
        ulong coast=SolidGround();
        Check(coast==CoastSolids,$"The practice coast keeps every trunk and boulder ({coast:x16})");

        var dice=new Random(31);
        double off=0;
        for(int i=0;i<20000;i++)
        {
            float a=(dice.NextSingle()-.5f)*60,b=dice.NextSingle(),c=(dice.NextSingle()-.5f)*4;
            foreach(double d in new[]{Steady.Sin(a)-Math.Sin(a),Steady.Cos(a)-Math.Cos(a),Steady.Asin(b)-Math.Asin(b),
                Steady.Atan2(c,a)-Math.Atan2(c,a),Steady.Pow(b,Math.Abs(a))-Math.Pow(b,Math.Abs(a))})off=Math.Max(off,Math.Abs(d));
        }
        ulong ground=SeededGround(new[]{417,-72977,11209},Mix(1,0));
        Check(off<3e-7 && ground==ContinentGround,$"The ground, trunks and rocks of three seeds match the recorded ones to the last bit, as they must on every machine ({ground:x16})");
        ground=SeededGround(new[]{417,-72977,11209},Mix(50,50));
        Check(ground==SharedGround,$"So do the starts and the ground around them where woodland and mountains share the land ({ground:x16})");

        Rebuild(11209,true,"Quarry");
        SetPause(false);
        var start=Land.Landing;
        var inland=start-Land.Seaward*400;
        MoveTo(inland);await Step(3);
        var tiles=Land.Loaded.ToArray();
        var map=tiles.ToDictionary(t=>t,t=>Trees.RocksIn(t).ToArray());
        var rocks=map.Values.SelectMany(r=>r).ToArray();
        var solids=rocks.Where(r=>r.Solid).ToArray();

        Check(rocks.Length>1000 && rocks.Select(r=>r.Id).Distinct().Count()==rocks.Length &&
            map.All(pair=>pair.Value.All(r=>Rock.TileOf(r.Id)==pair.Key && Coast.TileAt(r.Position)==pair.Key &&
                r.Slot<Flora.RockSlots && r.Size>0)),
            "Every rock has its own ID naming the tile it stands in, with a kind, place and size");
        Check(Rock.TileOf(Rock.IdAt(new(-262144,262143),211))==new Vector2I(-262144,262143) &&
            Rock.IdAt(new(-1,0),255)!=Rock.IdAt(new(0,-1),255),
            "Rock IDs hold across the whole coordinate range");

        // Approach the same ground from the far side, then in a new session.
        MoveTo(inland-Land.Seaward*700);await Step(2);
        Check(!tiles.Any(Land.Loaded.Contains),"The first group of tiles has unloaded");
        bool Same()=>map.All(pair=>!Land.Loaded.Contains(pair.Key) || Trees.RocksIn(pair.Key).SequenceEqual(pair.Value));
        MoveTo(inland-Land.Seaward*60);
        Check(Same() && tiles.Count(Land.Loaded.Contains)>40,"Rocks return to the same places after a different loading order");
        Rebuild(8017,true,"Quarry");
        MoveTo(inland);
        Check(!Same(),"Another seed lays its rocks elsewhere");
        Rebuild(11209,true,"Quarry");
        MoveTo(inland);await Step(3);
        Check(Same() && tiles.All(Land.Loaded.Contains),"A new session with the same seed repeats every rock");

        var woods=tiles.Where(t=>{
            var middle=((Vector2)t+Vector2.One*.5f)*Coast.Tile;
            return Land.Height(middle.X,middle.Y)>4 && middle.DistanceTo(start)>60;
        }).ToArray();
        string Tally(RockKind kind)=>$"{woods.Average(t=>map[t].Count(r=>r.Kind==kind)):0.0} {kind}";
        int empty=0,quarters=0;
        foreach(var t in woods)
        for(int q=0;q<4;q++){
            var corner=((Vector2)t+new Vector2(q&1,q>>1)*.5f)*Coast.Tile;
            quarters++;
            if(!map[t].Any(r=>new Rect2(corner,Vector2.One*Coast.Tile*.5f).HasPoint(r.Position)))empty++;
        }
        int bare=woods.Count(t=>!map[t].Any(r=>r.Solid));
        Check(woods.Length>30 && empty==0 && bare<woods.Length*.1f && woods.Average(t=>map[t].Length)>50,
            $"No 16 m square of woodland is without rock. Per 32 m tile: {string.Join(", ",Enum.GetValues<RockKind>().Select(Tally))}");

        // Neither the loose groups nor a tile border may pinch off the way
        // through. Measure between the visible outlines rather than the
        // circles used to place them.
        Vector2[] Outline(Rock r)=>Geometry2D.ConvexHull(Trees.ShapeOf(r).Hull.Select(p=>r.Position+Flat(r.Basis*p)).ToArray());
        float Gap(Vector2[] a,Vector2[] b){
            float gap=float.PositiveInfinity;
            for(int i=1;i<a.Length;i++)for(int j=1;j<b.Length;j++){
                var near=Geometry2D.GetClosestPointsBetweenSegments(a[i-1],a[i],b[j-1],b[j]);
                gap=Math.Min(gap,near[0].DistanceTo(near[1]));
            }
            return gap;
        }
        float need=2*(DinoRadius+.07f),tightest=float.PositiveInfinity,border=float.PositiveInfinity;
        var outlines=solids.Select(r=>(Rock:r,Edge:Outline(r))).ToArray();
        for(int i=0;i<outlines.Length;i++){
            var (rock,edge)=outlines[i];
            for(int j=i+1;j<outlines.Length;j++){
                // Rocks of one face may touch. Nobody passes between them.
                if(rock.InFace && outlines[j].Rock.InFace || outlines[j].Rock.Position.DistanceTo(rock.Position)>9)continue;
                float gap=Gap(edge,outlines[j].Edge);
                tightest=Math.Min(tightest,gap);
                if(Rock.TileOf(rock.Id)!=Rock.TileOf(outlines[j].Rock.Id))border=Math.Min(border,gap);
            }
            Trees.NearbyTrees(Surface(rock.Position),7,nearbyTrees);
            foreach(long id in nearbyTrees){
                var trunk=Flat(Trees.TreePose(id).Origin);
                float girth=.31f*Trees.TreePose(id).Basis.Scale.X;
                float gap=Enumerable.Range(1,edge.Length-1).Min(k=>Geometry2D.GetClosestPointToSegment(trunk,edge[k-1],edge[k]).DistanceTo(trunk))-girth;
                tightest=Math.Min(tightest,gap);
                if(Coast.TileAt(trunk)!=Rock.TileOf(rock.Id))border=Math.Min(border,gap);
            }
        }
        Check(tightest>=need && border>=need && float.IsFinite(border),
            $"A loaded animal fits past every solid rock. The narrowest gap is {tightest:0.00} m, {border:0.00} m across a tile border, and it needs {need:0.00} m");

        // Flood the same footprint the route planner uses over a 160 m square.
        const int side=321;
        var open=new bool[side,side];
        int free=0,reached=0;
        Vector2 At(int x,int z)=>inland+new Vector2(x-side/2,z-side/2)*.5f;
        for(int z=0;z<side;z++)for(int x=0;x<side;x++)
            if(open[x,z]=!Trees.Blocked(At(x,z).X,At(x,z).Y,need*.5f))free++;
        var queue=new Queue<(int X,int Z)>();
        void Enter(int x,int z){
            if(x<0 || z<0 || x>=side || z>=side || !open[x,z])return;
            open[x,z]=false;reached++;queue.Enqueue((x,z));
        }
        void Flood(Action<Vector2> visit){
            while(queue.TryDequeue(out var c)){visit(At(c.X,c.Z));Enter(c.X-1,c.Z);Enter(c.X+1,c.Z);Enter(c.X,c.Z-1);Enter(c.X,c.Z+1);}
        }
        for(int i=0;reached==0;i++)Enter(side/2+i,side/2);
        Flood(_=>{});
        int main=reached,shut=0;
        float half=(side/2-1)*.5f;
        for(int z=0;z<side;z++)for(int x=0;x<side;x++){
            if(!open[x,z])continue;
            int before=reached;
            // Ground that runs off this square joins the rest outside it, and
            // rocks may shut off a piece of the face itself. TerrainChecks
            // covers the way between levels over a far larger area.
            bool outside=false,face=true;
            Enter(x,z);
            Flood(p=>{
                face&=Land.NearFace(p.X,p.Y,.8f);
                outside|=Math.Abs(p.X-inland.X)>half || Math.Abs(p.Y-inland.Y)>half;
            });
            if(!face && !outside)shut=Math.Max(shut,reached-before);
        }
        Check(shut<48 && main>free*.9f && free>side*side*.35f,
            $"Pack-width ground stays in one piece. The largest spot shut in by trunks and rock is {shut*.25f:0} m²");

        // Aim at the middle of each rock through its outermost visible corners.
        // Physics has to stop the ray where the picture does.
        var space=GetWorld3D().DirectSpaceState;
        float error=0;
        bool contained=true;
        foreach(var r in solids.Where(r=>r.Position.DistanceTo(inland)<70)){
            var pose=Trees.RockPose(r).Value;
            var points=Trees.ShapeOf(r).Hull.Select(p=>pose*p).ToArray();
            contained&=points.All(p=>Trees.Blocked(p.X,p.Z,.02f));
            var middle=points.Aggregate((p,q)=>p+q)/points.Length;
            // Another block may cover the corner of one in a face.
            if(!r.InFace)foreach(var way in new[]{Vector3.Up,Vector3.Right,Vector3.Left,Vector3.Forward,Vector3.Back}){
                var corner=points.MaxBy(p=>p.Dot(way));
                // Slightly off the corner. A ray through the exact vertex can slip between two faces.
                var from=corner+(corner-middle)*.5f+new Vector3(.011f,.013f,.007f);
                using var ray=PhysicsRayQueryParameters3D.Create(from,middle,2);
                var hit=space.IntersectRay(ray);
                error=Math.Max(error,hit.Count==0?9:hit["position"].AsVector3().DistanceTo(corner));
            }
        }
        Check(contained && error<.1f,
            $"Collision meets the outermost corners of the visible rock within {error*100:0.0} cm, and routes go around all of it");
        Check(solids.All(r=>r.Size*r.Proportions.Y*Trees.ShapeOf(r).Height>.64f) &&
            rocks.Where(r=>!r.Solid).All(r=>r.Size*r.Proportions.Y*Trees.ShapeOf(r).Height<.41f && !SolidAt(r)),
            "Rocks that stop a player stand above the knee, and those below it do not");
        bool SolidAt(Rock r){
            var p=Surface(r.Position);
            using var ray=PhysicsRayQueryParameters3D.Create(p+Vector3.Up*.7f,p+Vector3.Up*.02f,2);
            // A cobble may lean on a boulder. Only its own middle matters.
            return space.IntersectRay(ray).Count>0 && !Trees.Blocked(r.Position.X,r.Position.Y,.01f);
        }

        bool Allowed(Rock r)=>r.Solid?Trees.Footprint(r).All(c=>Land.RockGround(c.X,c.Y,c.Z,r.Kind)):
            Land.RockGround(r.Position.X,r.Position.Y,r.Reach,r.Kind);
        bool Built(Rock r)=>r.InFace && r.Solid;
        Check(rocks.Where(r=>!Built(r)).All(Allowed),"Every inland rock stands on ground the placement rule allows");
        var built=rocks.Where(Built).ToArray();
        Check(built.Length>40 && built.All(r=>Land.NearFace(r.Position.X,r.Position.Y,r.Reach+.8f) &&
                Outline(r).All(p=>!Land.NearPath(p.X,p.Y,.4f))),
            $"{built.Length} rocks are built into the faces here, and none reaches into a way up");
        // The ground has to cover the underside of each, or it would seem to be
        // stuck onto the face.
        float shown=built.Max(r=>{
            var pose=Trees.RockPose(r).Value;
            var shape=Trees.ShapeOf(r);
            return shape.Hull.Where(p=>p.Y<.1f*shape.Height).Max(p=>(pose*p).Y-Land.Height((pose*p).X,(pose*p).Z));
        });
        Check(shown<.05f,$"None of them hangs on a face with its underside in view. The most open corner is {Math.Max(0,shown):0.00} m off the ground");
        Check(_forage.Values.SelectMany(s=>s).All(s=>!Trees.Stony(s.Spot.X,s.Spot.Z,.3f)),"No supply is buried under a rock");

        // Building. A base needs room, and loose rock must not show through it.
        int pads=0,clear=0;
        for(int z=-60;z<=60;z+=4)for(int x=-60;x<=60;x+=4){
            var p=inland+new Vector2(x,z);
            pads++;
            bool ok=true;
            for(float dz=-3;dz<=3 && ok;dz+=.5f)for(float dx=-3;dx<=3 && ok;dx+=.5f)ok=!Trees.Blocked(p.X+dx,p.Y+dz,.23f);
            if(ok)clear++;
        }
        Check(clear>pads*.06f,$"{100f*clear/pads:0}% of random 6 m squares have no trunk or boulder in them");
        me.Bag["timber"]=8;
        var (loose,site)=rocks.Where(r=>r.Kind==RockKind.Cobble).OrderBy(r=>r.Position.DistanceTo(inland))
            .Select(r=>(r,Stock.Snap(r.Position,false,Piece.Foundation)))
            .First(q=>Stock.Check(q.Item2,99)==null);
        MoveTo(loose.Position+Vector2.Right*4);await Step(2);
        var pose0=Trees.RockPose(loose);
        var part=Stock.Exchange(site.Cost)?Stock.Place(site):null;
        Check(pose0!=null && part!=null && Trees.RockPose(loose)==null,"A foundation can go down over a knee-high rock and hides it");
        Stock.Remove(part);
        Stock.Exchange(-site.Cost);
        Check(Trees.RockPose(loose)==pose0,"Taking the foundation up reveals the same rock");

        // A boulder gives nothing, so nothing may say that it does.
        var plain=solids.Where(r=>!r.InFace && r.Position.DistanceTo(inland)<70).First(r=>{
            Trees.NearbyTrees(Surface(r.Position),9,nearbyTrees);
            return nearbyTrees.Count==0 && !_forage.Values.SelectMany(f=>f).Any(f=>new Vector2(f.Spot.X,f.Spot.Z).DistanceTo(r.Position)<9);
        });
        MoveTo(plain.Position+Vector2.Down*(plain.Reach+1));
        SetCamera(Face(Vector2.Up),-.35f);await Step(4);
        var bag=me.Bag.Sum(i=>i.Value);
        string aimed=Hint;
        Use();await Step(2);
        Check(plant==null && !(aimed+Notice).Contains("Gather") && me.Bag.Sum(i=>i.Value)==bag,
            $"Looking at a boulder offers nothing to gather, and E takes nothing from it (\"{aimed}\", \"{Notice}\")");

        // Leveling moves a boulder with its ground and rakes away loose stone.
        var big=solids.Where(r=>!r.InFace && r.Position.DistanceTo(inland)<60 && Land.Height(r.Position.X,r.Position.Y)>2)
            .First(r=>rocks.Any(q=>!q.Solid && q.Position.DistanceTo(r.Position)<1.8f));
        var small=rocks.First(q=>!q.Solid && q.Position.DistanceTo(big.Position)<1.8f);
        MoveTo(big.Position+Vector2.Right*6);await Step(2);
        float floor=Land.Height(big.Position.X,big.Position.Y)-.6f;
        ShapeLand(new(big.Position.X,big.Position.Y,floor));
        var lowered=Trees.RockPose(big);
        Check(lowered is {} l && l.Origin.Y<=floor+.01f && Trees.RockPose(small)==null,"The hoe lowers a boulder with the ground and clears loose stones");
        var save=RecordFormat.Decode<DiskWorld>(RecordFormat.Encode(DiskImage()));
        Rebuild(save.State);LoadDisk(save);await Step(3);
        Check(Trees.RockPose(big) is {} again && again.IsEqualApprox(lowered.Value) && Trees.RockPose(small)==null && Same(),
            "Reloading keeps the lowered boulder and the cleared ground");

        MoveTo(start);await Step(2);
        var near=Land.Loaded.SelectMany(Trees.RocksIn).ToArray();
        Check(near.Where(r=>r.Kind!=RockKind.Stone).All(r=>!Land.Clear(r.Position.X,r.Position.Y)) &&
            near.Where(r=>r.Solid).All(r=>Enumerable.Range(0,16).All(i=>{
                var p=r.Position+Vector2.FromAngle(i*Mathf.Tau/16)*r.Reach*.8f;
                return !Land.Clear(p.X,p.Y);})) &&
            near.Any(r=>r.Position.DistanceTo(start)<30) && near.All(r=>Land.WorldHeight(r.Position.X,r.Position.Y,true)>.3f),
            "The landing and the walk to the sea stay open, and no rock lies in the water");
        return checks;
    }
}
