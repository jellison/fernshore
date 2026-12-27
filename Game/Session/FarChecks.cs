using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

// What stands in the distance is what one finds there. A headless run draws nothing, so
// this looks at the shapes and trees that would be drawn.
public partial class Coast
{
    internal sealed partial class FarLand
    {
        internal int Squares=>_nodes.Count;
        internal int Trees=>_nodes.Values.Sum(n=>n.Drawn?.Land.Visible==true?(n.Wood?.Count??0):0);
        /// <summary>The nearest place without ground, as far as the squares can tell.</summary>
        internal float Gap(Vector2 p)=>_nodes.Where(n=>n.Key.Level==Coarsest && n.Value.Drawn==null).Select(n=>n.Key.Away(p)).DefaultIfEmpty(float.PositiveInfinity).Min();

        /// <summary>How high the distance is drawn at a place, and whether it knows the
        /// ramps there. Bends are left out.</summary>
        internal float? HeightSeen(float x,float z,out int spacing,out bool exact)
        {
            spacing=0;exact=false;
            if(SquareAt(TileAt(new(x,z))) is not {} node)return null;
            spacing=node.Key.Step;exact=node.Ground.Exact;
            return HeightIn(node.Key,node.Ground,x,z);
        }
        /// <summary>The tree drawn on a spot at this moment.</summary>
        internal Transform3D? TreeSeen(Vector2I tile,int slot)
        {
            if(SquareAt(tile) is not {Wood:not null} node || !Find(node,tile,slot,out int at,out var tree))return null;
            var key=node.Key;
            // A headless run keeps no instances. Go by what they are filled from.
            if(DisplayServer.GetName()=="headless")
                return (_felled.GetValueOrDefault(tile)>>slot&1)!=0?null:new(Basis.FromScale(Vector3.One*tree.Size),new(tree.X,Rooted(tree),tree.Z));
            var pose=node.Wood.Mesh.GetInstanceTransform(at);
            pose.Origin+=new Vector3(key.Corner.X,0,key.Corner.Y);
            return pose.Basis.Y.Y>0?pose:null;
        }
        /// <summary>Tiles around the player that nothing shows, neither in detail nor as
        /// distance, trees that both or neither of the two show, and squares that are drawn
        /// where others have taken their place.</summary>
        internal int Missing()
        {
            int missing=0;
            for(int z=-Near-1;z<=Near+1;z++)
            for(int x=-Near-1;x<=Near+1;x++)
            {
                var tile=_center+new Vector2I(x,z);
                bool here=_land._chunks.TryGetValue(tile,out var chunk) && chunk.Draw.Visible;
                int n=2*((tile.Y&MaskSide-1)*MaskSide+(tile.X&MaskSide-1));
                if(here!=(_marked[n]>0))missing++;
                bool afar=SquareAt(tile)?.Drawn.Land is {Visible:true,Layers:not 0};
                if(!here && !afar)missing++;
            }
            int seas=0;
            foreach(var node in _nodes.Values)
            {
                if(node.Drawn==null)continue;
                if(node.Drawn.Land.Visible!=(node.Seen==_look))missing++;
                else if(node.Seen==_look && Shared(node) && node.Drawn.Land.Layers==0)seas++;
                // The marks repeat, so tiles this far from its other end are cut out twice.
                else if(node.Edge && Wraps(node.Key))missing++;
                // Without the right paint its trees would stand among the detailed ones.
                else if(node.Seen==_look && node.Wood!=null && node.Drawn.Trees.MaterialOverride!=LeavesOf(node.Key.Level,node.Edge))missing++;
            }
            // Whatever leaves its water to the batch has to be in it.
            return missing+Math.Abs(seas-_sea.Multimesh.VisibleInstanceCount);
        }
        bool Wraps(Key key)
        {
            var first=key.Corner/Tile;
            var last=first+Vector2I.One*(key.Size/Tile-1);
            return _tiles.Any(t=>Math.Max(Math.Max(t.X-first.X,last.X-t.X),Math.Max(t.Y-first.Y,last.Y-t.Y))>=MaskSide);
        }
        /// <summary>The largest step along the edge of the detailed tiles that nothing
        /// closes, and the largest step there is.</summary>
        internal (float Open,float Step,int Points) Seam()
        {
            var skirt=new Dictionary<(float,float),List<(float Low,float High)>>();
            if(_skirt.Mesh is ArrayMesh sewn)
            {
                using var arrays=sewn.SurfaceGetArrays(0);
                var points=(Vector3[])arrays[(int)Mesh.ArrayType.Vertex];
                for(int n=0;n<points.Length;n+=2)
                {
                    var at=(points[n].X,points[n].Z);
                    if(!skirt.TryGetValue(at,out var spans))skirt[at]=spans=new();
                    spans.Add((points[n+1].Y,points[n].Y));
                }
            }
            float open=0,step=0;int count=0;
            foreach(var tile in _tiles)
            for(int side=0;side<4;side++)
            {
                if(_tiles.Contains(tile+Sides[side]) || SquareAt(tile+Sides[side]) is not {} square)continue;
                foreach(var p in _land._chunks[tile].Rims[side].Points)
                {
                    float near=Math.Max(0,p.Y),far=Math.Max(0,HeightIn(square.Key,square.Ground,p.X,p.Z));
                    if(near+far==0)continue;
                    count++;
                    step=Math.Max(step,Math.Abs(near-far));
                    float left=near-far;
                    if(skirt.TryGetValue((p.X,p.Z),out var spans))
                        left=spans.Min(s=>Math.Max(s.Low-Math.Min(near,far),Math.Max(near,far)-s.High));
                    open=Math.Max(open,Math.Abs(Math.Max(0,left)));
                }
            }
            return (open,step,count);
        }
        /// <summary>Edges where a square meets a coarser one before it has taken on its shape.</summary>
        internal int Torn()
        {
            int torn=0;
            foreach(var node in _shown)
            {
                var key=node.Key;
                if(key.Level==Coarsest)continue;
                var parent=key.Parent;
                foreach(var side in Sides)
                {
                    var beyond=new Key(key.Level,key.X+side.X,key.Z+side.Y);
                    if(beyond.Parent==parent || SquareAt(beyond.Corner/Tile) is not {Key:var other} next || other.Level<=key.Level)continue;
                    // The sea is level, whatever the spacing. Anything above it would stand open.
                    if(next.Ground.Sea)
                    {
                        int cells=key.Cells,row=cells+1;
                        for(int n=0;n<=cells;n++)
                            if(node.Ground.Heights[side.X!=0?n*row+(side.X>0?cells:0):(side.Y>0?cells:0)*row+n]>0){torn++;break;}
                        continue;
                    }
                    if(other.Level>key.Level+1){torn++;continue;}
                    var a=(Vector2)key.Corner+(side.X>0?new Vector2(key.Size,0):side.Y>0?new Vector2(0,key.Size):default);
                    var b=a+(side.X!=0?new Vector2(0,key.Size):new Vector2(key.Size,0));
                    if(_eye.DistanceTo(_eye.Clamp(a,b))<Range[key.Level])torn++;
                }
            }
            return torn;
        }
    }
}

