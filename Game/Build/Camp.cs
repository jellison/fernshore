using Godot;
using System;
using System.Collections.Generic;

// All dimensions in metres. Both gate types occupy the same two wall bays.
// Changing the opening therefore leaves every adjacent snap joint intact.
public enum Piece { Wall, FootGate, StockGate, Shelter }
public readonly record struct Site(Vector2 Xz, bool Turned, Piece Kind) {
    public float Width => Kind == Piece.Wall ? 2f : 4f;
    public int Cost => Kind switch { Piece.Wall => 4, Piece.FootGate or Piece.Shelter => 8, _ => 12 };
    public bool IsGate => Kind is Piece.FootGate or Piece.StockGate;
    public float DistanceTo(Vector2 p) {
        var q=Local(p).Abs();
        return new Vector2(Math.Max(0,q.X-Width/2), Math.Max(0,q.Y-(Kind==Piece.Shelter?2f:0))).Length();
    }
    public Vector2 Axis => Turned ? Vector2.Down : Vector2.Right;
    public Vector2 End(float sign) => Xz + Axis * sign * Width / 2;
    public Vector2 Local(Vector2 p) => Turned ? new(p.Y-Xz.Y,Xz.X-p.X) : p-Xz;
    public bool Near(Vector2 p,float extra) {
        var q=Local(p);
        float u=Math.Max(Math.Abs(q.X)-Width/2,0), v=Math.Max(Math.Abs(q.Y)-(Kind==Piece.Shelter?2f:.18f),0);
        return u*u+v*v < extra*extra;
    }
    public bool Intersects(Site other) {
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
public sealed record PartData(string Id, float X, float Z, bool Turned, Piece Kind, bool Open, float Y);
public sealed record CampData(string StackId, int TimberLeft, PartData[] Parts, int Delivered=0);

public sealed class Segment {
    public string Id { get; }
    public Site Site;
    public bool Open;
    public StaticBody3D Body;
    public float Y;
    public Segment(Site site, float y) : this(Guid.NewGuid().ToString("N"),site,y) { }
    internal Segment(string id, Site site, float y) { Id=id; Site=site; Y=y; }
    public float Gap => !Open ? 0 : Site.Kind==Piece.FootGate ? 1.46f : 3.46f;
}
public sealed class Camp {
    private const int InitialTimber = 64;
    public static readonly Vector2 Depot=new(3.5f,6.5f);
    public const float BuildRadius=21;
    public static bool InRange(Site site)=>site.Xz.DistanceTo(Depot)<=BuildRadius;
    // Net timber imported across the building ledger boundary. Salvaging
    // far from camp credits the satchel and debits this ledger in one action.
    public int Delivered {get;private set;}
    public bool CanReceive(int n)=>n>=0 && n<=Cargo.MaxStack-(InitialTimber+Delivered);
    public bool Exchange(int n){
        if(n<0?-n>TimberLeft:!CanReceive(n))return false;
        Delivered+=n; TimberLeft+=n;
        return true;
    }
    public readonly List<Segment> Parts = new();
    public string StackId { get; private set; } = Guid.NewGuid().ToString("N");
    public int TimberLeft { get; private set; } = InitialTimber;
    public readonly Node3D Root;
    readonly Coast ground;
    readonly Flora flora;
    readonly Func<Vector2,float,bool> occupied;
    public Camp(Node3D parent,Coast terrain,Flora vegetation,Func<Vector2,float,bool> actorAt) {
        ground=terrain; flora=vegetation; occupied=actorAt;
        Root=new Node3D{Name="Camp"}; parent.AddChild(Root);
    }
    public CampData Capture() {
        var snapshot = new PartData[Parts.Count];
        for (int i=0; i<Parts.Count; i++) {
            var part=Parts[i];
            var site=part.Site;
            snapshot[i]=new PartData(part.Id,site.Xz.X,site.Xz.Y,site.Turned,site.Kind,part.Open,part.Y);
        }
        return new CampData(StackId,TimberLeft,snapshot,Delivered);
    }

    private static Site SiteOf(PartData part) => new(new Vector2(part.X,part.Z),part.Turned,part.Kind);

    // Check the entire message before changing either bodies or timber. All legal
    // sites have both endpoints on the 2 m lattice and inside the playable coast.
    public static bool Valid(CampData data) {
        if (data?.Parts==null || data.Parts.Length>2048 || data.Delivered is < -InitialTimber or > Cargo.MaxStack-InitialTimber ||
            data.TimberLeft<0 || data.TimberLeft>Cargo.MaxStack) return false;
        var ids=new HashSet<Guid>();
        bool Unique(string id) => id?.Length==32 && Guid.TryParseExact(id,"N",out var value)
                                   && value!=Guid.Empty && ids.Add(value);
        if (!Unique(data.StackId)) return false;
        int total=data.TimberLeft;
        for (int i=0; i<data.Parts.Length; i++) {
            PartData part=data.Parts[i];
            if (part==null || !Unique(part.Id) || !Enum.IsDefined(part.Kind) ||
                (part.Open && part.Kind is Piece.Wall or Piece.Shelter) ||
                !float.IsFinite(part.Y) || part.Y<.35f || part.Y>64f) return false;
            var site=SiteOf(part);
            if (!site.Xz.IsFinite() || !Inside(site.End(-1)) || !Inside(site.End(1)) ||
                site!=Grid(site.Xz,site.Turned,site.Kind) ||
                site.Kind==Piece.Shelter && (site.Xz.Abs().X>108 || site.Xz.Abs().Y>108 || site.Near(Depot,.88f))) return false;
            for (int j=0; j<i; j++) if (site.Intersects(SiteOf(data.Parts[j]))) return false;
            total+=site.Cost;
        }
        return total==InitialTimber+data.Delivered;

        static bool Inside(Vector2 p) => MathF.Abs(p.X)<=110f && MathF.Abs(p.Y)<=110f;
    }

    // Reconcile by stable ID, without replaying construction costs or testing
    // occupancy. A rider may already be passing through a saved open doorway.
    public void Restore(CampData data) {
        if (!Valid(data)) throw new ArgumentException("Invalid camp snapshot.",nameof(data));
        var remaining=new Dictionary<string,Segment>(Parts.Count,StringComparer.Ordinal);
        foreach (var part in Parts) remaining.Add(part.Id,part);
        Parts.Clear();
        foreach (var saved in data.Parts) {
            Site site=SiteOf(saved);
            if (!remaining.Remove(saved.Id,out var part))
                part=new Segment(saved.Id,site,saved.Y);
            if (part.Body==null || part.Site!=site || part.Open!=saved.Open || part.Y!=saved.Y) {
                part.Site=site;
                part.Open=saved.Open;
                part.Y=saved.Y;
                DrawPart(part);
            }
            Parts.Add(part);
        }
        foreach (var old in remaining.Values) {
            Root.RemoveChild(old.Body);
            old.Body.QueueFree();
        }
        StackId=data.StackId;
        TimberLeft=data.TimberLeft; Delivered=data.Delivered;
    }
    public float HeightAt(Site s) => ground.Height(s.Xz.X,s.Xz.Y);
    public static Node3D Model(Piece kind,bool open,Color? tint=null) {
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
        var origin=new Vector2(0,-3)+(kind==Piece.Wall?r:Vector2.Zero);
        var v=hit-origin;
        return new Site(origin+new Vector2(Mathf.Round(v.X/2),Mathf.Round(v.Y/2))*2,turn,kind);
    }
    private void DrawPart(Segment part) {
        if(part.Body!=null) {Root.RemoveChild(part.Body); part.Body.QueueFree();}
        var s=part.Site;
        var body=new StaticBody3D {Name=s.Kind.ToString(), CollisionLayer=4, CollisionMask=0};
        Root.AddChild(body); Pose(body,s,part.Y);
        part.Body=body;
        body.AddChild(Model(s.Kind,part.Open));
        void Box(float x,float w,float h) {
            var box=new BoxShape3D {Size=new Vector3(w,h+.45f,.36f)};
            body.AddChild(new CollisionShape3D{Shape=box,Position=new Vector3(x,(h-.45f)/2,0)});
        }
        if(s.Kind==Piece.Shelter){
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
        foreach(var part in Parts)if(part.Site.Kind==Piece.Shelter) {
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
        foreach(var other in Parts) if(s.Intersects(other.Site))return "Overlaps another piece";
        float halfDepth=s.Kind==Piece.Shelter?2:0;
        for(float z=-halfDepth;z<=halfDepth;z+=.25f)
        for(float d=-s.Width*.5f;d<=s.Width*.5f;d+=.25f) {
            var p=s.Xz+s.Axis*d+new Vector2(-s.Axis.Y,s.Axis.X)*z;
            var h=ground.Height(p.X,p.Y);
            if(!ground.OnMap(p.X,p.Y)||h<.35f)return "Needs dry land";
            if(Math.Abs(h-y)>.32f)return "Level the ground first";
            if(flora.Blocked(p.X,p.Y,.23f))return "Rock or tree in the way";
            if(s.Kind==Piece.Shelter && occupied(p,.18f))return "Make room here";
        }
        if(s!=Grid(s.Xz,s.Turned,s.Kind))return "Align to the build grid";
        if(s.Kind!=Piece.Shelter && Occupied(s))return "Make room here";
        if(s.Near(Depot,.88f))return "Leave room for the timber stack";
        return (budget??TimberLeft)<s.Cost ? (InRange(s)?"More timber needed":"Carry timber here   ·   Outside camp") : null;
    }
    public Segment Place(Site s) {
        if(Check(s)!=null) return null;
        var part=new Segment(s,HeightAt(s)); Parts.Add(part);
        TimberLeft-=s.Cost; DrawPart(part);
        return part;
    }
    public void Remove(Segment part) {
        if(!Parts.Remove(part)) return;
        TimberLeft+=part.Site.Cost; Root.RemoveChild(part.Body); part.Body.QueueFree();
    }
    public string Toggle(Segment part) {
        if(!Parts.Contains(part))return "Gate no longer present";
        if(!part.Site.IsGate)return "Aim at a gate";
        if(part.Open && Occupied(part.Site))return "Clear the doorway first";
        part.Open=!part.Open;DrawPart(part);return null;
    }
    public string Refit(Segment part) {
        if(!Parts.Contains(part))return "Gate no longer present";
        if(!part.Site.IsGate)return "Aim at a gate";
        var next=part.Site with { Kind=part.Site.Kind==Piece.FootGate ? Piece.StockGate : Piece.FootGate };
        if(next.Cost > TimberLeft+part.Site.Cost)return "Need four more timber";
        if(part.Open && next.Kind==Piece.FootGate && Occupied(next))return "Clear the doorway first";
        TimberLeft+=part.Site.Cost-next.Cost;part.Site=next;DrawPart(part);return null;
    }
    public bool Passable(Vector2 p,float r) {
        foreach(var part in Parts) {
            var local=part.Site.Local(p);
            if(part.Site.Kind==Piece.Shelter){
                foreach(var (center,half) in Walls){
                    var delta=((local-center).Abs()-half).Max(Vector2.Zero);
                    if(delta.LengthSquared()<r*r)return false;
                }
                continue;
            }
            if(part.Site.Near(p,r)&&(!part.Open || Math.Abs(local.X)+r>part.Gap*.5f))return false;
        }
        return true;
    }
    public string CanLevel(Vector2 p,float radius) {
        if(!ground.OnMap(p.X,p.Y)||ground.Height(p.X,p.Y)<.5f)return "Needs dry land";
        foreach(var part in Parts)if(part.Site.Near(p,radius+.5f))return "Too close to a foundation";
        if(Depot.DistanceTo(p)<radius+1.4f)return "Too close to the timber stack";
        if(occupied(p,radius))return "Clear the work area";
        return null;
    }
}
