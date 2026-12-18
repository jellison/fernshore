using Godot;
using System;

public partial class Expedition {
    public int CheckShelter(){
        if(!IsTesting)throw new InvalidOperationException("Shelter checks require a disposable coast");
        int count=0;
        void Check(bool ok,string label){
            if(!ok)throw new InvalidOperationException(label);
            GD.Print("PASS  "+label);count++;
        }
        var center=new Vector2(-6,5);
        bool occupied=true;
        var camp=new Camp(island,Land,Trees,(p,r)=>occupied&&p.DistanceTo(center+new Vector2(1.8f,-1.25f))<r+PlayerRadius);
        try{
            var site=camp.Snap(center+new Vector2(.51f,-.13f),false,Piece.Shelter);
            Check(site.Xz==center && site.Cost==8 && !site.IsGate,"Shelter snaps to two bays for eight timber");
            Check(camp.Place(site)==null && camp.TimberLeft==64,"A traveler in the far corner prevents building");
            occupied=false;
            var shelter=camp.Place(site);
            Check(shelter!=null && camp.TimberLeft==56 && camp.Sheltered(center) &&
                !camp.Sheltered(center+Vector2.Down*2.1f),"Placing a roof creates shelter only under its footprint");
            Check(camp.Passable(center,PlayerRadius) && camp.Passable(center+Vector2.Down*1.9f,PlayerRadius) &&
                !camp.Passable(center+Vector2.Up*1.9f,PlayerRadius) && !camp.Passable(center+Vector2.Right*1.9f,PlayerRadius),
                "The front is open and the rear and side walls block movement");
            var fence=new Site(center+Vector2.Right,false,Piece.Wall);
            Check(camp.Place(fence)==null && camp.CanLevel(center,BrushRadius)!=null &&
                camp.Refit(shelter)!=null && camp.Toggle(shelter)!=null && camp.TimberLeft==56,
                "A shelter prevents interior fences, foundation edits and gate actions without debiting timber");
            var snapshot=camp.Capture();
            Check(Camp.Valid(snapshot) && !Camp.Valid(snapshot with {Parts=new[]{snapshot.Parts[0] with{Open=true}}}),
                "Saved shelter validates and cannot be marked as an open gate");
            camp.Remove(shelter);camp.Remove(shelter);
            Check(camp.TimberLeft==64 && !camp.Sheltered(center),"Dismantling returns eight timber once and removes shelter");
            camp.Restore(snapshot);
            Check(camp.Parts.Count==1 && camp.Parts[0].Id==shelter.Id && camp.Sheltered(center) && camp.TimberLeft==56,
                "A restored shelter has the same identity, footprint and cost");
            camp.Remove(camp.Parts[0]);
            var rotated=camp.Place(site with {Turned=true});
            Check(rotated!=null && camp.Passable(center+Vector2.Left*1.9f,PlayerRadius) &&
                !camp.Passable(center+Vector2.Down*1.9f,PlayerRadius),
                "Rotating the shelter also rotates its open side and collision");
            return count;
        }finally{
            island.RemoveChild(camp.Root);
            camp.Root.QueueFree();
        }
    }
}