public partial class Expedition
{
    public async Task<int> CheckFar(bool sample=false)
    {
        if(!IsTesting)throw new InvalidOperationException();
        int checks=0;
        void Check(bool ok,string message){Expect(ok,message);checks++;}
        Watched=true;
        try
        {
            foreach(int seed in sample?new[]{11209}:new[]{11209,417})
            {
                int waits=Coast.Waits;
                Rebuild(seed,true,"Far",weights:Mix(50,50));
                SetPause(false);
                Check(Land.Far.Gap(Flat(Walker.Position))>=6000 && Land.Far.Missing()==0 && Coast.Waits==waits,
                    $"World {seed} opens with ground out to 6 km and without waiting for a land");
                await SeeFar();
                CheckLikeness(sample,Check);
                await CheckChanges(Check);
                await CheckTravel(sample,Check);
            }
            Rebuild(417);await Step(2);
            Check(Land.Far==null && !Land.Continental && Camera.Far<Haze.View && Land.GetChildren().Any(n=>n.Name=="FarLand")==false,
                "The classic coast keeps its own horizon");
        }
        finally{Watched=false;}
        return checks;
    }
    // Workers need real time, whatever the clock of the game says.
    async Task SeeFar()
    {
        ulong limit=Time.GetTicksMsec()+60000;
        do{await Step(2);OS.DelayMsec(2);}while(!Land.Far.Settled && Time.GetTicksMsec()<limit);
        Expect(Land.Far.Settled,"The distance is complete");
    }

