using Godot;
using System;
using System.Collections.Generic;

// All dimensions in metres. Both gate types occupy the same two wall bays.
// Changing the opening therefore leaves every adjacent snap joint intact.
public enum Piece { Wall, FootGate, StockGate }
public readonly record struct Site(Vector2 Xz, bool Turned, Piece Kind) {
    public float Width => Kind == Piece.Wall ? 2f : 4f;
    public int Cost => Kind switch { Piece.Wall => 4, Piece.FootGate => 8, _ => 12 };
    public Vector2 Axis => Turned ? Vector2.Down : Vector2.Right;
    public Vector2 End(float sign) => Xz + Axis * sign * Width / 2;
    public Vector2 Local(Vector2 p) => Turned ? new(p.Y-Xz.Y,Xz.X-p.X) : p-Xz;
    public bool Near(Vector2 p,float extra) {
        var q=Local(p);
        float u=Math.Max(Math.Abs(q.X)-Width/2,0), v=Math.Max(Math.Abs(q.Y)-.18f,0);
        return u*u+v*v < extra*extra;
    }
    public bool Intersects(Site other) {
        var q=Local(other.Xz);
        if (Turned==other.Turned) return Math.Abs(q.X)<(Width+other.Width)*.5f-.01f && Math.Abs(q.Y)<.35f;
        // Right angle joins can share an endpoint. Interior crossings cannot.
        return Math.Abs(q.X)<Width/2-.01f && Math.Abs(q.Y)<other.Width/2+.1f ||
               Math.Abs(q.Y)<other.Width/2-.01f && Math.Abs(q.X)<Width/2+.1f;
    }
}
public sealed class Segment {
    public Site Site;
    public bool Open;
    public StaticBody3D Body;
    public float Y;
    public Segment(Site site, float y) {Site=site; Y=y;}
    public float Gap => !Open ? 0 : Site.Kind==Piece.FootGate ? 1.46f : 3.46f;
}
public sealed class Camp {
    public readonly List<Segment> Parts = new();
    public int TimberLeft { get; private set; } = 64;
    public readonly Node3D Root;
    readonly Coast ground;
    readonly Flora flora;
    readonly Func<Vector2,float,bool> occupied;
    public Camp(Node3D parent,Coast terrain,Flora vegetation,Func<Vector2,float,bool> actorAt) {
        ground=terrain; flora=vegetation; occupied=actorAt;
        Root=new Node3D{Name="Camp"}; parent.AddChild(Root);
    }
    public float HeightAt(Site s) => ground.Height(s.Xz.X,s.Xz.Y);
    public static Node3D Model(Piece kind,bool open,Color? tint=null) {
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
    public Site Snap(Vector2 hit,bool turn,Piece kind) {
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
        if(s.Kind==Piece.Wall) Box(0,s.Width,2.15f);
        else {
            float w=(s.Width-part.Gap)*.5f;
            if(!part.Open) Box(0,s.Width,3.4f);
            else {Box(-2+w/2,w,3.4f);Box(2-w/2,w,3.4f);}
        }
    }
    private bool Occupied(Site s) {
        for(float d=-s.Width*.5f;d<=s.Width*.5f;d+=.2f)
            if(occupied(s.Xz+s.Axis*d,.22f))return true;
        return false;
    }
    public string Check(Site s) {
        float y=HeightAt(s);
        foreach(var other in Parts) if(s.Intersects(other.Site))return "Overlaps another piece";
        for(float d=-s.Width*.5f;d<=s.Width*.5f;d+=.25f) {
            var p=s.Xz+s.Axis*d;
            var h=ground.Height(p.X,p.Y);
            if(!ground.OnMap(p.X,p.Y)||h<.35f)return "Needs dry land";
            if(Math.Abs(h-y)>.32f)return "Level the ground first";
            if(flora.Blocked(p.X,p.Y,.23f))return "Rock or tree in the way";
        }
        if(Occupied(s))return "Make room here";
        return TimberLeft<s.Cost ? "More timber needed" : null;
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
        if(part.Site.Kind==Piece.Wall)return "Aim at a gate";
        if(part.Open && Occupied(part.Site))return "Clear the doorway first";
        part.Open=!part.Open;DrawPart(part);return null;
    }
    public string Refit(Segment part) {
        if(part.Site.Kind==Piece.Wall)return "Aim at a gate";
        var next=part.Site with { Kind=part.Site.Kind==Piece.FootGate ? Piece.StockGate : Piece.FootGate };
        if(next.Cost > TimberLeft+part.Site.Cost)return "Need four more timber";
        if(part.Open && next.Kind==Piece.FootGate && Occupied(next))return "Clear the doorway first";
        TimberLeft+=part.Site.Cost-next.Cost;part.Site=next;DrawPart(part);return null;
    }
    public bool Passable(Vector2 p,float r) {
        foreach(var part in Parts) {
            var local=part.Site.Local(p);
            if(part.Site.Near(p,r)&&(!part.Open || Math.Abs(local.X)+r>part.Gap*.5f))return false;
        }
        return true;
    }
    public string CanLevel(Vector2 p,float radius) {
        if(!ground.OnMap(p.X,p.Y)||ground.Height(p.X,p.Y)<.5f)return "Needs dry land";
        foreach(var part in Parts)if(part.Site.Near(p,radius+.5f))return "Too close to a foundation";
        if(occupied(p,radius))return "Clear the work area";
        return null;
    }
}
