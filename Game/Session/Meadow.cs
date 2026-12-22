using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using static System.MathF;
using static CoastKit;

public partial class Expedition {
    FieldData field;
    readonly List<ForageArt> patchArt=new();
    readonly List<Cuttings> clippings=new();
    readonly List<Beast> herd=new();
    sealed class Beast {
        public HerdPose State;
        public CharacterBody3D Body;
        public BrackenVisual Skin;
        public string PrevMood,PrevTrait;
        public Vector2 Pos=>Flat(Body.Position);
        public string Name=>Names[State.Pattern];
    }
    bool HerdAt(Vector2 p,float r)=>herd.Any(b=>!Dead(b.State.Id) && b.Pos.DistanceTo(p)<DinoRadius+r);
    static Vector2 Xz(Patch s)=>new(s.X,s.Z);
    static float Face(Vector2 v)=>Atan2(-v.X,-v.Y);
    public int Have(string kind)=>me?.Bag.GetValueOrDefault(kind)??0;
    public Recipe PlanFor(string key)=>Survival && key=="saddle"?ShoreSaddle:Plans.GetValueOrDefault(key);
    public int TimberYield(Patch patch)=>patch.Shore?4:Materials["timber"].Yield;
    public bool Known(string kind)=>field!=null && (PlanFor(kind) is {} plan?
        plan.Cost.Keys.All(k=>field.Discoveries.Contains(k)):field.Discoveries.Contains(kind));
    public void Craft(string kind)=>Issue(new Operation("craft",Id:kind));

