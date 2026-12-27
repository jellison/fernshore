using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

public partial class Expedition
{
    public async Task<int> CheckContinents()
    {
        if(!IsTesting)throw new InvalidOperationException();
        int checks=0;
        void Check(bool ok,string message){Expect(ok,message);checks++;}
        void MoveTo(Vector2 p){
            Walker.Position=Arriving(p);
            Walker.Velocity=Vector3.Zero;
            StreamWorld(true);
        }

        bool shooting=!string.IsNullOrEmpty(OS.GetEnvironment("FERNSHORE_CONTINENT_SHOTS"));
        if(shooting)RenderingServer.RenderLoopEnabled=false;
        Rebuild(11209,true,"Sound");
        SetPause(false);
        var start=Land.Landing;
        var direction=Flat(Facing);
        int initial=Land.Loaded.Count();
        // Survey the actual generator without building the intervening world.
        Vector2 shore=default;
        float shortest=float.PositiveInfinity;
        bool surrounded=true;
        for(int j=0;j<64;j++){
            var dir=Vector2.FromAngle(j*Mathf.Tau/64);
            int r=0;
            for(;r<4200;r+=4){
                var p=start+dir*r;
                if(Land.DistantHeight((int)p.X,(int)p.Y)<-.55f)break;
            }
            if(r>=4200)surrounded=false;
            if(r<shortest){shore=start+dir*r;shortest=r;}
        }
        GD.Print($"SHORE seed={Seed} landing={start} deep={shore} distance={shortest} bearing={BearingTo(shore)}");
        Check(surrounded && shortest>14 && shortest<=40 && !Dry(shore) &&
            Land.BiomeAt((int)start.X,(int)start.Y)==Coast.Biome.Woodland && Land.BiomeAt((int)shore.X,(int)shore.Y)==Coast.Biome.Ocean,
            "Dry woodland starts beside the shore and every bearing reaches sea");
        int crossings=0;
        bool sea=false;
        for(int x=-20*Coast.Region;x<20*Coast.Region;x+=47){
            float h=Land.DistantHeight(x,-6321);
            if(h<-5)sea=true;
            if(sea && h>2){crossings++;sea=false;}
        }
        Check(crossings>10 && initial<=81 && Land.Loaded.Count()==initial && Land.CaptureEdits().Count==0,
            "Distant ocean crossings in both directions allocate no terrain or save records");

        // Walk straight ahead from the original camera, without steering.
        await Step(5);
        var waterline=Enumerable.Range(1,40).Select(i=>start+direction*i).First(p=>Land.Height(p.X,p.Y)<=0);
        await ContinentPictures(waterline,direction);
        Input.ActionPress("walk_w");await Step(600);Input.ActionRelease("walk_w");await Step(4);
        float depth=-Land.Height(Walker.Position.X,Walker.Position.Z);
        Check(depth>0 && depth<.55f && Walker.IsOnFloor() && Flat(Walker.Position).DistanceTo(waterline)<6,
            "Walking straight from spawn reaches the shallows and stops before deep water");

        // Cross the old boundary and a negative tile seam using live inputs.
        // Where the coast lies depends on the seed, so look along the whole edge.
        var from=new[]{128,-32,-192,288,-352,448}.SelectMany(middle=>{
            MoveTo(new(-106,middle));
            return Enumerable.Range(middle-80,160).Select(z=>new Vector2(-106,z))
                .Where(p=>ClearStride(p,p+Vector2.Left*26,null,.55f) && !Trees.Blocked(p.X,p.Y,.55f)).Take(1).ToArray();
        }).First();
        MoveTo(from);await Step(5);
        await Walk(from+Vector2.Left*19);
        await Walk(from+Vector2.Left*26);
        Check(Walker.IsOnFloor() && Walker.Position.X < -128 && Land.Loaded.Contains(new(-9,Coast.TileAt(from).Y)),
            "Walking past the old map edge streams ahead across a negative tile boundary");

        var oldView=Coast.TileAt(from+Vector2.Left*90);
        Check(Land.Loaded.Contains(oldView),"The camera has terrain beyond the crossed boundary");

        // Visit another continent directly. There is deliberately no sailing.
        var far=Enumerable.Range(0,1024).Select(i=>new Vector2(-24000+i%32*192,-15968+i/32*192))
            .First(p=>Land.DistantHeight((int)p.X,(int)p.Y)>6);
        var key=Coast.TileAt(far);
        MoveTo(far);await Step(3);
        Check(Land.Loaded.Count()<=180 && !Land.Loaded.Contains(oldView) &&
            herd.All(b=>Land.Loaded.Contains(Coast.TileAt(b.Pos))) && hunters.All(s=>Land.Loaded.Contains(Coast.TileAt(s.Pos))) && Walker.IsOnFloor(),
            "A distant arrival drops the former view and preserves footing for nearby wildlife");
        bool[] Trunks()=>Enumerable.Range(0,1024).Select(i=>Trees.Blocked(far.X+i%32,far.Y+i/32,.68f)).ToArray();
        var trees=Trunks();
        var patch=_forage.Where(pair=>pair.Key.DistanceTo(key)<2).SelectMany(pair=>pair.Value)
            .First(q=>q.Spot.Kind is not ("poppy" or "timber")).Spot;
        var supplyKey=Coast.TileAt(Xz(patch));
        MoveTo(Xz(patch));await Step(3);
        Check(KitAction(me,new Operation("gather",patch.Id),out _)==null && !Harvestable(patch),
            "A regenerated woodland supply can be collected far outside the starting area");
        float target=Land.Height(far.X,far.Y)+.4f;
        ShapeLand(new(far.X,far.Y,target));
        var site=Stock.Snap(far+Vector2.Right,false,Piece.Chest);
        Check(Stock.Exchange(site.Cost) && Stock.Place(site)!=null && RecordFormat.Valid(Snapshot(true)),
            "A four-tile leveling stroke and chest on distant ground make a valid world");
        var save=RecordFormat.Decode<DiskWorld>(RecordFormat.Encode(DiskImage()));
        MoveTo(start);await Step(2);
        Check(!Land.Loaded.Contains(key) && !_forage.ContainsKey(key) && !Trees.Blocked(far.X,far.Y,32)
            && Land.Height(far.X,far.Y)==target,"Eviction releases terrain, supplies and tree collisions and retains edits");
        MoveTo(Xz(patch));await Step(3);
        bool Restored()=>Trunks().SequenceEqual(trees) && _forage[supplyKey].Any(q=>q.Spot==patch && !q.Art.Gatherable)
            && Stock.Parts.Single().Site==site && Land.Height(far.X-.5f,far.Y-.5f)==target
            && Land.Height(far.X+.5f,far.Y+.5f)==target && Walker.IsOnFloor();
        Check(Restored(),"Revisiting restores the same trunks, depleted supply, building and shared heights");
        Rebuild(save.State);
        Check(!Land.Loaded.Any(),"Reopening skips the original spawn tiles before restoring the live positions");
        LoadDisk(save);await Step(4);
        Check(Restored() && Flat(Walker.Position).DistanceTo(Xz(patch))<.5f && RecordFormat.Valid(Snapshot(true)),
            "A distant player, build and harvest reload with the versioned terrain");
        Seconds+=CoastKit.Regrow+1;
        RefreshVisibility();
        Check(_forage[supplyKey].Any(q=>q.Spot==patch && q.Art.Gatherable),"The remote supply returns only after its normal deadline");

        // Trunk numbers must survive both unloading and a changed load order.
        Trees.NearbyTrees(Walker.Position,36,nearbyTrees);
        long trunk=nearbyTrees.OrderBy(i=>Trees.TreePose(i).Origin.DistanceTo(Walker.Position))
            .First(i=>Flat(Trees.TreePose(i).Origin).DistanceTo(far)>8);
        var tree=ForestTree(trunk);
        // Stand on whichever side has room. The ground may drop away on some.
        var stance=Enumerable.Range(0,16).Select(i=>Xz(tree)+Vector2.Down.Rotated(i*Mathf.Tau/16)*1.7f)
            .First(p=>ClearFor(me,p,.5f) && !Land.Steep(p,.5f) && Math.Abs(Land.Height(p.X,p.Y)-Land.Height(tree.X,tree.Z))<.6f);
        MoveTo(stance);await Step(3);
        await AimAt(Surface(Xz(tree),1));
        Check(plant?.Id==tree.Id,"A distant Alderfall tree is selectable by its persistent ID");
        me.Bag["axe"]=1;BindSlot(6,"axe");SelectSlot(6);
        var chop=new Operation("chop",tree.Id);
        Check(KitAction(me,chop,out _)==null && KitAction(me,chop,out _)==null,"The axe hits a streamed trunk");
        MoveTo(start);
        Check(!Trees.HasTree(trunk) && KitAction(me,chop,out _)!=null,"Unloaded trunks are outside gathering range");
        MoveTo(stance);await Step(3);
        Check(ForestTree(trunk)==(tree with {Cuts=2}) && KitAction(me,chop,out _)==null &&
            KitAction(me,chop,out _)==null && !Trees.Blocked(tree.X,tree.Z,.01f),
            "A half-cut tree survives streaming and falls on the fourth hit");
        var clearing=RecordFormat.Decode<DiskWorld>(RecordFormat.Encode(DiskImage()));
        Rebuild(clearing.State);LoadDisk(clearing);await Step(3);
        Check(Trees.HasTree(trunk) && !Trees.Blocked(tree.X,tree.Z,.01f) && KitAction(me,chop,out _)!=null &&
            RecordFormat.Valid(Snapshot(true)),"A saved clearing stays open and pays no duplicate timber");

        Check(!RecordFormat.Valid(save.State with {WorldName=null}) && !RecordFormat.Valid(save.State with {Version=RecordFormat.Version-1}),
            "The practice coast rejects continental coordinates and no world opens under an older format");
        if(shooting)RenderingServer.RenderLoopEnabled=true;
        return checks;
    }
}
