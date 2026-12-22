using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using static CoastKit;

// Compiled only in the wiki builder's disposable copy of Game. Read the same
// private tables as the HUD without adding a public API or running a world.
public partial class Expedition
{
    internal object WikiData()
    {
        Survival = true;  // Both named woodlands and classic Survival use this ruleset.
        WorldName = "Wiki";
        var guide = new FieldGuide { Game = this };
        try
        {
            var items = Materials.Keys.Concat(Plans.Keys).ToDictionary(key => key, key => new {
                name = Cargo.Label(key), weight = Cargo.Kg(Cargo.Mass(key)),
                hotbar = CanBind(key), use = FieldGuide.WikiUse(key),
                yield = Materials.GetValueOrDefault(key).Yield,
                cost = PlanFor(key)?.Cost, shortcut = FieldGuide.WikiKey(key)
            });
            var pieces = Enum.GetValues<Piece>().ToDictionary(piece => piece.ToString(), piece => {
                Wide = piece == Piece.StockGate;
                return guide.WikiPiece(piece);
            });
            var target = new WildHealth();
            int before = target.Hp;
            target.Hit(0);
            return new {
                version = GameVersion, items, pieces, controls = FieldGuide.WikiControls(),
                facts = new {
                    Names, OfferMin, OfferMax, WatchSeconds, WatchDistance, Rest, ShotMin, ShotMax,
                    Regrow, Reach, GroupRange, PackReach, StorageReach, BrushRadius, Warning, Windup,
                    ChaseSpeed, Leap, BleedTime, JabReach, JabDuration, ChopDuration,
                    jabDamage = before - target.Hp, bonus = BonusCount(100),
                    normalRest = RestRate(null), fastRest = RestRate("Contented"),
                    fatigue = FatigueTime(null), resilient = FatigueTime("Resilient"),
                    lightTimber = TimberYield(new Patch("sample","timber",0,0,Shore:true)),
                    chest = Cargo.Kg(ChestCapacity), satchel = Cargo.Kg(Cargo.Limit),
                    harness = Cargo.Capacity("harness",new HerdPose { Wild = new int[3] }) / 10,
                    saddle = Cargo.Capacity("saddle",new HerdPose { Wild = new int[3] }) / 10,
                    Cargo.Haul
                }
            };
        }
        finally { guide.Free(); }
    }
}

public partial class FieldGuide
{
    internal static string WikiUse(string key) => UseFor(key);
    internal static int WikiKey(string key) => Array.IndexOf(shortcuts,key) + 1;
    internal static object WikiControls() => keys.Select(k => new[] { k.Item1, k.Item2 }).ToArray();

    internal object WikiPiece(Piece piece)
    {
        int i = Array.FindIndex(buildChoices, tool => BuildPiece(tool) == piece);
        var (name, use) = BuildHelp(buildChoices[i]);
        var site = new Site(default, false, piece);
        return new { name, use, shortcut = buildKeys[i], cost = site.Cost, width = site.Width, gap = new Segment(site,0) { Open = site.Opens }.Gap };
    }
}

public partial class Flora
{
    internal Mesh WikiTree()
    {
        CreateLibrary();
        return TimberMesh(0);
    }
}

public partial class WikiCapture : Node3D
{
    readonly string output = OS.GetEnvironment("WIKI_CAPTURE");
    readonly Camera3D camera = new() { Current = true, Projection = Camera3D.ProjectionType.Orthogonal };

