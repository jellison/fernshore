using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// Who needs which land, and who stays off one that is not ready. Coast plans lands and
// never gives a wrong height, but asking too soon stops the game until it is done.
public partial class Expedition
{
    // At 96 m/s this is 15 seconds ahead of a flight.
    const float LandAhead=1500;
    // As far as an animal looks for its way.
    const float LandAround=256;
    // What has to be there before a player can stand somewhere and look around.
    const float LandInView=(ViewRadius+2)*Coast.Tile;

    // Tiles from where an animal can look around freely. A land that is ready stays so.
    readonly HashSet<Vector2I> settled=new();
    bool Settled(Vector2 p)
    {
        if(!Land.Continental)return true;
        var tile=Coast.TileAt(p);
        return settled.Contains(tile) || Land.Ready(((Vector2)tile+Vector2.One*.5f)*Coast.Tile,LandAround+Coast.Tile) && settled.Add(tile);
    }

    // Players may head anywhere, and a tame needs the ground it stands on wherever
    // it was left. A guest does this for itself, for the tames it hears about too.
    void PrepareLands()
    {
        foreach(var player in players.Values)
            if(!IsGuest || player==me)Land.Prepare(Flat(player.Body.Position),LandAhead);
        foreach(var b in herd)Land.Prepare(b.Pos,LandAround);
        foreach(var s in hunters)Land.Prepare(s.Pos,LandAround);
    }

    // Everyone in a save who will have a body, before any of them gets one.
    void AwaitLands(SceneFrame frame,string player)
    {
        if(!Land.Continental)return;
        Land.Await(frame.Users.Where(u=>u.Id==player).Select(u=>Flat(u.Pos.Vec())),LandInView);
        if(!IsGuest)Land.Await(frame.Herd.Where(a=>a.Trait!=null).Select(a=>Flat(a.Pos.Vec())),LandAround);
    }

    // Something far away that lies on the ground keeps the place it was given until
    // the ground there can be asked for.
    Vector3 Lying(Point at,float h)=>Settled(Flat(at.Vec()))?Surface(Flat(at.Vec()),h):at.Vec()+Vector3.Up*h;

    // The ground for feet that only have to look right. A guest draws tames and other
    // players wherever they are, on level ground until it knows better.
    internal float Underfoot(float x,float z,float level)=>Settled(new(x,z))?Land.Height(x,z):level;

    // Hoe strokes from the host for a land that is not ready here. A stroke has to know
    // the natural ground. The next ones wait behind it, because strokes may overlap.
    readonly Queue<Stroke> heldStrokes=new();
    void ReceiveStroke(Stroke stroke)
    {
        heldStrokes.Enqueue(stroke);
        Land.Prepare(new(stroke.X,stroke.Z),BrushRadius+2);
        ApplyStrokes();
    }
    void ApplyStrokes()
    {
        while(heldStrokes.TryPeek(out var next) && Land.Ready(new(next.X,next.Z),BrushRadius+2))ShapeLand(heldStrokes.Dequeue());
    }

    // Visitors whose land is not ready yet. Until they are let in, nobody else notices
    // them and nobody waits. Several lands may be ahead of theirs, so both sides are
    // told now and then that the other is still there.
    readonly List<(int Peer,Packet Hello)> arriving=new();
    const ulong StillThere=5000;
    ulong nextWord;
    bool Arrive(int peer,Packet hello,Vector2 at)
    {
        if(Land.Ready(at,LandInView))return true;
        Land.Prepare(at,LandAhead);
        if(!arriving.Exists(a=>a.Peer==peer))arriving.Add((peer,hello));
        return false;
    }
    void LetIn()
    {
        if(arriving.Count==0)return;
        ulong now=Time.GetTicksMsec();
        if(now>=nextWord)
        {
            nextWord=now+StillThere;
            foreach(var (peer,_) in arriving)
            {
                link?.Keep(peer);
                Send(peer,new Packet("wait"));
            }
        }
        foreach(var (peer,hello) in arriving.ToArray())
        {
            arriving.Remove((peer,hello));
            ProcessClient(peer,hello);
        }
    }

    // A guest who was let in builds the world before anything else, and may have two lands
    // to plan. On a slow computer that takes longer than anyone may be silent. Until they
    // say something, silence is fine and frames they are too busy to read do not pile up.
    readonly Dictionary<int,ulong> loading=new();
    const ulong LoadTime=120000;
    void KeepLoading()
    {
        ulong now=Time.GetTicksMsec();
        foreach(var (peer,limit) in loading)if(now<limit)link?.Keep(peer);
    }
}
