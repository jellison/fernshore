using Godot;
using System;
using System.Linq;
using System.Text.Json.Serialization;
using System.Collections.Generic;

// All dimensions in metres. Both gate types occupy the same two wall bays.
// Changing the opening therefore leaves every adjacent snap joint intact.
public enum Piece { Wall, FootGate, StockGate, Shelter, Foundation, Floor, Roof, Door, Chest }
public readonly record struct Site(Vector2 Xz, bool Turned, Piece Kind) {
    public float Width => Kind switch {
        Piece.FootGate or Piece.StockGate or Piece.Shelter=>4f, Piece.Chest=>1.36f, _=>2f
    };
    public bool IsTile => Kind is Piece.Foundation or Piece.Floor or Piece.Roof or Piece.Chest;
    public bool IsDeck => Kind is Piece.Floor or Piece.Foundation;
    public bool SupportsRoof => Kind is Piece.Wall or Piece.Door;
    public bool Opens => IsGate || Kind==Piece.Door;
    public float HalfDepth => Kind==Piece.Shelter?2:Kind==Piece.Chest?.39f:IsTile?1:0;
    public int Cost => Kind switch { Piece.Foundation or Piece.Roof => 3, Piece.Floor=>2, Piece.Wall or Piece.Door or Piece.Chest => 4, Piece.FootGate or Piece.Shelter => 8, _ => 12 };
    public bool IsGate => Kind is Piece.FootGate or Piece.StockGate;
    public float DistanceTo(Vector2 p) {
        var q=Local(p).Abs();
        return new Vector2(Math.Max(0,q.X-Width/2), Math.Max(0,q.Y-HalfDepth)).Length();
    }
    public Vector2 Axis => Turned ? Vector2.Down : Vector2.Right;
    public Vector2 End(float sign) => Xz + Axis * sign * Width / 2;
    public Vector2 Local(Vector2 p) => Turned ? new(p.Y-Xz.Y,Xz.X-p.X) : p-Xz;
    public bool Near(Vector2 p,float extra) {
        var q=Local(p);
        float u=Math.Max(Math.Abs(q.X)-Width/2,0), v=Math.Max(Math.Abs(q.Y)-Math.Max(HalfDepth,.18f),0);
        return u*u+v*v < extra*extra;
    }
    public bool Intersects(Site other) {
        // Tiles share a ground cell, but each layer owns its own surface.
        // A wall or door runs along the cell boundary, never through its middle.
        if(IsTile || other.IsTile){
            var tile=IsTile?this:other;
            var b=IsTile?other:this;
            if(b.IsTile)return b.Kind==tile.Kind && b.Xz==tile.Xz;
            if(b.Kind==Piece.Shelter){
                var delta=(b.Xz-tile.Xz).Abs();
                return delta.X<3 && delta.Y<3;
            }
            var edge=b.Local(tile.Xz).Abs();
            // A full height gate has a high crossbeam, unlike a room door.
            if(tile.Kind==Piece.Roof && b.IsGate && edge.Y==1 && edge.X<2)return true;
            return edge.Y<1 && edge.X<b.Width*.5f+1;
        }
        // A shelter occupies two whole bays on each axis. A fence can
        // meet the perimeter, but must not pass through the interior.
        if (Kind==Piece.Shelter || other.Kind==Piece.Shelter) {
            var room=Kind==Piece.Shelter?this:other;
            var edge=Kind==Piece.Shelter?other:this;
            var offset=edge.Local(room.Xz).Abs();
            return offset.X<2+edge.Width*.5f-.01f && offset.Y<(edge.Kind==Piece.Shelter?4:2)-.01f;
        }
        var q=Local(other.Xz);
        if (Turned==other.Turned) return Math.Abs(q.X)<(Width+other.Width)*.5f-.01f && Math.Abs(q.Y)<.35f;
        // Right angle joins can share an endpoint. Interior crossings cannot.
        return Math.Abs(q.X)<Width/2-.01f && Math.Abs(q.Y)<other.Width/2+.1f ||
               Math.Abs(q.Y)<other.Width/2-.01f && Math.Abs(q.X)<Width/2+.1f;
    }
}
// Plain save/replication values. A gate retains the same ID when its opening changes.
public sealed record PartData(string Id, float X, float Z, bool Turned, Piece Kind, bool Open, float Y, Dictionary<string,int> Items=null);
public sealed record CampData(string StackId, int TimberLeft, PartData[] Parts, int Delivered=0,
    [property: JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] bool Survival=false,
    [property: JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] int LargestHaul=0);