    // Compare what is drawn from here with what a visitor finds.
    void CheckLikeness(bool sample,Action<bool,string> check)
    {
        var eye=Flat(Walker.Position);
        var ground=new Coast.Survey(Land);
        int[] all=new int[2],wrong=new int[2];
        float off=0;
        var home=Coast.TileAt(eye);
        int reach=sample?44:62;
        for(int z=-reach;z<=reach;z++)
        for(int x=-reach;x<=reach;x++)
        {
            // Every tile close by and a share of the rest.
            int away=Math.Max(Math.Abs(x),Math.Abs(z));
            if((x*7+z*13&(away<12?1:sample?31:7))!=0)continue;
            var tile=home+new Vector2I(x,z);
            float d=(((Vector2)tile+Vector2.One*.5f)*Coast.Tile).DistanceTo(eye);
            if(d>1900 || !Land.Ready((Vector2)tile*Coast.Tile,Coast.Tile*2))continue;
            var real=new Coast.Survey(Land,tile);
            int far=d<1000?0:1;
            for(int slot=0;slot<Flora.TreeSlots;slot++)
            {
                Flora.Trunk? grown=Trees.TreeAt(tile,slot,real,out var tree)?tree:null;
                var seen=Land.Far.TreeSeen(tile,slot);
                if(grown==null && seen==null)continue;
                all[far]++;
                if(grown==null || seen is not {} pose || Flat(pose.Origin).DistanceTo(new(tree.X,tree.Z))>.05f){wrong[far]++;continue;}
                off=Math.Max(off,Math.Abs(pose.Origin.Y-tree.Y));
            }
        }
        check(all[0]>500 && all[1]>200 && wrong[0]<=.01*all[0] && wrong[1]<=.05*all[1] && off<.1f,
            $"Of {all[0]} trees within 1 km {wrong[0]} differ from the ones that stand there, and {wrong[1]} of {all[1]} farther out. They stand within {off:0.00} m of the ground");

        // Away from the faces the two grounds are the same. A face may lie a little to the side.
        var rows=new Dictionary<int,List<float>>();
        int ramps=0,known=0;
        var dice=new Random(5);
        for(int n=0;n<60000;n++)
        {
            var p=eye+Vector2.FromAngle(dice.NextSingle()*Mathf.Tau)*(180+dice.NextSingle()*1700);
            if(!Land.Ready(p,40) || Land.Far.HeightSeen(p.X,p.Y,out int spacing,out bool exact) is not {} seen)continue;
            float real=ground.Height(p.X,p.Y);
            if(real<0)continue;
            if(!rows.TryGetValue(spacing,out var row))rows[spacing]=row=new();
            row.Add(Math.Abs(seen-real));
            float bare=Land.DistantHeight((int)MathF.Round(p.X),(int)MathF.Round(p.Y));
            if(Math.Abs(bare-real)<3)continue;
            // A ramp or a cut. Drawn without the plan of the land it would be missing. A
            // narrow one drowns in the widest spacing.
            ramps++;
            if(exact && Math.Abs(seen-real)<Math.Abs(bare-seen))known++;
        }
        foreach(var row in rows.Values)row.Sort();
        float At(int spacing,float share)=>rows[spacing][(int)(share*(rows[spacing].Count-1))];
        check(rows.Keys.Order().Take(3).SequenceEqual(new[]{4,8,16}) && At(4,.5f)<.1f && At(8,.5f)<.2f && At(16,.5f)<1.2f && At(4,.95f)<2.5f && At(8,.95f)<5 && At(16,.95f)<9,
            $"Distant ground lies where the ground is: half of it within {At(4,.5f):0.00}, {At(8,.5f):0.00} and {At(16,.5f):0.00} m at 4, 8 and 16 m spacing, 95 % within {At(4,.95f):0.0}, {At(8,.95f):0.0} and {At(16,.95f):0.0} m");
        check(ramps>50 && known>.75*ramps,$"Ramps show in the distance once a land is planned: {known} of {ramps} spots");
    }

