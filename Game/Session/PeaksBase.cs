using Godot;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

// PROTOTYPE. Builds a camp on the summit in a real saved world, through the hammer
// menu, the hoe and the same commands a player gives, and looks for it again after
// the world is reopened. --peaks-base=build or --peaks-base=check, look E2 only.
public partial class Expedition
{
    static readonly Vector2 Hall=new(739,1276),Lean=new(748,1267),Gate=new(752,1287);

    string CampReport()=>string.Join("\n",Stock.Parts.OrderBy(p=>p.Id,StringComparer.Ordinal).Select(p=>
            $"{p.Site.Kind} {p.Site.Xz.X:0},{p.Site.Xz.Y:0} {p.Y:0.00} {(p.Open?"open":"")}{(p.Items==null?"":string.Join("+",p.Items.OrderBy(i=>i.Key).Select(i=>i.Key+i.Value)))}"))+
        "\nground "+string.Join(" ",new[]{Hall,Lean,Gate,Hall+new Vector2(-4,-4),Hall+new Vector2(4,4)}.Select(p=>$"{Land.Height(p.X,p.Y):0.00}"))+
        $"\nedited {Land.CaptureEdits().Count}  dropped {Danger.Caches.Count(c=>c.Loose)}";

    internal async void PeaksBase(string stage)
    {
        try
        {
            string note=Path.Combine(OS.GetEnvironment("FERNSHORE_SHOTS"),"summit-base.txt");
            await Step(60);SetPause(false);
            if(stage=="check")
            {
                string now=CampReport(),was=File.ReadAllText(note);
                GD.Print($"BASE reopened at ({Walker.Position.X:0.0},{Walker.Position.Y:0.0},{Walker.Position.Z:0.0}), {Stock.Parts.Count} pieces");
                GD.Print("BASE "+(now==was?"same as before the save":"DIFFERENT from before the save\n"+was+"\n--- now\n"+now));
                Walker.Position=Surface(new(747,1276),.06f);await Step(20);
                var door=Stock.Parts.Single(p=>p.Site.Kind==Piece.Door);
                if(!door.Open){await AimAt(Surface(door.Site.Xz,1.2f));Tap(Key.E);await Step(3);}
                await Walk(new(740,1276));
                GD.Print($"BASE walked through the door to ({Walker.Position.X:0.0},{Walker.Position.Z:0.0}) {Walker.Position.Y:0.00} m, on the floor {Walker.IsOnFloor()}, under a roof {Stock.Sheltered(Flat(Walker.Position))}");
                RequestExit(now==was?0:1);return;
            }
            int clicked=0,ordered=0,refused=0;
            bool Do(Operation op)
            {
                long before=LastSeq(me.Id);Issue(op);
                var r=history[me.Id][^1];bool ok=r.Seq>before && r.Ok;
                if(!ok){refused++;GD.Print($"BASE refused {op.Op} {op.Kind} at ({op.X},{op.Z}): {r.Note}");}
                return ok;
            }
            void Point(Vector2 at){using var e=new InputEventMouseButton{Position=at,ButtonIndex=MouseButton.Left,Pressed=true};_Input(e);}
            async Task Stand(Vector2 at){Walker.Position=Surface(at,.05f);Walker.Velocity=Vector3.Zero;StreamWorld(true);me.Hp=100;await Step(6);}
            // The materials are given. Everything after that is play.
            foreach(var tool in new[]{"hammer","hoe"})me.Bag.TryAdd(tool,1);
            BindSlot(0,"hammer");BindSlot(1,"hoe");
            await Stand(new(747,1276));
            float top=Mathf.Snapped(Land.Height(Hall.X,Hall.Y),.01f);
            GD.Print($"BASE standing at {Walker.Position.Y:0.0} m, floor of the hall {top:0.00} m");
            Tap(Key.Key2);await Step(3);
            int strokes=0;
            async Task Even(Vector2 mid,float half,float height)
            {
                for(float z=-half;z<=half+.01f;z+=2)for(float x=-half;x<=half+.01f;x+=2)
                {
                    var p=mid+new Vector2(x,z);
                    await Stand(p+new Vector2(5.6f,.4f));
                    if(strokes==0)
                    {
                        // The first with the mouse.
                        await AimAt(Surface(p));await Step(10);long rev=Revision;Click();await Step(4);
                        GD.Print($"BASE hoe by hand: {(Revision>rev?"ground changed":"NOTHING, "+Hint)}, ground {Land.Height(Aim.X,Aim.Y):0.00} m");
                    }
                    if(Do(new Operation("level",X:p.X,Z:p.Y,Height:height)))strokes++;
                }
            }
            await Even(Hall,4,top);
            await Even(Lean,3,Mathf.Snapped(Land.Height(Lean.X,Lean.Y),.01f));
            await Even(Gate,2,Mathf.Snapped(Land.Height(Gate.X,Gate.Y),.01f));
            GD.Print($"BASE {strokes} strokes of the hoe, ground under the hall {Land.Height(Hall.X-3,Hall.Y-3):0.00} to {Land.Height(Hall.X+3,Hall.Y+3):0.00} m");
            Tap(Key.Key1);await Step(3);
            async Task Put(Piece kind,Tool tool,Vector2 at,bool turned=false)
            {
                me.Bag["timber"]=20;
                Click(MouseButton.Right);await Step(2);
                Point(Hud.BuildCell(tool).GetCenter());await Step(2);
                if(kind==Piece.StockGate && !Wide)Tap(Key.G);
                if(rotate!=turned)Tap(Key.R);
                await AimAt(Surface(at,.1f));
                int n=Stock.Parts.Count;
                if(Valid && Proposal==new Site(at,turned,kind)){Click();await Step(2);}
                if(Stock.Parts.Count>n){clicked++;return;}
                if(Do(new Operation("place",X:at.X,Z:at.Y,Kind:kind,Turned:turned)))ordered++;
            }
            await Stand(new(746,1276));
            var cells=(from z in new[]{-2,0,2} from x in new[]{-2,0,2} select Hall+new Vector2(x,z)).ToArray();
            foreach(var c in cells)await Put(Piece.Foundation,Tool.Foundation,c);
            foreach(var c in cells)await Put(Piece.Floor,Tool.Floor,c);
            foreach(int k in new[]{-2,0,2})
            {
                await Put(Piece.Wall,Tool.Wall,Hall+new Vector2(-3,k),true);
                await Put(Piece.Wall,Tool.Wall,Hall+new Vector2(k,-3));
                await Put(Piece.Wall,Tool.Wall,Hall+new Vector2(k,3));
                if(k!=0)await Put(Piece.Wall,Tool.Wall,Hall+new Vector2(3,k),true);
            }
            await Put(Piece.Door,Tool.Door,Hall+new Vector2(3,0),true);
            foreach(var c in cells.OrderByDescending(c=>c.X))await Put(Piece.Roof,Tool.Roof,c);
            await Put(Piece.Chest,Tool.Chest,Hall+new Vector2(-2,-2));
            await Stand(Lean+new Vector2(0,6));
            await Put(Piece.Shelter,Tool.Shelter,Lean);
            await Stand(Gate+new Vector2(0,-6));
            await Put(Piece.StockGate,Tool.Gate,Gate);
            foreach(int x in new[]{-3,3})await Put(Piece.Wall,Tool.Wall,Gate+new Vector2(x,0));
            GD.Print($"BASE {clicked} pieces placed with the mouse, {ordered} by the same command alone, {refused} refusals");
            GD.Print("BASE pieces: "+string.Join(", ",Stock.Parts.GroupBy(p=>p.Site.Kind).Select(g=>$"{g.Count()} {g.Key}")));
            // Open the door, use the chest, drop something, take a piece down and put it back.
            await Stand(new(746,1276));Tap(Key.Q);await Step(3);
            var way=Stock.Parts.FirstOrDefault(p=>p.Site.Kind==Piece.Door);
            await AimAt(Surface(way.Site.Xz,1.2f));Tap(Key.E);await Step(3);
            GD.Print($"BASE E at the door: open {way.Open}");
            await Walk(new(740,1276));
            GD.Print($"BASE inside at {Walker.Position.Y:0.00} m, on the floor {Walker.IsOnFloor()}, under a roof {Stock.Sheltered(Flat(Walker.Position))}");
            me.Bag["timber"]=20;var box=Stock.Parts.First(p=>p.Site.Kind==Piece.Chest);
            Do(new Operation("transfer",box.Id,Item:"timber",Incoming:true,Count:12,Expected:ChestStamp(me,box,"timber")));
            await Stand(new(747,1281));
            Do(new Operation("drop",me.Id,Item:"timber",Count:3,Expected:Have("timber").ToString()));
            Tap(Key.Key1);await Step(3);
            var spare=Stock.Parts.First(p=>p.Site.Kind==Piece.Shelter);
            await Stand(Lean+new Vector2(0,6));
            bool gone=Do(ForPiece("remove",spare));await Put(Piece.Shelter,Tool.Shelter,Lean);
            GD.Print($"BASE shelter taken down {gone} and put back {Stock.Parts.Any(p=>p.Site.Kind==Piece.Shelter)}");
            await Stand(new(746,1276));me.Bag.Remove("timber");
            await Step(30);
            Tap(Key.F5);await Step(5);
            GD.Print($"BASE save: {SaveStatus}, world {WorldId}, blocked {saveBlocked}");
            File.WriteAllText(note,CampReport());
            RequestExit(0);
        }
        catch(Exception e){GD.PrintErr("BASE failed: "+e);RequestExit(1);}
    }

    // Opens the world the camp was built in, for pictures. PEAKS_CAMP is its save folder.
    void OpenCamp()
    {
        if(OS.GetEnvironment("PEAKS_CAMP") is not {Length:>0} folder)return;
        using var disk=new WorldStore(folder);
        var file=Directory.GetFiles(Path.Combine(folder,"worlds"),"*.json").First();
        var saved=disk.ReadNamed(Path.GetFileNameWithoutExtension(file));
        Rebuild(saved.State.Seed,true,saved.State.WorldName);LoadDisk(saved);
    }
}