public sealed class Segment {
    public string Id { get; }
    public Site Site;
    public Dictionary<string,int> Items;
    public bool Open;
    internal bool Sided;
    public StaticBody3D Body;
    public float Y;
    public Segment(Site site, float y) : this(Guid.NewGuid().ToString("N"),site,y) { }
    internal Segment(string id, Site site, float y) { Id=id; Site=site; Y=y; if(site.Kind==Piece.Chest)Items=new(); }
    public float Gap => !Open ? 0 : Site.Kind==Piece.Door ? 1.4f : Site.Kind==Piece.FootGate ? 1.46f : 3.46f;
}
public sealed class Camp {
    private const int InitialTimber = 64;
    // Highest legal carrying roll (30 + 6) gives a 156 kg harness load.
    private static readonly int MaxPackTimber=1560/Cargo.Mass("timber");
    public static readonly Vector2 Depot=new(3.5f,6.5f);
    public const float BuildRadius=21;
    public static bool InRange(Site site)=>site.Xz.DistanceTo(Depot)<=BuildRadius;
    public int LayoutVersion {get;private set;}
    public bool Survival {get;}
    public bool SuppliesAt(Site site)=>!Survival && InRange(site);
    // A single pack delivery, independent of timber later spent or salvaged.
    public int LargestHaul {get;private set;}
    internal void RecordHaul(int n)=>LargestHaul=Math.Max(LargestHaul,n);
    // Net timber imported across the building ledger boundary. Salvaging
    // far from camp credits the satchel and debits this ledger in one action.
    public int Delivered {get;private set;}
    public bool CanReceive(int n)=>n>=0 && n<=Cargo.MaxStack-(Survival?0:InitialTimber)-Delivered;
    public bool Exchange(int n){
        if(n<0?n< -TimberLeft:!CanReceive(n))return false;
        Delivered+=n; TimberLeft+=n;
        return true;
    }
    public readonly List<Segment> Parts = new();
    public string StackId { get; private set; } = Guid.NewGuid().ToString("N");
    public int TimberLeft { get; private set; }
    public readonly Node3D Root;
    readonly Coast ground;
    readonly Flora flora;
    readonly Func<Vector2,float,bool> occupied;
    public Camp(Node3D parent,Coast terrain,Flora vegetation,Func<Vector2,float,bool> actorAt,bool survival=false) {
        Survival=survival;
        TimberLeft=survival?0:InitialTimber;
        ground=terrain; flora=vegetation; occupied=actorAt;
        Root=new Node3D{Name="Camp"}; parent.AddChild(Root);
    }
    void Cover(Site site,int delta){
        flora.Cover(site,delta);
        ground.CoverTrail(site,delta);
    }
    public CampData Capture() {
        var snapshot = new PartData[Parts.Count];
        for (int i=0; i<Parts.Count; i++) {
            var part=Parts[i];
            var site=part.Site;
            snapshot[i]=new PartData(part.Id,site.Xz.X,site.Xz.Y,site.Turned,site.Kind,part.Open,part.Y,part.Items==null?null:new(part.Items));
        }
        return new CampData(StackId,TimberLeft,snapshot,Delivered,Survival,LargestHaul);
    }

    private static Site SiteOf(PartData part) => new(new Vector2(part.X,part.Z),part.Turned,part.Kind);