    // Felled trees and hoe work show from afar, also those a guest only hears of.
    async Task CheckChanges(Action<bool,string> check)
    {
        var start=Flat(Walker.Position);
        (long Id,Flora.Trunk Tree,Vector2I Tile) Lone(int from)
        {
            for(int n=from;n<4000;n++)
            {
                var tile=Coast.TileAt(start-Land.Seaward*(260+n%40*8)+Land.Seaward.Orthogonal()*(n/40*8-60));
                for(int slot=0;slot<Flora.TreeSlots;slot++)
                    if(Land.Far.TreeSeen(tile,slot)!=null && Trees.TreeAt(tile,slot,new Coast.Survey(Land,tile),out var tree))return (Flora.TreeId(tile,slot),tree,tile);
            }
            throw new InvalidOperationException("No tree in the distance");
        }
        Vector2 Open(int from)
        {
            for(int n=from;n<4000;n++)
            {
                var p=(start-Land.Seaward*(230+n%25*4)+Land.Seaward.Orthogonal()*(n/25*4-60)).Floor();
                float h=Land.DistantHeight((int)p.X,(int)p.Y);
                if(h>4 && Enumerable.Range(0,8).All(k=>{var q=p+Vector2.FromAngle(k*Mathf.Tau/8)*8;return Math.Abs(Land.DistantHeight((int)q.X,(int)q.Y)-h)<1.2f;}))return p;
            }
            throw new InvalidOperationException("No level spot in the distance");
        }
        int Slot(long id)=>(int)(id&31);
        bool Stands((long Id,Flora.Trunk Tree,Vector2I Tile) t)=>Land.Far.TreeSeen(t.Tile,Slot(t.Id))!=null;
        float Seen(Vector2 p)=>Land.Far.HeightSeen(p.X,p.Y,out _,out _)!.Value;

        // The host levels a mound and fells a tree somewhere else on the map.
        var tree=Lone(0);var spot=Open(0);
        float before=Seen(spot);
        void Fell((long Id,Flora.Trunk Tree,Vector2I Tile) t,int hits)
        {
            var cuts=new Dictionary<long,int>(field.Cuts){[t.Id]=hits};
            ProcessHost(RecordFormat.Decode<Packet>(RecordFormat.Encode(new Packet("edit",Change:new Edit(Revision+1,Field:field with{Cuts=cuts})))));
        }
        bool stood=Stands(tree);
        Fell(tree,4);
        bool down=!Stands(tree);
        ReceiveStroke(new(spot.X,spot.Y,before+3));
        await SeeFar();
        float raised=Seen(spot)-before;
        check(stood && down && raised is >.5f and <3.2f,$"A guest sees a tree fall and a mound rise {raised:0.0} m high {spot.DistanceTo(start):0} m away");

        // Everything is drawn again from the saved world.
        var saved=RecordFormat.Decode<DiskWorld>(RecordFormat.Encode(DiskImage()));
        Rebuild(saved.State);LoadDisk(saved);SetPause(false);
        bool gone=!Stands(tree);
        await SeeFar();
        check(gone && !Stands(tree) && Math.Abs(Seen(spot)-before-raised)<.01f,"Both are there when the world is opened again");
        Fell(tree,1);
        ReceiveStroke(new(spot.X,spot.Y,before));
        await SeeFar();
        check(Stands(tree) && Math.Abs(Seen(spot)-before)<.6f,"The tree and the ground also come back");
    }