    // Choose clear, dry ground without altering terrain or the existing forest.
    Vector2 MeadowSite(Vector2 center,float radius,Func<Vector2,bool> allow) {
        for(int i=0;i<5500;i++){
            var p=center+Vector2.FromAngle(i*2.399963f)*(.53f*Sqrt(i));
            if(!Land.OnMap(p.X,p.Y)||Land.Height(p.X,p.Y)<1.1f||!Stock.Passable(p,radius)
                ||Trees.Blocked(p.X,p.Y,radius)||!allow(p))continue;
            float h=Land.Height(p.X,p.Y);
            if(Abs(Land.Height(p.X+radius,p.Y)-h)>.4f*radius||Abs(Land.Height(p.X,p.Y+radius)-h)>.4f*radius)continue;
            return p;
        }
        throw new InvalidOperationException("No clearing on the headland");
    }
    void OpenMeadow(HerdPose[] restored=null){
        herd.Clear();patchArt.Clear();clippings.Clear();ClearSelection();field=null;
        // On a continent reload only the saved bodies are needed here.
        // RestoreLand will supply the field and per-player stream origins.
        var originals=restored?.OrderBy(a=>a.Pattern).ToList()??new List<HerdPose>();
        if(restored==null)SetField(Wilderness?OpenHabitat(originals):CoastalField(originals));
        foreach(var a in originals){
            var actor=Person(Names[a.Pattern],DinoRadius,2.38f,16,31,Flat(a.Pos.Vec()));
            BrackenVisual skin=null;
            if(!Dedicated){
                skin=new BrackenVisual();
                skin.SetGear(null,0);
                actor.AddChild(skin);
                skin.SetWild(a.Pattern);
                foreach(var node in skin.FindChildren("*","MeshInstance3D",true,false))((MeshInstance3D)node).Layers=3;
            }
            herd.Add(new Beast{Body=actor,Skin=skin,State=a});
        }
        if(!Survival && Dino!=null)Dino.CollisionMask|=16;
        ReceiveHerd(new SceneFrame(null,null,false,false,0,originals.ToArray()),true);
    }
    FieldData CoastalField(List<HerdPose> originals){
        var rng=new System.Random(Seed^0x638B);
        // Two grazers near the coastal rim and two across the trail. Leave room
        // between them for a player to approach one without cornering the next.
        (float x,float z,float angle)[] anchors={(-2.5f,-19.6f,1.19f),(6,-22,1.17f),(-1,-29,2.4f),(9,-32,.58f)};
        for(int i=0;i<4;i++){
            var (x,z,angle)=anchors[i];
            var origin=MeadowSite(new Vector2(x,z)+Vector2.FromAngle(rng.NextSingle()*Tau)*.85f,1.8f,
                v=>v.Y < -17 && originals.All(a=>Flat(a.Pos.Vec()).DistanceTo(v)>7.4f) && !Occupied(v,1.45f));
            var here=new Point(Surface(origin,.035f));
            originals.Add(new HerdPose {Pack=new(),Id=RecordFormat.Id(),Pattern=i,Pos=here,Home=here,Destination=here,
                Angle=angle,Timer=14+i*3,Wild=new[]{rng.Next(3,11),rng.Next(3,11),rng.Next(3,11)}});
        }
        var spots=new List<Patch>();
        void Plot(string kind,float x,float z) {
            Vector2 p=MeadowSite(new(x,z),.7f,v=>spots.All(s=>Xz(s).DistanceSquaredTo(v)>3.6f)
                && originals.All(a=>Flat(a.Pos.Vec()).DistanceTo(v)>1.5f)
                && v.DistanceTo(new(2.25f,1.6f))>2.5f && v.DistanceTo(new(0,8.3f))>1.8f);
            spots.Add(new Patch(RecordFormat.Id(),kind,p.X,p.Y));
        }
        // Small complete kit around camp. Forage along the rest of the path
        // provides alternate locations if a new wall covers one patch.
        Plot("wood",-2.65f,6.2f);Plot("stone",-5.6f,5.4f);Plot("reed",-7,2.1f);
        Plot("bloom",-3.2f,.26f);Plot("bloom",2.05f,-6.6f);Plot("poppy",-5.4f,-7.6f);
        Plot("bloom",-4.8f,-11.3f);Plot("reed",-8.1f,-8.4f);Plot("poppy",4.8f,-12.5f);
        if(Survival){
            // Enough for both tools, a pipe and darts, tack and treatment before
            // the first trip inland. Leave the center clear for a first shelter.
            Plot("wood",5.5f,8.1f);Plot("stone",8,5.5f);
            Plot("reed",7,3);Plot("reed",6,-5.2f);Plot("reed",-8.3f,-3.7f);
        }
        foreach(var a in originals){
            Vector2 p=Flat(a.Pos.Vec())+new Vector2(-Sin(a.Angle),-Cos(a.Angle))*2.35f;
            Plot("bloom",p.X,p.Y);
        }
        for(int i=0;i<7;i++){
            float z=i<4?-15-i*8:14+(i-4)*9;
            foreach(var k in new[]{"stone","reed","wood","bloom","poppy"}) {
                float side=(k is "reed" or "stone" ? -1:1);
                Plot(k,Land.Trail(z)+side*(3+rng.NextSingle()*7),z-3.5f+rng.NextSingle()*7);
            }
        }
        return AddWoodland(new FieldData(spots.ToArray(),Array.Empty<string>()));
    }
    // Append only. P2 patch IDs, foraging progress and regeneration deadlines
    // stay intact. Follow the actual trail on each seed, beyond the grazers.
    FieldData AddWoodland(FieldData prior){
        var sites=prior.Spots.ToList();
        void Add(string kind,Vector2 near,float radius,bool shore=false){
            var point=MeadowSite(near,radius,v=>sites.All(s=>Xz(s).DistanceSquaredTo(v)>4)
                && (shore ? v.Y is >=-10 and <=12 && v.DistanceTo(new(0,8.3f))>2.5f :
                    kind!="timber"||Land.TrailDistance(v.X,v.Y)<3.1f));
            sites.Add(new Patch(RecordFormat.Id(),kind,point.X,point.Y,Shore:shore));
        }
        Add("wood",new(-6,7.8f),.7f);
        for(int i=0;i<4;i++){
            float z=-44-i*5;
            Add("timber",new(Land.Trail(z)+(i%2==0?1.8f:-1.8f),z),1.05f);
        }
        if(Survival){
            foreach(var near in new Vector2[]{new(4,5),new(7,0),new(-8,9),new(-5,-5)})
                Add("timber",near,1.05f,shore:true);
        }
        return prior with {Spots=sites.ToArray()};
    }
    void RestoreMeadow(CoastState state){
        if(state.Version==1) {
            // Re-evaluate the habitat against foundations and earthworks from P1.
            foreach(var b in herd){island.RemoveChild(b.Body);b.Body.QueueFree();}
            foreach(var node in patchArt)node.QueueFree();
            OpenMeadow();
            return;
        }
        if(state.Version==2)foreach(var a in state.Frame.Herd)a.Pack=new();
        SetField(state.Version==2 ? AddWoodland(state.Field) : state.Field);
        ReceiveHerd(state.Frame,true);
    }
    void SetField(FieldData data,bool animate=false){
        if(field!=null)foreach(var (id,hits) in field.Cuts)
            if(hits==4&&data.Cuts.GetValueOrDefault(id)!=4)Trees.SetFelled(id,false,false);
        foreach(var (id,hits) in data.Cuts)
            if(hits==4)Trees.SetFelled(id,true,animate&&!Dedicated);
        if(animate)for(int i=0;i<patchArt.Count&&i<data.Spots.Length;i++){
            var s=data.Spots[i];
            if(s.Kind=="timber"&&s.Id==field.Spots[i].Id&&s.Ready>field.Spots[i].Ready)
                FellPatch(i);
        }
        if(!Dedicated && (patchArt.Count!=data.Spots.Length || field==null ||
                data.Spots.Where((s,i)=>s.Kind!=field.Spots[i].Kind||s.Shore!=field.Spots[i].Shore).Any())){
            foreach(var n in patchArt)n.QueueFree();
            patchArt.Clear();clippings.Clear();
            for(int i=0;i<data.Spots.Length;i++){
                var s=data.Spots[i];
                var obj=ForageArt.Create(s.Kind,i,s.Shore,s.Kind=="timber"?Trees.TimberMesh(i):null);
                island.AddChild(obj);patchArt.Add(obj);
            }
        }
        field=data;SeatPatches();RefreshVisibility();
    }
    void SeatPatch(Patch s,Node3D n,int index){
        var up=new Vector3(Land.Height(s.X-.45f,s.Z)-Land.Height(s.X+.45f,s.Z),.9f,
            Land.Height(s.X,s.Z-.45f)-Land.Height(s.X,s.Z+.45f)).Normalized();
        if(s.Kind=="timber")up=Vector3.Up;
        n.Transform=new Transform3D(new Basis(new Quaternion(Vector3.Up,up))*new Basis(Vector3.Up,index*2.39f),Surface(Xz(s)));
    }
    void SeatPatches(){
        for(int i=0;i<patchArt.Count;i++)SeatPatch(field.Spots[i],patchArt[i],i);
        if(!Dedicated)foreach(var sites in _forage.Values)
            for(int i=0;i<sites.Count;i++)SeatPatch(sites[i].Spot,sites[i].Art,i);
    }
    bool Spent(Patch spot)=>spot.Ready>Seconds || (field?.Regrowth?.GetValueOrDefault(spot.Id)??0)>Seconds;
    bool Harvestable(Patch spot)=>!Spent(spot) && !Covered(spot);
    bool Covered(Patch spot)=>Stock.Parts.Any(p=>p.Site.Near(Xz(spot),.75f));
    void RefreshVisibility(){
        for(int i=0;i<patchArt.Count;i++){
            var patch=field.Spots[i];
            patchArt[i].Display(Spent(patch),Covered(patch));
        }
        if(!Dedicated)foreach(var sites in _forage.Values){
            foreach(var (spot,art) in sites)art.Display(Spent(spot),Covered(spot));
        }
    }
    void HarvestImpact(int at,long tree=-1){
        if(Dedicated||clippings.Count>=8)return;
        var pose=tree>=0?Trees.TreePose(tree):patchArt[at].Transform;
        if(pose.Origin.DistanceSquaredTo(Walker.Position)>24*24)return;
        clippings.Add(new Cuttings(island,pose,tree>=0?"timber":field.Spots[at].Kind,tree>=0?(int)(tree&0x7fffffff):at));
    }
    void ReceiveField(FieldData data){
        // Only live edits play a cue. Joining or restoring a world goes
        // directly through SetField and recreates the spent appearance.
        for(int i=0;i<Math.Min(data.Spots.Length,field.Spots.Length);i++){
            var was=field.Spots[i];var now=data.Spots[i];
            if(was.Id==now.Id && (now.Cuts>was.Cuts || now.Ready>was.Ready && now.Ready>Seconds))HarvestImpact(i);
        }
        foreach(var (id,hits) in data.Cuts)
            if(Trees.HasTree(id)&&hits>field.Cuts.GetValueOrDefault(id))HarvestImpact(-1,id);
        if(!Dedicated)foreach(var sites in _forage.Values)
            foreach(var (spot,art) in sites){
                bool depleted=(data.Regrowth?.GetValueOrDefault(spot.Id)??0)>Seconds && !Spent(spot);
                if(depleted || data.SiteCuts.GetValueOrDefault(spot.Id)>field.SiteCuts.GetValueOrDefault(spot.Id))
                    SupplyImpact(spot,art,depleted);
            }
        var prior=field.Discoveries;
        SetField(data,true);
        foreach(string k in data.Discoveries.Except(prior))Tell("Discovered   ·   "+Materials[k].Label);
    }
    void FieldChanged(){
        Revision++;
        RefreshVisibility();
        if(Hosting)Broadcast(new Packet("edit",Change:new Edit(Revision,Field:field)));
    }
    void FellPatch(int i){
        if(!Dedicated&&patchArt[i] is MeshInstance3D tree)Trees.Fall(tree.Mesh,tree.Transform);
    }
    Patch ForestTree(long id){
        var pos=Trees.TreePose(id).Origin;
        return new Patch("tree"+id,"timber",pos.X,pos.Z,Cuts:field.Cuts.GetValueOrDefault(id));
    }
    bool TreeSight(Member u,Vector3 basePoint){
        var eye=u.Body.Position+Vector3.Up*1.54f;
        var target=basePoint+Vector3.Up;
        // Stop at the near face of the solid trunk.
        return Sight(u,target.MoveToward(eye,.44f));
    }
    bool Sight(Member u,Vector3 point){
        using var q=PhysicsRayQueryParameters3D.Create(u.Body.Position+Vector3.Up*1.54f, point,7);
        return GetWorld3D().DirectSpaceState.IntersectRay(q).Count==0;
    }
    // Only the host resolves the hit. Recheck the original trunk and the
    // equipped tool after the backswing so a second player can fell it first.
    const double ChopDuration=.56, ChopImpact=.28;
    float ChopPhase(Member u)=>(float)Math.Clamp((Seconds-u.ChopStart)/ChopDuration,0,1);
    string StartChop(Member u,string target){
        if(u.Held!="axe")return "Equip a flint axe";
        if(Seconds-u.ChopStart<ChopDuration||u.StepEnd>Seconds)return "Finish your swing first";
        u.ChopStart=Seconds;
        u.ChopTarget=target;
        if(Hosting)Broadcast(new Packet("swing",Player:u.Id));
        return null;
    }
    void ChopFeedback(string text,bool hit){
        Tell(text,2.4f);
        if(hit)audio.Level();
    }
    void ResolveChop(Member u){
        if(u.ChopTarget==null)return;
        if(u.Held!="axe"||Riding(u)||u.StepEnd>Seconds){u.ChopTarget=null;return;}
        if(Seconds-u.ChopStart<ChopImpact)return;
        var target=u.ChopTarget;
        u.ChopTarget=null;
        var error=KitAction(u,new Operation("chop",target),out var note);
        if(error==null)autosave=Math.Max(autosave,29);
        if(u==me)ChopFeedback(error??note,error==null);
        else foreach(var (peer,id) in peerUsers)
            if(id==u.Id)Send(peer,new Packet(error==null?"impact":"miss",Note:error??note));
    }
    string KitAction(Member u,Operation op,out string note){
        note=null;
        if(string.IsNullOrEmpty(op.Id))return "Choose a resource";
        var bag=u.Bag;
        if(op.Op=="craft"){
            if(PlanFor(op.Id) is not {} plan||!Known(op.Id))return "Discover the materials first";
            return CraftFrom(u,plan,out note);
        }
        int at=Array.FindIndex(field.Spots,s=>s.Id==op.Id);
        long tree=-1;
        Patch patch;
        if(at>=0)patch=field.Spots[at];
        else if(op.Id.StartsWith("tree",StringComparison.Ordinal)){
            if(!long.TryParse(op.Id.AsSpan(4),out tree)||!Trees.HasTree(tree))return "Choose a resource";
            patch=ForestTree(tree);
        }else patch=NearbySupply(u,op.Id);
        if(patch==null || patch.Cuts>=4 || !Harvestable(patch))return "Already gathered";
        string kind=patch.Kind;
        var root=Surface(Xz(patch),.35f);
        if(root.DistanceTo(u.Body.Position)>Reach||!(tree>=0?TreeSight(u,Trees.TreePose(tree).Origin):Sight(u,root)))return "Move closer to gather";
        if(kind=="timber"?(op.Op!="chop"||u.Held!="axe"):op.Op!="gather")
            return kind=="timber"?"Equip a flint axe and left-click":"Aim at a tree trunk";
        var material=Materials[kind];
        int amount=kind=="timber"?TimberYield(patch):material.Yield;
        if(!Cargo.HasRoom(bag,kind,amount))return "Satchel is full";
        var before=Plans.Keys.Where(Known).ToArray();
        Cargo.Add(bag,kind,amount);
        if(tree>=0){
            field.Cuts[tree]=patch.Cuts+1;
            if(patch.Cuts==3)Trees.SetFelled(tree,true,!Dedicated);
        }else if(at<0){
            HarvestSupply(patch);
        }else if(kind=="timber"&&patch.Cuts<3){
            field.Spots[at]=patch with {Cuts=patch.Cuts+1};
        }else{
            if(kind=="timber")FellPatch(at);
            field.Spots[at]=patch with {Cuts=0,Ready=Seconds+(patch.Shore?6:1)*Regrow};
        }
        bool first=!Known(kind);
        if(first)field=field with {Discoveries=field.Discoveries.Append(kind).ToArray()};
        var unlocks=Plans.Keys.Where(k=>Known(k)&&!before.Contains(k)).ToArray();
        note=kind=="timber"?"+"+amount+" timber   ·   "+Cargo.Kg(Cargo.Mass(kind)*amount):"+"+amount+" "+material.Label;
        if(unlocks.Length>0)note+=(Wilderness?"     ·     ":"     ·     C   ")+
            (unlocks.Length==1?"New plan   "+PlanFor(unlocks[0]).Label:unlocks.Length+" new recipes");
        else if(!Wilderness&&kind=="timber"&&!patch.Shore)note+=Survival?"    ·    Face a tame and press T":"    ·    F   Load a nearby pack";
        else if(first)note+="     ·     Discovered for everyone";
        if(at>=0||tree>=0)HarvestImpact(at,tree);
        FieldChanged();return null;
    }
}