    // Check the entire message before changing either bodies or timber. All legal
    // sites have both endpoints on the 2 m lattice and inside the playable coast.
    public static bool Valid(CampData data,bool continental=false) {
        int limit=continental?Coast.CoordinateLimit:110;
        if (data?.Parts==null || data.Parts.Length>2048) return false;
        int start=data.Survival?0:InitialTimber;
        if (data.Delivered < -start || data.Delivered>Cargo.MaxStack-start ||
            data.TimberLeft<0 || data.TimberLeft>Cargo.MaxStack) return false;
        // Survival has no loose depot balance. Only an in-progress edit can
        // temporarily reserve timber between a chest or satchel and a piece.
        if (data.Survival ? data.TimberLeft!=0 || data.LargestHaul<0 || data.LargestHaul>MaxPackTimber
                          : data.LargestHaul!=0) return false;
        var ids=new HashSet<Guid>();
        bool Unique(string id) => id?.Length==32 && Guid.TryParseExact(id,"N",out var value)
                                   && value!=Guid.Empty && ids.Add(value);
        if (!Unique(data.StackId)) return false;
        int total=data.TimberLeft;
        for (int i=0; i<data.Parts.Length; i++) {
            PartData part=data.Parts[i];
            if (part==null || !Unique(part.Id) || !Enum.IsDefined(part.Kind) ||
                (part.Open && !SiteOf(part).Opens) ||
                (part.Kind==Piece.Chest ? part.Items==null || !Expedition.ValidChest(part.Items) : part.Items!=null) ||
                !float.IsFinite(part.Y) || part.Y<.35f || part.Y>Coast.Ceiling(continental)) return false;
            var site=SiteOf(part);
            if (!site.Xz.IsFinite() || !Inside(site.End(-1)) || !Inside(site.End(1)) ||
                site!=Grid(site.Xz,site.Turned,site.Kind) ||
                (site.Kind==Piece.Shelter||site.IsTile) && (site.Xz.Abs().X>limit-site.HalfDepth || site.Xz.Abs().Y>limit-site.HalfDepth || !data.Survival && site.Near(Depot,.88f))) return false;
            for (int j=0; j<i; j++) if (site.Intersects(SiteOf(data.Parts[j]))) return false;
            total+=site.Cost;
        }
        return total==start+data.Delivered && Supported(data.Parts.Select(p=>(SiteOf(p),p.Y)));

        bool Inside(Vector2 p) => MathF.Abs(p.X)<=limit && MathF.Abs(p.Y)<=limit;
    }