    // Fly and walk in real time, because that is what the workers have to keep up with.
    async Task CheckTravel(bool sample,Action<bool,string> check)
    {
        int waits=Coast.Waits,torn=0,missing=0,most=0,looked=0;
        float open=0,step=0,gap=float.PositiveInfinity;
        var work=new List<double>();
        // How long the distance kept the main thread since the last time somebody asked.
        string Work()
        {
            work.Sort();
            string text=$"The distance takes {work.Average():0.00} ms a tick, {work[(int)(.999*work.Count)]:0.0} ms in one of a thousand, at most {work[^1]:0.0} ms";
            work.Clear();
            return text;
        }
        async Task Go(int count)
        {
            var clock=System.Diagnostics.Stopwatch.StartNew();
            for(int n=1;n<=count;n++)
            {
                await Step();
                work.Add(Land.Far.LastWork);
                if(n%10==0)
                {
                    looked++;
                    var seam=Land.Far.Seam();
                    open=Math.Max(open,seam.Open);step=Math.Max(step,seam.Step);
                    if(Land.Far.Torn()>0)torn++;
                    missing+=Land.Far.Missing();
                    most=Math.Max(most,Land.Far.Squares);
                    gap=Math.Min(gap,Land.Far.Gap(Flat(Walker.Position)));
                }
                int spare=(int)(n*1000L/60-clock.ElapsedMilliseconds);
                if(spare>0)OS.DelayMsec(spare);
            }
        }
        // Until it is done, and round whatever is in the way. Returns how far that was.
        async Task<float> Walk(int seconds,Func<bool> done=null)
        {
            float far=0;
            Input.ActionPress("run");Input.ActionPress("walk_w");
            for(int n=0;n<seconds && done?.Invoke()!=true;n++)
            {
                var last=Flat(Walker.Position);
                await Go(60);
                float moved=Flat(Walker.Position).DistanceTo(last);
                far+=moved;
                if(moved<4)yaw+=2.2f;
            }
            Input.ActionRelease("run");Input.ActionRelease("walk_w");
            return far;
        }
        if(!sample)
        {
            // Along the beach, where nothing stands in the way for long.
            yaw=MathF.Atan2(-Land.Seaward.Y,Land.Seaward.X);
            float far=await Walk(25);
            check(missing==0 && open==0 && torn==0 && Coast.Waits==waits,$"Walking {far:0} m opens nothing between near and far. {Work()}");

            // To a shore across from a land that nobody has planned, until that is done and
            // drawn. Its ramps and trees appear, and every square there is drawn again.
            var (shore,beyond)=Brink();
            Walker.Position=Surface(shore,.1f);
            await Step(3);
            bool news=!Land.Ready(beyond);
            // Along the water, not into it.
            yaw=MathF.Atan2(beyond.Y-shore.Y,shore.X-beyond.X);
            work.Clear();
            far=await Walk(60,()=>Land.Ready(beyond) && Land.Far.Settled);
            Land.Far.HeightSeen(beyond.X,beyond.Y,out _,out bool exact);
            check(news && Land.Ready(beyond) && exact && missing==0 && open==0 && Coast.Waits==waits,
                $"A new land {shore.DistanceTo(beyond):0} m across the water is planned and drawn during a walk of {far:0} m. {Work()}");
        }
        Tap(Key.F3);
        await Step();
        Walker.Position=Walker.Position with{Y=150};
        yaw=MathF.Atan2(Land.Seaward.X,Land.Seaward.Y);
        var from=Flat(Walker.Position);
        work.Clear();torn=looked=0;
        Input.ActionPress("run");Input.ActionPress("walk_w");
        await Go(sample?360:60*45);
        Input.ActionRelease("run");Input.ActionRelease("walk_w");
        double mean=work.Average();
        check(missing==0 && open==0 && step>0,$"Flying {Flat(Walker.Position).DistanceTo(from):0} m at 96 m/s leaves no opening between near and far. The largest step of {step:0.0} m is closed");
        check(gap>=5000 && torn<=looked/20,$"There is always ground out to 5 km, and distant squares fit together in all but {torn} of {looked} looks");
        check(Coast.Waits==waits && mean<1 && most<620,$"{Work()}. It holds at most {most} squares, and no land is waited for");
        // From a summit or in the air, looking down.
        await SeeFar();
        var settled=Land.Far.Seam();
        check(Land.Far.Torn()==0 && settled.Open==0 && Land.Far.Missing()==0,"Once there, everything fits together");
    }
    // A shore, and the first dry place across the water that lies on a land nobody has
    // planned yet. The lands around the landing are planned as soon as a world opens, so
    // this may have to look from one of those.
    (Vector2 Shore,Vector2 Beyond) Brink()
    {
        (Vector2,Vector2) best=default;
        float least=1900;
        var from=new Queue<Vector2>(new[]{Land.Landing});
        var seen=new HashSet<Vector2I>();
        while(from.TryDequeue(out var middle))
            for(int k=0;k<96;k++)
            {
                var dir=Vector2.FromAngle(k*Mathf.Tau/96);
                Vector2? shore=null;
                Vector2I? home=null;
                for(float d=0;d<6000;d+=16)
                {
                    var p=middle+dir*d;
                    if(Land.DistantHeight((int)p.X,(int)p.Y)<1.5f)continue;
                    var land=Land.LandAt((int)p.X,(int)p.Y);
                    home??=land;
                    if(land==home){shore=p;continue;}
                    if(Land.Ready(p)){if(land is {} next && seen.Add(next))from.Enqueue(Land.Bounds(next).GetCenter());}
                    else if(shore is {} here && here.DistanceTo(p)<least && Land.Ready(here)){best=(here,p);least=here.DistanceTo(p);}
                    break;
                }
            }
        Expect(least<1900,"Another land lies across the water");
        return best;
    }
}
