using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

// Mounted by Expedition only for --verify and --shoot (pass after Godot's --).
public partial class FieldCheck : Node
{
    public Expedition Game;
    private int checkedCount;

    public override async void _Ready()
    {
        bool verify = OS.GetCmdlineUserArgs().Contains("--verify");
        try
        {
            // Let the initial scene finish entering the tree before changing islands.
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (verify)
            {
                if(OS.GetCmdlineUserArgs().Contains("--forage-only")){checkedCount+=await Game.CheckForage();}
                else if(OS.GetCmdlineUserArgs().Contains("--tools-only")){checkedCount+=await Game.CheckFieldTools();}
                else if(OS.GetCmdlineUserArgs().Contains("--roaming-only")){checkedCount+=await Game.CheckRoaming();}
                else if(OS.GetCmdlineUserArgs().Contains("--wildlife-only"))checkedCount+=await Game.CheckPopulation();
                else if(OS.GetCmdlineUserArgs().Contains("--flight-only"))checkedCount+=await Game.CheckFlight();
                else if(OS.GetCmdlineUserArgs().Contains("--catalog-only"))checkedCount+=Game.CatalogTests();
                else if(OS.GetCmdlineUserArgs().Contains("--continents-only"))checkedCount+=await Game.CheckContinents();
                else if(OS.GetCmdlineUserArgs().Contains("--biomes-only"))checkedCount+=await Game.CheckBiomes();
                else if(OS.GetCmdlineUserArgs().Contains("--terrain-only"))checkedCount+=await Game.CheckTerrain();
                else if(OS.GetCmdlineUserArgs().Contains("--lands-only"))checkedCount+=await Game.CheckLands();
                else if(OS.GetCmdlineUserArgs().Contains("--ramps-only"))checkedCount+=Game.CheckRamps();
                else if(OS.GetCmdlineUserArgs().Contains("--faces-only"))checkedCount+=await Game.CheckFaces();
                else if(OS.GetCmdlineUserArgs().Contains("--pinch-only"))checkedCount+=await Game.CheckPinches();
                else if(OS.GetCmdlineUserArgs().Contains("--rocks-only"))checkedCount+=await Game.CheckRocks();
                else if(OS.GetCmdlineUserArgs().Contains("--trees-only"))checkedCount+=await Game.CheckTrees();
                else if(OS.GetCmdlineUserArgs().Contains("--far-only"))checkedCount+=await Game.CheckFar();
                else if(OS.GetCmdlineUserArgs().Contains("--wild-only")){await Worlds();}
                else if(OS.GetCmdlineUserArgs().Contains("--trail-only")){
                    await Trail();
                }else if(OS.GetCmdlineUserArgs().Contains("--routes-only")){
                    checkedCount+=await Game.CheckRoutes();
                }else if(OS.GetCmdlineUserArgs().Contains("--behavior-only")){
                    await Behavior();
                }else if(OS.GetCmdlineUserArgs().Contains("--equipment-only")){
                    checkedCount+=await Game.CheckBelt();
                    checkedCount+=await Game.CheckDrops();
                }else if(OS.GetCmdlineUserArgs().Contains("--survival-only")){
                    checkedCount+=await Game.CheckSurvival();
                }else if(OS.GetCmdlineUserArgs().Contains("--building-only")){
                    checkedCount+=await Game.CheckHouse();
                }else if(OS.GetCmdlineUserArgs().Contains("--chests-only")){
                    checkedCount+=await Game.CheckChests();
                }else await Verify();
                // Nothing any of this did may have stopped the game to wait for a land.
                Check(Coast.Waits==0,$"No query had to wait for a land that was not ready. {Coast.Waits} did");
                GD.Print($"PASS  Fernshore {Expedition.GameVersion}: {checkedCount} checks");
            }
            else
            {
                await Shoot();
            }
            Game.RequestExit(0);
        }
        catch (Exception e)
        {
            GD.PrintErr($"FAIL  seed {Game.Seed}, {checkedCount} checks passed: {e}");
            Game.RequestExit(1);
        }
    }

    private void Check(bool ok, string text)
    {
        if (!ok) throw new InvalidOperationException(text);
        ++checkedCount;
        GD.Print($"PASS  {text}");
    }