    // Reconcile by stable ID, without replaying construction costs or testing
    // occupancy. A rider may already be passing through a saved open doorway.
    public void Restore(CampData data) {
        if (!Valid(data,ground.Continental) || data.Survival!=Survival) throw new ArgumentException("Invalid camp snapshot.",nameof(data));
        LayoutVersion++;
        var remaining=new Dictionary<string,Segment>(Parts.Count,StringComparer.Ordinal);
        foreach (var part in Parts) remaining.Add(part.Id,part);
        Parts.Clear();
        foreach (var saved in data.Parts) {
            Site site=SiteOf(saved);
            if (!remaining.Remove(saved.Id,out var part)){
                part=new Segment(saved.Id,site,saved.Y);
                Cover(site,1);
            }else if(part.Site!=site){
                Cover(part.Site,-1);
                Cover(site,1);
            }
            if (part.Body==null || part.Site!=site || part.Open!=saved.Open || part.Y!=saved.Y) {
                part.Site=site;
                part.Open=saved.Open;
                part.Y=saved.Y;
                DrawPart(part);
            }
            part.Items=saved.Items==null?null:new(saved.Items);
            Parts.Add(part);
        }
        foreach (var old in remaining.Values) {
            Cover(old.Site,-1);
            Root.RemoveChild(old.Body);
            old.Body.QueueFree();
        }
        RefreshSiding();
        StackId=data.StackId;
        TimberLeft=data.TimberLeft; Delivered=data.Delivered; LargestHaul=data.LargestHaul;
    }
    // Each connected roof needs a load path to at least one wall or door.
    // No arbitrary span limit. Removing the final support is blocked up front.
    static bool Supported(IEnumerable<(Site site,float y)> parts) {
        var heights=new Dictionary<Vector2,float>();
        var walls=new List<(Site,float)>();
        foreach(var (site,y) in parts){
            if(site.Kind==Piece.Roof)heights.Add(site.Xz,y);
            if(site.SupportsRoof)walls.Add((site,y));
        }
        if(heights.Count==0)return true;
        Queue<(Vector2,float)> pending=new();
        void Support(Vector2 center,float y) {
            if(heights.TryGetValue(center,out float roofY) && Math.Abs(y-roofY)<.18f){
                heights.Remove(center);
                pending.Enqueue((center,roofY));
            }
        }
        foreach(var (wall,y) in walls){
            var d=wall.Turned?Vector2.Right:Vector2.Down;
            Support(wall.Xz+d,y);Support(wall.Xz-d,y);
        }
        while(pending.TryDequeue(out var node)){
            var (p,y)=node;
            Support(p+Vector2.Right*2,y);Support(p+Vector2.Left*2,y);
            Support(p+Vector2.Up*2,y);Support(p+Vector2.Down*2,y);
        }
        return heights.Count==0;
    }
    public string CanRemove(Segment part){
        if(part==null || !Parts.Contains(part))return "That piece changed";
        if(part.Items?.Count>0)return "Empty the chest before dismantling";
        var s=part.Site;
        if(s.IsDeck){
            foreach(var p in Parts)if(p.Site.Xz==s.Xz){
                if(p.Site.Kind==Piece.Chest)return "Remove the chest first";
                if(s.Kind==Piece.Foundation&&p.Site.Kind==Piece.Floor)return "Remove the floor first";
            }
        }
        if((s.SupportsRoof||s.Kind==Piece.Roof)&&!Supported(Parts.Where(p=>p!=part).Select(p=>(p.Site,p.Y))))
            return "Support the roof or remove it first";
        return null;
    }
    static bool SharesEdge(Site a,Site b){
        var d=(a.Xz-b.Xz).Abs();
        if(a.IsTile&&b.IsTile)return (d.X==0&&d.Y==2)||(d.Y==0&&d.X==2);
        var tile=a.IsTile?a:b;
        var edge=a.IsTile?b:a;
        if(!tile.IsTile || !edge.SupportsRoof)return false;
        var local=edge.Local(tile.Xz).Abs();
        return local.X==0&&local.Y==1;
    }
    // Reuse a finished neighbour's datum so long floor runs and eaves meet.
    // A bare foundation has a little clearance above the land under its planks.
    public float HeightAt(Site s){
        float grade=ground.Height(s.Xz.X,s.Xz.Y);
        if(!s.IsTile&&!s.SupportsRoof)return grade;
        float? same=null,edge=null;
        foreach(var p in Parts){
            if(p.Site.IsDeck && p.Site.Xz==s.Xz){
                if(s.Kind==Piece.Chest && p.Site.Kind==Piece.Floor)return p.Y+.055f;
                same=p.Y;
            }
            if(p.Site.Kind!=Piece.Chest && Math.Abs(p.Y-grade)<=.31f && SharesEdge(p.Site,s)){
                if(s.Kind==Piece.Roof && (p.Site.SupportsRoof||p.Site.Kind==Piece.Roof))return p.Y;
                edge??=p.Y;
            }
        }
        return same??edge??(grade+(s.IsDeck?.065f:0));
    }
    public static Node3D Model(Piece kind,bool open,Color? tint=null) {
        if(kind>=Piece.Foundation)return Joinery.Model(kind,open,tint);
        if(kind==Piece.Shelter)return Timber.Shelter(tint);
        if(kind==Piece.Wall) return Timber.Make(2,false,false,tint);
        if(kind==Piece.StockGate) return Timber.Make(4,true,open,tint);
        var root=Timber.Make(2,true,open,tint);
        foreach(var k in new[]{-1.5f,1.5f}) {
            var side=Timber.Make(1,false,false,tint);
            root.AddChild(side); side.Position=new(k,0,0);
        }
        return root;
    }
    public static void Pose(Node3D model,Site s,float y) {
        model.Position=new(s.Xz.X,y,s.Xz.Y);
        model.Rotation=new(0,s.Turned?-Mathf.Pi/2:0,0);
    }
    public Site Snap(Vector2 hit,bool turn,Piece kind) => Grid(hit,turn,kind);
    private static Site Grid(Vector2 hit,bool turn,Piece kind) {
        // Anchor cells are 2 m. Adjacent wall/gate end points lie on the same lattice.
        Vector2 r=turn?Vector2.Down:Vector2.Right;
        var origin=new Vector2(0,-3)+(kind switch {
            Piece.Wall or Piece.Door=>r,
            Piece.Foundation or Piece.Floor or Piece.Roof or Piece.Chest=>Vector2.One,
            _=>Vector2.Zero
        });
        var v=hit-origin;
        return new Site(origin+new Vector2(Mathf.Round(v.X/2),Mathf.Round(v.Y/2))*2,turn,kind);
    }
    // Keep the same structural identity, cost and collider when converting
    // an exterior palisade to the weatherboards of a roofed building.
    readonly HashSet<Vector2> roofCells=new();
    public bool SidingAt(Site s){
        if(s.Kind!=Piece.Wall)return false;
        var normal=s.Turned?Vector2.Right:Vector2.Down;
        return roofCells.Contains(s.Xz+normal)||roofCells.Contains(s.Xz-normal);
    }
    void RefreshSiding(){
        roofCells.Clear();
        foreach(var p in Parts)if(p.Site.Kind==Piece.Roof)roofCells.Add(p.Site.Xz);
        foreach(var wall in Parts){
            if(wall.Site.Kind!=Piece.Wall||wall.Sided==SidingAt(wall.Site))continue;
            wall.Sided=!wall.Sided;
            var old=wall.Body.GetChild(0);
            wall.Body.RemoveChild(old);old.QueueFree();
            var model=wall.Sided?Joinery.Model(Piece.Wall,false):Model(Piece.Wall,false);
            wall.Body.AddChild(model);wall.Body.MoveChild(model,0);
        }
    }
    // A sharp box at ankle height can arrest a sliding capsule, especially
    // at walking speed. Give the step a short sloped collision lip. The flat
    // walking surface still covers the entire tile, including shared edges.
    static ConvexPolygonShape3D deckProfile;
    static Shape3D DeckProfile(){
        if(deckProfile!=null)return deckProfile;
        Vector3[] points=new Vector3[8];
        int i=0;
        foreach(int x in new[]{-1,1})foreach(int z in new[]{-1,1}){
            points[i++]=new(x,0,z);
            points[i++]=new(1.32f*x,-.282f,1.32f*z);
        }
        return deckProfile=new ConvexPolygonShape3D {Points=points,Margin=.002f};
    }
    private void DrawPart(Segment part) {
        if(part.Body!=null) {Root.RemoveChild(part.Body); part.Body.QueueFree();}
        var s=part.Site;
        var body=new StaticBody3D {Name=s.Kind.ToString(), CollisionLayer=4, CollisionMask=0};
        Root.AddChild(body); Pose(body,s,part.Y);
        part.Body=body;
        part.Sided=false;
        body.AddChild(Model(s.Kind,part.Open));
        void Box(float x,float w,float h) {
            var box=new BoxShape3D {Size=new Vector3(w,h+.45f,.36f)};
            body.AddChild(new CollisionShape3D{Shape=box,Position=new Vector3(x,(h-.45f)/2,0)});
        }
        void Block(Vector3 pos,Vector3 size){
            body.AddChild(new CollisionShape3D{Shape=new BoxShape3D {Size=size},Position=pos});
        }
        if(s.IsDeck){
            float top=s.Kind==Piece.Floor?.055f:0;
            body.AddChild(new CollisionShape3D{Shape=DeckProfile(),Position=Vector3.Up*top});
        }else if(s.Kind==Piece.Roof){
            foreach(int sign in new[]{-1,1})body.AddChild(new CollisionShape3D{
                Shape=new BoxShape3D{Size=new(1.18f,.12f,2)},Position=new(sign*.5f,2.47f,0),
                Rotation=new(0,0,-sign*Mathf.Atan(.62f))
            });
        }else if(s.Kind==Piece.Chest){
            Block(new(0,.415f,0),new(1.36f,.83f,.78f));
        }else if(s.Kind==Piece.Door){
            if(!part.Open)Box(0,2,2.15f);
            else {
                Box(-.85f,.3f,2.15f);Box(.85f,.3f,2.15f);
                Block(new(0,2.12f,0),new(1.4f,.08f,.32f));
            }
        }else if(s.Kind==Piece.Shelter){
            // Same wall boxes as Passable. Leave the front and interior
            // open, with two pitched slabs to keep cameras out of the roof.
            foreach(var (c,half) in Walls)
                body.AddChild(new CollisionShape3D {
                    Shape=new BoxShape3D{Size=new(half.X*2,3.18f,half.Y*2)}, Position=new(c.X,1.14f,c.Y)
                });
            foreach(int side in new[]{-1,1})
                body.AddChild(new CollisionShape3D {
                    Shape=new BoxShape3D{Size=new(2.45f,.17f,4.28f)}, Position=new(side*1.065f,3.27f,0),
                    Rotation=new(0,0,-side*Mathf.Atan(.56f))
                });
        }
        else if(s.Kind==Piece.Wall) Box(0,s.Width,2.15f);
        else {
            float w=(s.Width-part.Gap)*.5f;
            if(!part.Open) Box(0,s.Width,3.4f);
            else {Box(-2+w/2,w,3.4f);Box(2-w/2,w,3.4f);}
        }
    }
    // Coordinates relative to the center of the roof, open toward local +Z.
    static readonly (Vector2 center,Vector2 half)[] Walls={
        (new(-1.8f,0),new(.15f,1.95f)), (new(1.8f,0),new(.15f,1.95f)),
        (new(0,-1.8f),new(1.65f,.15f))
    };
    public bool Sheltered(Vector2 p) {
        foreach(var part in Parts)if(part.Site.Kind==Piece.Roof){
            var d=(part.Site.Xz-p).Abs();
            if(d.X<=1 && d.Y<=1)return true;
        }else if(part.Site.Kind==Piece.Shelter) {
            var local=part.Site.Local(p);
            if(Math.Abs(local.X)<1.65f && local.Y> -1.65f && local.Y<1.95f)return true;
        }
        return false;
    }
    private bool Occupied(Site s) {
        for(float d=-s.Width*.5f;d<=s.Width*.5f;d+=.2f)
            if(occupied(s.Xz+s.Axis*d,.22f))return true;
        return false;
    }
    public string Check(Site s,int? budget=null) {
        if(Parts.Count>=2048)return "Camp piece limit reached";
        if (!s.Xz.IsFinite() || !Enum.IsDefined(s.Kind)) return "Invalid building site";
        float y=HeightAt(s);
        // A save with a piece above this would be refused.
        if(y>Coast.Ceiling(ground.Continental))return "Too high to build";
        foreach(var other in Parts) if(s.Intersects(other.Site))return "Overlaps another piece";
        foreach(var p in Parts)if(p.Site.Xz==s.Xz&&s.IsDeck){
            if(p.Site.Kind==Piece.Chest)return "Move the chest first";
            if(p.Site.Kind==Piece.Floor&&s.Kind==Piece.Foundation)return "Lay a foundation before the floor";
        }
        if(s.Kind==Piece.Roof && !Parts.Any(p=>(p.Site.SupportsRoof||p.Site.Kind==Piece.Roof) &&
                SharesEdge(s,p.Site) && Math.Abs(p.Y-y)<.18f))return "Snap beside a wall, door or supported roof";
        float halfDepth=s.HalfDepth;
        for(float z=-halfDepth;z<=halfDepth;z+=.25f)
        for(float d=-s.Width*.5f;d<=s.Width*.5f;d+=.25f) {
            var p=s.Xz+s.Axis*d+new Vector2(-s.Axis.Y,s.Axis.X)*z;
            var h=ground.Height(p.X,p.Y);
            if(!ground.OnMap(p.X,p.Y)||h<.35f)return "Needs dry land";
            if(Math.Abs(h-y)>.32f)return "Level the ground first";
            if(flora.Blocked(p.X,p.Y,.23f))return "Rock or tree in the way";
            if(s.HalfDepth>0 && occupied(p,.18f))return "Make room here";
        }
        if(s!=Grid(s.Xz,s.Turned,s.Kind))return "Align to the build grid";
        if(s.HalfDepth==0 && Occupied(s))return "Make room here";
        if(!Survival && s.Near(Depot,.88f))return "Leave room for the timber stack";
        int supply=budget??TimberLeft;
        return supply<s.Cost ? $"Need {s.Cost-supply} more timber   ·   {supply} available" : null;
    }
    public Segment Place(Site s) {
        if(Check(s)!=null) return null;
        var part=new Segment(s,HeightAt(s)); Parts.Add(part);
        LayoutVersion++;TimberLeft-=s.Cost; DrawPart(part);
        Cover(s,1);
        if(s.Kind is Piece.Wall or Piece.Roof)RefreshSiding();
        return part;
    }
    public void Remove(Segment part) {
        if(CanRemove(part)!=null || !Parts.Remove(part))return;
        LayoutVersion++;TimberLeft+=part.Site.Cost; Root.RemoveChild(part.Body); part.Body.QueueFree();
        Cover(part.Site,-1);
        if(part.Site.Kind==Piece.Roof)RefreshSiding();
    }
    public string Toggle(Segment part) {
        if(!Parts.Contains(part))return "Gate no longer present";
        if(!part.Site.Opens)return "Aim at a door or gate";
        if(part.Open && Occupied(part.Site))return "Clear the doorway first";
        LayoutVersion++;part.Open=!part.Open;DrawPart(part);return null;
    }
    public string Refit(Segment part) {
        if(!Parts.Contains(part))return "Gate no longer present";
        if(!part.Site.IsGate)return "Aim at a gate";
        var next=part.Site with { Kind=part.Site.Kind==Piece.FootGate ? Piece.StockGate : Piece.FootGate };
        if(next.Cost > TimberLeft+part.Site.Cost)return "Need four more timber";
        if(part.Open && next.Kind==Piece.FootGate && Occupied(next))return "Clear the doorway first";
        LayoutVersion++;TimberLeft+=part.Site.Cost-next.Cost;part.Site=next;DrawPart(part);return null;
    }
    public bool Passable(Vector2 p,float r) {
        // Even a four-metre shelter fits inside a three-metre radius.
        float limit=(3+r)*(3+r);
        foreach(var part in Parts)
            if(!part.Site.IsDeck && part.Site.Xz.DistanceSquaredTo(p)<=limit && !Fits(part,p,r))return false;
        return true;
    }
    // Whether somebody this wide has room beside or inside one piece.
    internal static bool Fits(Segment part,Vector2 p,float r) {
        if(part.Site.IsDeck)return true;
        if(part.Site.Kind==Piece.Roof)return !(r>.65f&&part.Site.Near(p,r));
        var local=part.Site.Local(p);
        if(part.Site.Kind==Piece.Shelter){
            foreach(var (center,half) in Walls){
                var delta=((local-center).Abs()-half).Max(Vector2.Zero);
                if(delta.LengthSquared()<r*r)return false;
            }
            return true;
        }
        return !part.Site.Near(p,r) || part.Open && Math.Abs(local.X)+r<=part.Gap*.5f;
    }
    public string CanLevel(Vector2 p,float radius) {
        if(!ground.OnMap(p.X,p.Y)||ground.Height(p.X,p.Y)<.5f)return "Needs dry land";
        foreach(var part in Parts)if(part.Site.Near(p,radius+.5f))return "Too close to a foundation";
        if(!Survival && Depot.DistanceTo(p)<radius+1.4f)return "Too close to the timber stack";
        if(occupied(p,radius))return "Clear the work area";
        return null;
    }
}
