using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

public partial class Expedition
{
    public async Task<int> CheckForage()
    {
        if(!IsTesting)throw new InvalidOperationException();
        int count=0;
        void Check(bool ok,string message)
        {
            Expect(ok,message);
            count++;
        }
        Rebuild(11209,true,"Glade");
        SetPause(false);
        await Step(12);
        int i=Array.FindIndex(field.Spots,p=>p.Kind=="wood");
        var patch=field.Spots[i];
        var site=patchArt[i];
        var whole=site.Mesh;
        var start=field with { Spots=field.Spots.ToArray() };
        Check(patchArt.All(a=>a.Gatherable && a.Mesh.GetSurfaceCount()==1),
            "One surface on each fresh gathering site");
        me.Bag["wood"]=Cargo.MaxStack;
        Issue(new Operation("gather",patch.Id));
        Check(site.Gatherable && Have("wood")==Cargo.MaxStack && clippings.Count==0,
            "A full stack leaves the patch intact and silent");
        me.Bag.Clear();
        await AimAt(Surface(Xz(patch),.23f));
        Tap(Key.E);
        await Step(4);
        Issue(new Operation("gather",patch.Id));
        var cut=site.Mesh;
        Check(plant?.Id!=patch.Id && Have("wood")==2 && site.Spent && !site.Gatherable &&
            site.Visible && cut!=whole && clippings.Count==1,
            "The patch sheds one burst, loses its prompt and shows debris");
        await Step(78);
        Check(clippings.Count==0 && site.GetChildCount()==0 && !site.Gatherable,
            "Harvest effects are released while the patch rests");
        var saved=field;
        SetField(start);
        SetField(saved);
        Check(site.Mesh==cut && !site.Gatherable && clippings.Count==0,
            "Loading a cut site shows the remains without a second impact");
        SetField(start);
        ReceiveField(saved);
        ReceiveField(saved);
        Check(clippings.Count==1 && !site.Gatherable,
            "A live co-op field change plays once even on a repeated snapshot");
        await Step(76);
        Seconds=saved.Spots[i].Ready;
        RefreshVisibility();
        Check(site.Mesh==whole && site.Gatherable && clippings.Count==0,
            "The existing deadline restores the same whole variant");
        var chest=Stock.Snap(Xz(patch),false,Piece.Chest);
        Stock.Exchange(chest.Cost);
        var box=Stock.Place(chest);
        RefreshVisibility();
        Check(box!=null && !site.Visible && !site.Gatherable && clippings.Count==0,
            "Construction hides the site without triggering a harvest");
        return count;
    }
}