    private async Task Advance(int ticks)
    {
        for (int i = 0; i < ticks; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    private float[] Samples()
    {
        var values = new float[81];
        for (int z = -4, i = 0; z <= 4; ++z)
            for (int x = -4; x <= 4; ++x)
                values[i++] = Game.Land.Height(x * 9.5f, z * 11.25f);
        return values;
    }

    private async Task Verify()
    {
        Game.Rebuild(417);
        Vector3 spawn = Game.Walker.Position, dino = Game.Dino.Position;
        var first = Samples();
        Check(first.All(float.IsFinite) && Game.Dry(Expedition.Flat(spawn))
            && Game.Dry(Expedition.Flat(dino)), "Both starts are on dry ground with finite height samples");
        await Advance(2);
        Game.Rebuild(417);
        Check(spawn == Game.Walker.Position && dino == Game.Dino.Position && first.SequenceEqual(Samples()),
            "Seed 417 reproduces both spawn positions and all 81 terrain samples");
        await Advance(2);
        Game.Rebuild(932);
        Check(!first.SequenceEqual(Samples()), "Seed 932 changes terrain");
        await Advance(2);
        Game.Rebuild(417);
        Check(first.SequenceEqual(Samples()) && spawn == Game.Walker.Position && dino == Game.Dino.Position,
            "Switching back to seed 417 restores the original coast and starts");
        await Advance(6);
        Camp camp = Game.Stock;
        Segment gate = Game.Starter;
        Check(camp.TimberLeft == 44 && camp.Parts.Count == 4 && gate != null && !gate.Open,
            "Starter enclosure has 4 parts, a closed gate and 44 timber left");
        Check(Game.Walker.IsOnFloor() && Game.Dino.IsOnFloor(), "Both actors settle on the coast");
        Check(Mathf.IsEqualApprox(Game.Camera.Position.Y-Game.Walker.Position.Y,1.65f),
            "First-person eye height is 1.65 m");
        Check(camp.Check(new Site(new Vector2(-50,7),false,Piece.Wall))=="Needs dry land"
            && camp.CanLevel(gate.Site.Xz,Expedition.BrushRadius)!=null, "Water and foundation edits are rejected");
        var steep = (from z in Enumerable.Range(-43,30) from x in Enumerable.Range(-8,30)
            let site = camp.Snap(new Vector2(x,z),false,Piece.StockGate)
            where camp.Check(site)=="Level the ground first" select site).First();
        Check(camp.Place(steep)==null && camp.TimberLeft==44,
            $"Uneven ground at {steep.Xz} blocks unsupported placement without a charge");
        LevelSlope();
        BuildAndRemove(camp);
        Game.Ride(true);
        await Advance(3);
        Check(Game.Mounted && Game.Walker.CollisionLayer == 0 && Game.Camera.Position.IsFinite(),
            "Mounted with a finite chase view and separate walker collision disabled");
        Game.Ride(false);
        await Advance(8);
        Check(!Game.Mounted && Game.Walker.CollisionLayer != 0 && Game.DinoDistance > Expedition.DinoRadius
            && Game.Dry(Expedition.Flat(Game.Walker.Position)), "Dismounted onto a free spot on dry ground");

        // Only stage the starting positions. The real follow controller and collision
        // bodies must complete the entire crossing with the same order still active.
        Game.Walker.Position = Game.Surface(new Vector2(-2, -10), .04f);
        Game.Dino.Position = Game.Surface(new Vector2(-2, 1), .04f);
        Game.Walker.Velocity = Game.Dino.Velocity = Vector3.Zero;
        Check(camp.Toggle(gate) == null && gate.Open && camp.Passable(gate.Site.Xz, Expedition.PlayerRadius)
            && !camp.Passable(gate.Site.Xz, Expedition.DinoRadius), "Open foot gate fits walker only");
        await Advance(3);
        var raised = Game.Dino.GlobalTransform.Translated(Vector3.Up*.26f);
        Check(Game.Dino.TestMove(raised,new Vector3(0,0,-6)), "Physics sweep detects narrow gate collision");
        Game.Order();
        await Advance(180);
        var near = gate.Site.Local(Expedition.Flat(Game.Dino.Position));
        Check(Game.Following && Game.Blocked && !Game.Finished && near.Y > 0 && near.Y < 2,
            $"Bracken stops on approach to the narrow opening (offset {near})");
        Game.FixtureEquip("hammer");
        Game.Widen(gate);
        Check(gate.Open && gate.Site.Kind == Piece.StockGate && camp.TimberLeft == 40
            && camp.Passable(gate.Site.Xz, Expedition.DinoRadius), "Widening the open gate uses 4 timber");
        await Advance(2);
        Check(!Game.Dino.TestMove(raised,new Vector3(0,0,-6)), "Physics sweep clears the widened gate");
        bool passedCenter = false;
        for (int i = 0; i < 250; ++i)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            var offset = gate.Site.Local(Expedition.Flat(Game.Dino.Position));
            if (Mathf.Abs(offset.Y) < .15f && Mathf.Abs(offset.X) + Expedition.DinoRadius <= gate.Gap / 2)
                passedCenter = true;
        }
        var far = gate.Site.Local(Expedition.Flat(Game.Dino.Position));
        Check(passedCenter && Game.Finished && !Game.Blocked && far.Y < -1.3f,
            $"Bracken crossed the widened doorway under follow control (offset {far})");
        foreach (var part in camp.Parts.ToArray()) camp.Remove(part);
        Check(camp.TimberLeft == 64 && camp.Parts.Count == 0, "Full dismantle restores all 64 timber");
        await CheckExhaustion(false);
        await CheckExhaustion(true);
        await WalkRoute(417);
        await WalkRoute(932);
        Tap(Key.H);
        await Advance(3);
        Check(Game.IsPaused,"H opens the field guide");
        Tap(Key.N);
        await Advance(2);
        Check(Game.Hud.Clearing && Game.Seed==932,"Changing the seed requires repeating the action");
        Tap(Key.N);
        await Advance(3);
        Check(!Game.IsPaused && Game.Seed==417 && !Game.Finished && Game.Stock.TimberLeft==44,
            "Guide opens the other seed in an isolated test");
        await Game.CheckSeats();checkedCount+=Game.SeatChecksPassed;
        checkedCount+=await Game.CheckInventory();
        checkedCount+=Game.CheckShelter();
        checkedCount+=await Game.CheckDodge();
        checkedCount+=await Game.CheckSafety();
        checkedCount+=await Game.CheckDrops();
        checkedCount+=await Game.CheckBelt();
        checkedCount+=await Game.CheckChests();
        checkedCount+=await Game.CheckHouse();
        checkedCount+=await Game.CheckSurvival();
        await Behavior();
        await Trail();
        await Worlds();
        checkedCount+=await Game.CheckFieldTools();
    }
    async Task Worlds(){
        checkedCount+=await Game.CheckForage();
        checkedCount+=await Game.CheckWilderness(OS.GetCmdlineUserArgs().Contains("--many-worlds")?42:6);
        checkedCount+=Game.CatalogTests();
        checkedCount+=await Game.CheckContinents();
        // Most of the time goes into walking and hunting around faces, and into planning
        // lands. A sample is enough here. The release build and the commands of their own
        // do it all.
        bool sample=!OS.GetCmdlineUserArgs().Contains("--many-worlds");
        checkedCount+=await Game.CheckBiomes(sample);
        checkedCount+=await Game.CheckLands();
        checkedCount+=Game.CheckRamps(sample);
        checkedCount+=await Game.CheckTerrain(sample);
        checkedCount+=await Game.CheckFaces(sample);
        checkedCount+=await Game.CheckPinches();
        checkedCount+=await Game.CheckRocks();
        checkedCount+=await Game.CheckTrees(sample);
        checkedCount+=await Game.CheckPopulation(sample);
        // The flight looks for a land that nobody has planned yet, so it comes first.
        checkedCount+=await Game.CheckFlight();
        checkedCount+=await Game.CheckFar(sample);
    }
    async Task Trail(){
        checkedCount+=await Game.CheckTrailTransfer();
        checkedCount+=await Game.CheckTrailAid();
        checkedCount+=await Game.CheckTrailGuide();
    }
    async Task Behavior(){
        checkedCount+=await Game.CheckGroupOrders();
        checkedCount+=await Game.CheckHunterBehavior();
        checkedCount+=await Game.CheckWildAlarm();
        checkedCount+=await Game.CheckRoaming();
        checkedCount+=await Game.CheckRoutes();
    }

    private static void KeyEvent(Key key, bool pressed)
    {
        using var evt = new InputEventKey { Keycode=key, PhysicalKeycode=key, Pressed=pressed };
        Input.ParseInputEvent(evt);
        Input.FlushBufferedEvents();
    }
    private static void Tap(Key key) { KeyEvent(key,true);KeyEvent(key,false); }
    private static void Click(MouseButton button=MouseButton.Left)
    {
        foreach(bool down in new[]{true,false}){
            using var evt = new InputEventMouseButton {ButtonIndex=button,Pressed=down};
            Input.ParseInputEvent(evt);
            Input.FlushBufferedEvents();
        }
    }

    // Use the same input dispatch as a player, with fixed look angles for repeatability.
    private async Task CheckExhaustion(bool riding)
    {
        Game.Rebuild(417);
        await Advance(5);
        if(riding)Game.Ride(true);
        var actor=riding?Game.Dino:Game.Walker;
        var label=riding?"Riding":"On foot";
        Game.SetCamera(Mathf.Pi,-.12f);
        Game.Stamina=.055f;
        Input.ActionPress("run");
        Input.ActionPress("walk_w");
        await Advance(25);
        float pace=riding?5.7f:4.7f;
        Check(Expedition.Flat(actor.Velocity).Length()>pace+1f,label+" accelerates into a sprint");
        await Advance(19);
        Check(Game.Exhausted && Expedition.Flat(actor.Velocity).Length()<=pace+.1f,label+" slows at depletion");
        await Advance(90);
        Check(Game.Stamina>.25f && Game.Exhausted && Expedition.Flat(actor.Velocity).Length()<=pace+.1f,
            label+" stays at normal speed with Shift held through recovery");
        Input.ActionRelease("run");
        await Advance(3);
        Input.ActionPress("run");
        await Advance(11);
        Check(!Game.Exhausted && Expedition.Flat(actor.Velocity).Length()>pace+1f,label+" can sprint again after Shift release");
        Input.ActionRelease("run");Input.ActionRelease("walk_w");
        await Advance(2);
    }

    private async Task WalkRoute(int seed)
    {
        Game.Rebuild(seed);
        await Advance(5);
        Tap(Key.V);
        await Advance(4);
        Check(Game.Camera.Position.DistanceTo(Game.Walker.Position)>3.0f,"V reveals the on-foot chase view");
        Tap(Key.V);
        await Advance(3);
        Game.SetCamera(.53f,-.29f);
        Game.FixtureEquip("hammer");
        Click(MouseButton.Right);Tap(Key.Key3);
        await Advance(3);
        Check(Game.Mode==Tool.Wall && Game.Valid, $"Seed {seed} displays a valid wall preview");
        Click();
        await Advance(2);
        Check(!Game.Valid && Game.Stock.TimberLeft==40 && Game.Stock.Parts.Count==5,
            "Click builds one piece and marks the occupied location invalid");
        Click(MouseButton.Right);Tap(Key.Key5);
        await Advance(3);
        Check(Game.Focus!=null, "Dismantling targets the new piece");
        Click();
        Tap(Key.Q);
        await Advance(2);
        Check(Game.Stock.TimberLeft==44 && Game.Stock.Parts.Count==4, "Salvage click restores starting balance");
        Game.SetCamera(.175f,-.05f);
        KeyEvent(Key.W,true);
        await Advance(94);
        KeyEvent(Key.W,false);
        await Advance(16);
        Tap(Key.Key8);await Advance(2);
        Check(Game.Focus==Game.Starter && Game.HeldItem=="hammer" && Game.Hint.Contains("Widen"), "Walking from spawn brings the gate into focus");
        Tap(Key.R);Tap(Key.Q);
        await Advance(3);
        Tap(Key.E);
        await Advance(3);
        Check(Game.Starter.Open && Game.Starter.Gap>3 && Game.Stock.TimberLeft==40,
            "R with the hammer refits a gate and E opens it after stowing");
        KeyEvent(Key.W,true);
        await Advance(148);
        KeyEvent(Key.W,false);
        await Advance(15);
        Check(Game.Walker.Position.Z < -8 && !Game.Finished, "The player walks through before calling the animal");
        Tap(Key.J);
        await Advance(365);
        Check(Game.Following && Game.Finished && Game.Dino.Position.Z < -5 && !Game.Blocked,
            $"Call from trail completes the initial route on seed {seed}, Bracken at {Game.Dino.Position}");
        Tap(Key.J);
        await Advance(2);
        Tap(Key.E);
        await Advance(4);
        Check(Game.Mounted && !Game.Following && Game.Camera.Position.DistanceTo(Game.Dino.Position)>3f,
            "J stops follow and E mounts with room for the camera");
        Tap(Key.E);
        await Advance(4);
        Check(!Game.Mounted, "E safely dismounts on the trail");
    }

    private void LevelSlope()
    {
        float radius = Expedition.BrushRadius;
        Coast land = Game.Land;
        // Find a dry, clear patch with a measurable incline on the inland trail.
        for (int z = -16; z >= -50; --z)
        {
            int x = Mathf.RoundToInt(land.Trail(z));
            Vector2 center = new(x, z);
            if (Game.Stock.CanLevel(center, radius) != null || Game.Trees.Blocked(x, z, radius)) continue;
            float target = land.Height(x, z);
            float before = land.Height(x, z + 1);
            if (Mathf.Abs(before - target) < .025f) continue;
            float outside = land.Height(x + 4, z);
            land.Level(center, radius, target);
            Check(Mathf.IsEqualApprox(land.Height(x, z + 1), target) && land.Height(x + 4, z) == outside,
                $"Level brush flattens the inner slope at {center} and preserves ground beyond the brush");
            return;
        }
        throw new InvalidOperationException("No clear test slope found near the inland trail");
    }

    private void BuildAndRemove(Camp camp)
    {
        Site a = camp.Snap(new Vector2(-5.2f, 4.8f), false, Piece.Wall);
        Site b = camp.Snap(new Vector2(-2.8f, 5.1f), false, Piece.Wall);
        Site c = camp.Snap(new Vector2(.18f, 4.9f), false, Piece.FootGate);
        Check(a.End(1) == b.End(-1) && b.End(1) == c.End(-1), "Two walls and gate snap end to end");
        Segment first = camp.Place(a), second = camp.Place(b), gate = camp.Place(c);
        Check(first != null && second != null && gate != null && camp.TimberLeft == 28,
            "Adjacent wall, wall and gate placements charge exactly 16 timber");
        Check(camp.Place(b) == null && camp.TimberLeft == 28 && camp.Parts.Count == 7,
            "Overlap rejected without spending timber or duplicating parts");
        camp.Remove(first);
        camp.Remove(second);
        camp.Remove(gate);
        camp.Remove(gate);
        Check(camp.TimberLeft == 44 && camp.Parts.Count == 4, "Each dismantled part is refunded once");
    }

    private async Task Shoot()
    {
        if (DisplayServer.GetName() == "headless")
            throw new InvalidOperationException("--shoot needs a rendering display");
        string folder = OS.GetEnvironment("FERNSHORE_SHOTS");
        if (string.IsNullOrWhiteSpace(folder)) folder = "user://";
        folder = ProjectSettings.GlobalizePath(folder);
        System.IO.Directory.CreateDirectory(folder);
        Game.ShowHud = true;
        if(OS.GetCmdlineUserArgs().Contains("--forage")){await Game.ForageStudy(folder);return;}
        if(OS.GetCmdlineUserArgs().Contains("--timber-yard")){await Game.TimberYard(folder);return;}
        if(OS.GetCmdlineUserArgs().Contains("--woodland-art")){await Game.WoodlandArt(folder);return;}
        if(OS.GetCmdlineUserArgs().Contains("--landscapes")){await Game.Landscapes(folder);return;}
        if(OS.GetCmdlineUserArgs().Contains("--behavior-only")){await Game.BehaviorStudy(folder);return;}
        if(OS.GetCmdlineUserArgs().Contains("--survival-only")){
            Game.Rebuild(417,true);await Advance(8);
            await Capture(folder,"Landfall.png");
            Tap(Key.H);await Capture(folder,"Modes.png");
            Tap(Key.J);await Capture(folder,"Notes.png");
            Tap(Key.Escape);
            string sample=OS.GetEnvironment("FERNSHORE_SAMPLE");
            if(string.IsNullOrWhiteSpace(sample))return;
            Game.StudyReturn(sample);await Advance(6);
            await Capture(folder,"Return.png");
            Game.SetCamera(-.68f,-.23f);
            await Capture(folder,"Ride.png");
            Tap(Key.E);await Advance(5);
            Game.Walker.Position=Game.Surface(new(1.85f,13.7f),.07f);
            Game.SetCamera(.33f,-.115f);
            Game.Tell("",0);await Advance(5);
            await Capture(folder,"FirstCamp.png");
            Game.ShowHud=false;Game.Walker.Position=Game.Surface(new(4.85f,11.2f),.07f);
            Game.SetCamera(.76f,-.095f);await Advance(6);
            await Capture(folder,"Camp.png");return;
        }
        if(OS.GetCmdlineUserArgs().Contains("--build-only")){
            Game.HouseStudy();await Advance(4);
            await Capture(folder,"Home.png");
            Game.ShowHud=true;Game.FixtureEquip("hammer");Click(MouseButton.Right);await Advance(3);
            using(var move=new InputEventMouseMotion{Position=Game.Hud.BuildCell(Tool.Chest).GetCenter()})Game.Hud.BuildInput(move);
            await Capture(folder,"Build.png");
            Tap(Key.Escape);Tap(Key.Q);
            Game.ChestStudy();await Advance(5);Tap(Key.F);await Advance(4);
            if(!Game.Hud.ChestOpen)throw new InvalidOperationException("No chest at sight");
            await Capture(folder,"Store.png");
            Tap(Key.C);await Advance(3);
            using(var move=new InputEventMouseMotion{Position=Game.Hud.GridItem("pipe").GetCenter()})Game.Hud.InventoryInput(move);
            await Advance(26);
            await Capture(folder,"Craft.png");
            Tap(Key.Tab);Game.Walker.Position=Game.Surface(new(-.55f,12.85f),.04f);Game.SetCamera(.73f,-.245f);Tap(Key.Key8);Click(MouseButton.Right);Tap(Key.Key9);
            await Capture(folder,"Preview.png");
            return;
        }
        if(OS.GetCmdlineUserArgs().Contains("--gear-only")){
            Game.PipeFrame(true);await Advance(20);
            await Capture(folder,"hotbar.png");
            Game.PipeFrame(false);await Advance(24);
            await Capture(folder,"aim.png");
            return;
        }
        if(OS.GetCmdlineUserArgs().Contains("--danger-only")){
            Game.PredatorFrame(true);await Advance(18);
            await Capture(folder,"utahraptor.png");
            Game.PredatorFrame(false);await Advance(26);
            Check(Game.Threat?.Mode=="warning","Practice starts with ordinary detection and a visible warning");
            await Capture(folder,"warning.png");
            Game.ByCasualty();await Advance(68);
            await Capture(folder,"rescue.png");
            Game.ShelteredFrame();await Advance(5);
            await Capture(folder,"shelter.png");return;
        }
        if(OS.GetCmdlineUserArgs().Contains("--windfall-only")){
            Game.FrameTrail();
            await Capture(folder,"windfall.png");
            Check(Game.Hint.Contains("axe"),"Windfall prompts an unequipped walker to craft an axe");
            return;
        }
        if(OS.GetCmdlineUserArgs().Any(a=>a is "--inventory-only" or "--haul-only")){
            void PointAt(Vector2 p){
                using var motion=new InputEventMouseMotion{Position=p};
                Game._Input(motion);
            }
            void Push(Rect2 rect,bool twice=false){
                foreach(bool down in new[]{true,false}){
                    using var click=new InputEventMouseButton{Pressed=down,ButtonIndex=MouseButton.Left,
                        Position=rect.GetCenter(),DoubleClick=down&&twice};
                    Game._Input(click);
                }
            }
            void MoveStack(string key){
                PointAt(Game.Hud.GridItem(key).GetCenter());Tap(Key.T);
            }
            Game.StagePack();await Advance(6);
            Tap(Key.F);await Advance(4);
            Check(Game.CargoName=="Ochre","F opens the correct tame");
            Push(Game.Hud.GridItem("harness"),true);
            Check(Game.Gear=="harness","Harness fits by mouse");
            MoveStack("timber");await Advance(2);
            Check(Game.PackWeight==96 && Game.Have("timber")==0,"T loads all 24 timber on Ochre");
            MoveStack("bloom");MoveStack("stone");MoveStack("poppy");
            Tap(Key.Tab);Game.FramePack();Game.ShowHud=true;await Advance(5);
            Tap(Key.F);Game.Tell("",0);PointAt(Game.Hud.Size*.5f);await Advance(3);
            Check(Game.Hud.PackOpen && Game.PackCount("bloom")==7 && Game.PackCount("stone")==4 &&
                Game.PackCount("poppy")==2,"Reopened pack shows the transferred cargo");
            await Capture(folder,"packs.png");
            Tap(Key.Tab);Tap(Key.C);await Advance(9);
            var saddle=Game.Hud.GridItem("saddle");
            GetViewport().WarpMouse(saddle.GetCenter());PointAt(saddle.GetCenter());await Advance(32);
            Check(Game.Hud.HoverDetail=="saddle","Saddle recipe displays after a hover");
            await Capture(folder,"craft.png");
            Push(saddle,true);await Advance(2);
            Check(Game.Have("saddle")==1 && Game.Have("spear")==1 && Game.Have("reed")==5 &&
                Game.Have("wood")==3,"Saddle double-click charges materials and keeps the spear");
            Tap(Key.Tab);Tap(Key.F);await Advance(2);
            Push(Game.Hud.GridItem("saddle"),true);
            Check(Game.Gear=="saddle" && Game.PackWeight>=96,"Lighter cargo permits a saddle swap");
            Game.Walker.Position=Game.Surface(new(-.5f,6.9f),.04f);
            Game.SetCamera(.13f,-.04f);await Advance(5);
            Check(Game.AtStockpile && Game.UnloadReady,"Approached the camp stack with the pack open");
            Game.Tell("",0);
            var cargo=Game.Hud.GridItem("timber",true).GetCenter();
            GetViewport().WarpMouse(cargo);PointAt(cargo);await Advance(32);
            Check(Game.Hud.HoverDetail=="timber","Timber tooltip appears over pack cargo");
            await Capture(folder,"cargo.png");
            Push(Game.Hud.UnloadBox);
            Check(Game.Stock.TimberLeft==64 && Game.PackCount("timber")==0,"Mouse unloads to the nearby stockpile");
            Check(Game.Gear=="saddle" && Game.Have("harness")==1,"Mouse swaps gear and keeps harness");
            Tap(Key.Tab);Tap(Key.H);Tap(Key.J);await Capture(folder,"notes.png");
            return;
        }
        if(OS.GetCmdlineUserArgs().Contains("--meadow-only")){
            Game.Walker.Position=Game.Surface(new(-4.98f,-13.6f),.05f);
            Game.SetCamera(-.53f,-.096f);
            await Advance(47);
            await Capture(folder,"meadow.png");
            Game.ShowHud=false;
            Game.Walker.Position=Game.Surface(new(-4.62f,-13.47f),.05f);
            Game.SetCamera(-.51f,-.134f);
            await Capture(folder,"herd.png");
            Game.ShowHud=true;Tap(Key.Tab);await Capture(folder,"satchel.png");return;
        }
        if(OS.GetCmdlineUserArgs().Contains("--guide-only")){
            Game.SetPause(true);Tap(Key.Tab);
            await Capture(folder,"world.png");
            return;
        }
        await Capture(folder, "hero.png");
        if(OS.GetCmdlineUserArgs().Contains("--hero-only"))return;
        Tap(Key.V);
        Game.SetCamera(.1f,-.155f);
        await Capture(folder, "trail.png");
        Tap(Key.V);
        Game.Ride(true);
        Game.SetCamera(.3f, -.27f);
        await Capture(folder, "ride.png");
        Game.Ride(false);
        Game.Walker.Position = Game.Surface(new Vector2(0, 8.3f), .04f);
        Game.FixtureEquip("hammer");Click(MouseButton.Right);Tap(Key.Key3);
        Game.SetCamera(.53f, -.29f);
        await Capture(folder, "build.png");
        Game.SetPause(true);
        await Capture(folder, "guide.png");
        Tap(Key.Tab);await Capture(folder,"world.png");
    }

    private async Task Capture(string folder, string name)
    {
        await Advance(OS.GetCmdlineUserArgs().Contains("--hero-only") ? 2 : 3);
        for (int i = 0; i < 2; i++)
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var image = GetViewport().GetTexture().GetImage();
        string path = System.IO.Path.Combine(folder, name);
        if (image == null || image.IsEmpty() || image.SavePng(path) != Error.Ok)
            throw new InvalidOperationException($"Unable to save {path}");
        GD.Print($"Saved {path} ({image.GetWidth()} × {image.GetHeight()})");
    }
}