    public override async void _Ready()
    {
        try
        {
            var game = new Expedition();
            File.WriteAllText(Path.Combine(output,"game.json"), JsonSerializer.Serialize(game.WikiData()));
            game.Free();

            GetWindow().ContentScaleMode = Window.ContentScaleModeEnum.Disabled;
            GetViewport().TransparentBg = true;
            GetViewport().Msaa3D = Viewport.Msaa.Msaa4X;
            Day.Create(this);
            var env = GetNode<WorldEnvironment>("SeaHaze").Environment;
            env.BackgroundMode = Godot.Environment.BGMode.ClearColor;
            env.FogEnabled = false;
            AddChild(camera);

            foreach (var piece in Enum.GetValues<Piece>())
                await Model(piece.ToString(), Camp.Model(piece,false), new(-.55f,.48f,1));
            var flora = new Flora();
            foreach (string key in Materials.Keys)
            {
                var tree = key == "timber" ? flora.WikiTree() : null;
                await Model(key, ForageArt.Create(key,0,false,tree), new(-.6f,.65f,1));
            }
            flora.Free();
            foreach (string key in Plans.Keys.Where(k => FieldKit.Carried(k) || k == "pipe"))
            {
                var tool = FieldKit.Part(key);
                tool.Mesh = FieldKit.Shape(key);
                tool.Visible = true;
                await Model(key,tool,new(-1,.25f,.3f));
            }

            for (int i = 0; i < Names.Length; i++)
                await Parasaur(i, null);
            await Parasaur(1,"saddle");
            await Parasaur(0,"harness");
            var hunter = new RaptorVisual();
            AddChild(hunter);
            for (int i = 0; i < 30; i++) hunter.Pose(1f/60,0,"warning",.65f);
            await Capture("utahraptor", hunter, new(0,1.15f,.38f), new(-1,.16f,-.47f), 4.7f);
            Screenshots();
            GetTree().Quit();
        }
        catch (Exception error) { GD.PrintErr(error); GetTree().Quit(1); }
    }

    // The reviewed screenshots in docs are contact sheets. Use individual
    // panels with a small inset to leave out the gutters between frames.
    void Screenshots()
    {
        void Panel(string file, int x, int y, string id, int rows = 2)
        {
            string docs = OS.GetEnvironment("WIKI_DOCS");
            using var sheet = Image.LoadFromFile(Path.Combine(docs,file+".jpg"));
            int w = sheet.GetWidth()/2, h = sheet.GetHeight()/rows;
            using var frame = sheet.GetRegion(new Rect2I(x*w+6,y*h+6,w-12,h-12));
            if (frame.SaveJpg(Path.Combine(output,id+".jpg"),.94f) != Error.Ok)
                throw new IOException(id);
        }
        Panel("Alderfall",1,1,"hunter");
        Panel("Alderfall",1,0,"ranger");
        Panel("Alderfall",0,1,"grazer");
        Panel("Lodge",0,0,"lodge");
        Panel("Lodge",1,1,"storage");
        Panel("Trail-Kit",1,1,"load");
        Panel("Canopy",0,1,"trail");
        Panel("Canopy",1,1,"coast");
        Panel("Recovery",1,0,"aid",1);
        Panel("Recovery",0,0,"cache",1);
    }

    async Task Parasaur(int pattern, string gear)
    {
        var animal = new BrackenVisual();
        AddChild(animal);
        animal.SetWild(pattern);
        animal.SetGear(gear, gear == "harness" ? Cargo.Haul : 0);
        for (int i = 0; i < 30; i++) animal.Animate(1.0/60,0);
        await Capture(gear ?? "coat"+pattern, animal, new(0,1.52f,.5f), new(-1,.16f,-.45f), 5.8f);
    }

    async Task Model(string id, Node3D model, Vector3 direction)
    {
        AddChild(model);
        var box = ((MeshInstance3D)model).GetAabb();
        foreach (var child in model.GetChildren().OfType<MeshInstance3D>())
            box = box.Merge(child.Transform * child.GetAabb());
        await Capture(id,model,box.GetCenter(),direction,box.Size.Length()*1.12f);
    }

    async Task Capture(string id, Node3D model, Vector3 focus, Vector3 direction, float size)
    {
        camera.Size = size;
        camera.Position = focus + direction.Normalized()*24;
        camera.LookAt(focus);
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        using var image = GetViewport().GetTexture().GetImage();
        var rect = image.GetUsedRect();
        if (rect.Area < 500 || !new Rect2I(1,1,image.GetWidth()-2,image.GetHeight()-2).Encloses(rect))
            throw new InvalidDataException($"Empty or clipped wiki render {id} {rect}");
        using var crop = image.GetRegion(rect);
        if (crop.SaveWebp(Path.Combine(output,id+".webp"),true,.93f) != Error.Ok)
            throw new IOException(id);
        model.Free();
    }
}
