using System.Collections.Generic;
using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

public partial class Expedition {
    void PlaceTestAnimal(Beast b,Vector2 at,float angle=0){
        FinishTame(b,"Contented");
        b.Body.Position=Surface(at,.04f);
        b.State.Pos=new Point(b.Body.Position);
        b.State.Angle=angle;b.Body.Rotation=new(0,angle,0);
        b.State.Pack.Gear="harness";
        b.State.Pack.Items["timber"]=8;
        b.PrevTrait=b.State.Trait;
    }
    void StagePassage(int seed,int count,bool second=false){
        if(!IsTesting)throw new InvalidOperationException();
        Rebuild(seed,true);SetPause(false);
        // Measure formation and gate clearance in isolation. A roaming hunter
        // can otherwise take down a test follower during the camera turn.
        State("distracted",40);
        Walker.Position=Surface(new(0,-10.35f),.07f);SetCamera(Mathf.Pi,-.08f);
        me.Bag["timber"]=60;FixtureEquip("hammer");
        void Put(int x,Piece kind){
            var site=new Site(new(x,-1),false,kind);
            var error=Execute(me,new Operation("place",X:x,Z:-1,Kind:kind),out _);
            if(error!=null)throw new InvalidOperationException(site+" "+error);
        }
        Put(0,Piece.FootGate);
        foreach(var x in new[]{-5,-3,3})Put(x,Piece.Wall);
        if(second){
            Put(6,Piece.StockGate);
            Stock.Toggle(Stock.Parts[^1]);
        }else Put(5,Piece.Wall);
        Vector2[] starts={new(0,2.5f),new(-1.9f,5.5f),new(1.7f,7.25f)};
        for(int i=0;i<count;i++)PlaceTestAnimal(herd[i],starts[i]);
    }
    void StageShelter(int seed){
        if(!IsTesting)throw new InvalidOperationException();
        Rebuild(seed,true);SetPause(false);
        Walker.Position=Surface(new(-4,-3.2f),.07f);
        me.Bag["timber"]=8;FixtureEquip("hammer");
        var error=Execute(me,new Operation("place",X:-4,Z:5,Kind:Piece.Shelter),out _);
        if(error!=null)throw new InvalidOperationException(error);
        PlaceTestAnimal(herd[0],new(-4,10.8f));
    }
    // A tame at the foot of a face, its leader on the rim, and no way between
    // them that an animal would look for. The last spot is back on its level.
    (Vector2 Foot,Vector2 Rim,Vector2 Back) StageCliff(int seed){
        if(!IsTesting)throw new InvalidOperationException();
        const int tiles=18;
        // Woodland alone has such a face near the start, whatever the mountains are like.
        Rebuild(seed,true,"Ledger",weights:Mix(1,0));SetPause(false);
        ClearPopulation();
        foreach(var b in herd.ToArray())RemoveBeast(b);
        foreach(var s in hunters.ToArray())RemoveHunter(s);
        for(int z=-12;z<=12;z++)for(int x=-12;x<=12;x++)regions[new(x,z)]=new RegionState{At=new(x,z)};
        var center=Coast.TileAt(Land.Landing-Land.Seaward*(tiles*Coast.Tile*.5f-24));
        var map=new WalkMap(Land,Trees,seed,center-Vector2I.One*(tiles/2),tiles,DinoRadius);
        map.LargestCutOff(Land.Landing,out _,out _);
        bool Stands(Vector2 p)=>map.Piece[map.Near(p)]==1;
        var rng=new Random(4021);
        for(int tries=0;tries<60000;tries++){
            // Stay off the edge of the map, where a way could lead outside it.
            var p=map.Corner+Vector2.One*90+new Vector2(rng.NextSingle(),rng.NextSingle())*(tiles*Coast.Tile-180);
            if(!Land.GroundAt(p.X,p.Y).OnFace(p.X,p.Y))continue;
            var up=Land.GroundAt(p.X,p.Y).Rise(p).Normalized();
            Vector2 foot=p-up*4,rim=p+up*4,back=foot-up*9;
            if(up==default || !Stands(foot) || !Stands(rim) || !Stands(back))continue;
            if(Land.Height(rim.X,rim.Y)-Land.Height(foot.X,foot.Y)<4 || map.Route(foot,back,15)==null || map.Route(foot,rim,LongestWay+5)!=null)continue;
            Walker.Position=Surface(rim,.04f);Walker.Velocity=Vector3.Zero;
            StreamWorld(true);
            AddBeast(NewGrazer(foot,0,Face(up),rng));
            FinishTame(herd[0],"Contented");
            herd[0].State.Leader=PlayerId;herd[0].State.Mood="follow";
            return (foot,rim,back);
        }
        throw new InvalidOperationException("No face without a way round on "+seed);
    }
    public async Task<int> CheckRoutes(){
        int n=0;
        void Check(bool ok,string label){
            if(!ok)foreach(var b in herd.Where(t=>t.State.Leader!=null)){
                var f=followers.GetValueOrDefault(b.State.Id);
                GD.Print($"ROUTE {b.Name} {b.Pos} goal {f?.Goal} problem {f?.Problem} gate {f?.Gate?.Site.Xz} stall {f?.Stall} corners {f?.Corners.Count}");
            }
            Expect(ok,label);n++;
        }
        StageShelter(417);
        Walker.Position=Surface(new(-4,5),.05f);
        me.Bag["timber"]=8;
        foreach(int x in new[]{-5,-3}){
            var error=Execute(me,new Operation("place",X:x,Z:7),out _);
            if(error!=null)throw new InvalidOperationException("Enclosing the shelter failed: "+error);
        }
        await Step(8);OrderGroup();await Step(145);
        Check(BlockedAdvice=="Clear a path" && herd[0].Pos.Y>8 && FollowingCount==1,
            "A sealed shelter reports the stranded follower without dropping the order");
        foreach(var wall in Stock.Parts.Where(s=>s.Site.Kind==Piece.Wall).ToArray()){
            var error=Execute(me,new Operation("remove",wall.Id),out _);
            if(error!=null)throw new InvalidOperationException(error);
        }
        await Step(155);
        Check(BlockedId==null && herd[0].Pos.DistanceTo(Flat(Walker.Position))<3.45f && FollowingCount==1,
            "Removing the obstruction lets the follower reach the player again");
        foreach(int seed in new[]{417,932}){
            StageShelter(seed);await Step(5);OrderGroup();
            var b=herd[0];
            bool around=false,clear=true;
            for(int i=0;i<340;i++){
                await Step();
                if(Math.Abs(b.Pos.Y-5)<.5f && Math.Abs(b.Pos.X+4)>2.9f)around=true;
                clear&=Stock.Passable(b.Pos,DinoRadius-.04f) && Dry(b.Pos);
            }
            Check(around && clear && b.Pos.DistanceTo(Flat(Walker.Position))<3.65f &&
                b.State.Leader==PlayerId && BlockedId==null,"A hauler rounds the shelter and returns within pack reach on "+seed);
            StagePassage(seed,3);var gate=Stock.Parts[0];
            await Step(6);OrderGroup();await Step(165);
            Check(FollowingCount==3 && BlockedAdvice=="Open the gate" && BlockedName=="Ochre" &&
                RecordFormat.Valid(CaptureFrame(),survival:true) && RecordFormat.Valid(Snapshot(true)) &&
                Snapshot(true).Frame.Trouble==null,"The queue waits at the closed gate and saves only persistent orders on "+seed);
            Check(Stock.Toggle(gate)==null,"The closed entrance stays clear for the player");
            await Step(95);
            Check(BlockedAdvice=="Widen the gate" && herd.Take(3).All(b=>b.Pos.Y>0 && b.State.Speed<.15f),
                "The queue holds on the approach side of a narrow opening");
            // The stage supplies the refit. Movement and collision remain live.
            string refit=BuildFrom(me,gate.Site,4,()=>Stock.Refit(gate));
            Check(refit==null && gate.Open && gate.Gap>3,"The same open gate is widened");
            int crossings=0;
            bool separated=true,inside=true;
            var old=herd.Take(3).Select(t=>t.Pos).ToArray();
            for(int i=0;i<610;i++){
                await Step();
                if(herd.Take(3).Count(t=>Math.Abs(t.Pos.Y+1)<.85f)>1)separated=false;
                for(int j=0;j<3;j++){
                    b=herd[j];
                    if(old[j].Y>=-1 && b.Pos.Y< -1){
                        crossings++;
                        inside&=Math.Abs(b.Pos.X)+DinoRadius<=gate.Gap/2+.015f;
                    }
                    old[j]=b.Pos;
                }
            }
            Check(separated && inside && crossings==3 && herd.Take(3).All(t=>t.Pos.Y< -2.4f && t.State.Pack.Items["timber"]==8),
                "Three loaded followers cross singly through the clear gap and keep their cargo on "+seed);
            Check(BlockedId==null && herd.Take(3).All(t=>t.State.Speed<.14f) &&
                old[0].DistanceTo(old[1])>2.45f && old[2].DistanceTo(old[0])>2.45f && old[2].DistanceTo(old[1])>2.45f,
                "The column settles with turning space beyond the gate");
            SetCamera(1.9f,-.21f);await Step(60);SetCamera(-1.9f,.05f);await Step(90);
            Check(Enumerable.Range(0,3).All(k=>old[k].DistanceTo(herd[k].Pos)<.07f),
                "Turning the camera does not move a resting group");
            OrderGroup();await Step(4);
            Check(FollowingCount==0 && BlockedName==null && followers.Count==0 &&
                RecordFormat.Valid(Snapshot()),"Stop clears the queue and route state");
        }
        StagePassage(417,1,true);await Step(5);OrderGroup();
        bool viaAlternate=false;
        for(int i=0;i<440;i++){
            await Step();
            var pos=herd[0].Pos;
            if(Math.Abs(pos.Y+1)<.12f && Math.Abs(pos.X-6)<.78f)viaAlternate=true;
        }
        Check(viaAlternate && herd[0].Pos.Y< -4 && BlockedId==null,"An adjacent open livestock gate is preferred to a closed entrance");

        var (foot,rim,back)=StageCliff(417);
        var left=herd[0];
        await Step(300);
        // The leader paces along the rim for the second half of the time.
        var along=(rim-foot).Normalized().Orthogonal();
        var spot=left.Pos;
        string said=FollowProblem(left.State.Id);
        int changes=0;
        float strayed=0;
        for(int t=0;t<60*80;t++){
            if(t>=60*40 && t%60==0){
                var stand=rim+along*(t/60%3-1)*1.6f;
                if(ClearFootprint(stand,null,PlayerRadius))Walker.Position=Surface(stand,.04f);
            }
            await Step();
            string now=FollowProblem(left.State.Id);
            if(now!=said)changes++;
            said=now;
            strayed=Math.Max(strayed,left.Pos.DistanceTo(spot));
        }
        Check(said=="No way round nearby" && changes==0 && strayed<.1f && left.State.Leader==PlayerId,
            $"A tame below a cliff waits for 80 s with one message. It changed {changes} times, and the tame moved {strayed:0.0} m");
        // Whoever builds up there changes the ground several times a second.
        changes=0;
        for(int t=0;t<600;t++){
            if(t%9==0)ShapeLand(new(rim.X,rim.Y,Land.Height(rim.X,rim.Y)));
            await Step();
            if(FollowProblem(left.State.Id)!=said)changes++;
        }
        Check(changes==0,$"The message stays while the player works with the hoe up there. It was gone or different for {changes} of 600 ticks");
        Walker.Position=Surface(back,.04f);
        for(int t=0;t<60*20 && left.Pos.DistanceTo(back)>4;t++)await Step();
        Check(left.Pos.DistanceTo(back)<=4 && BlockedId==null,"It follows again when the player comes back down");
        return n;
    }
}
