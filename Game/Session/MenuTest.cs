using Godot;
using System;
using System.IO;
using System.Threading.Tasks;

// Graphics regression. Opt in with --loopback --menu-test and an empty --save-dir.
public partial class Expedition {
    async void MenuTest(){
        string dir=OS.GetEnvironment("FERNSHORE_MENU_SHOTS");
        int count=0;
        void Check(bool condition,string label){
            if(!condition)throw new Exception(label);
            GD.Print("PASS  "+label);count++;
        }
        async Task Draw(int frames=1){
            for(int i=0;i<frames;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        }
        async Task Snap(string name){
            await Draw();
            if(string.IsNullOrEmpty(dir) && name!="FrameRate")return;
            using var img=GetViewport().GetTexture().GetImage();
            if(name=="FrameRate")Check(frameCounter.Pixels==img.GetSize(),
                $"FPS resolution matches the rendered image ({img.GetWidth()}x{img.GetHeight()})");
            if(string.IsNullOrEmpty(dir))return;
            Directory.CreateDirectory(dir);
            if(img.SavePng(Path.Combine(dir,name+".png"))!=Error.Ok)throw new IOException(name);
        }
        async Task Hit(string id,bool wait=false){
            // Synthetic mouse input starts in window pixels, even with a scaled HUD.
            var pos=menu.GetViewportTransform()*menu.Bounds(id).GetCenter();
            foreach(bool down in new[]{true,false}){
                using var mouse=new InputEventMouseButton{ButtonIndex=MouseButton.Left,Pressed=down,Position=pos};
                Input.ParseInputEvent(mouse);Input.FlushBufferedEvents();
            }
            await Draw(wait?4:1);
        }
        try{
            await Draw(3);
            Check(InMenu&&AtTitle&&store.ListWorlds().Count==0&&Walker==null,"Title on fresh launch with no implicit save");
            await Snap("Welcome");
            bool prior=frameCounter.Visible;
            Tap(Key.F2);
            Check(frameCounter.Visible!=prior && frameCounter.IsProcessing()==frameCounter.Visible,
                "F2 toggles frame sampling in the menu");
            Tap(Key.F2);
            Check(frameCounter.Visible==prior,"F2 restores the initial overlay setting");
            await Hit("join");Tap(Key.Escape);await Draw();
            Check(InMenu&&AtTitle&&!Connecting&&store.ListWorlds().Count==0,"Leave LAN address entry without creating a local world");
            await Hit("new");
            string random=menu.SeedEntry.Text;
            await Hit("random");
            Check(int.TryParse(menu.SeedEntry.Text,out _)&&menu.SeedEntry.Text!=random,"Reroll a new world's seed");
            menu.NameEntry.Text="";await Hit("create");Check(AtTitle&&menu.NameEntry.Visible,"Blank world name blocked");
            menu.NameEntry.Text="Aspen Vale";menu.SeedEntry.Text="bad";await Hit("create");
            Check(AtTitle&&store.ListWorlds().Count==0,"Invalid seed cannot create a world");
            menu.SeedEntry.GrabFocus();menu.SeedEntry.SelectAll();
            foreach(char c in "11209"){
                foreach(bool pressed in new[]{true,false}){
                    using var digit=new InputEventKey{Keycode=(Key)c,PhysicalKeycode=(Key)c,Unicode=c,Pressed=pressed};
                    Input.ParseInputEvent(digit);Input.FlushBufferedEvents();
                }
            }
            await Draw(2);
            Check(menu.SeedEntry.Text=="11209","Typing a seed replaces the selected text");
            await Snap("Create");await Hit("create",true);
            Check(!AtTitle&&!InMenu&&Land.Continental&&Survival&&WorldName=="Aspen Vale"&&Seed==11209&&Hud.Visible&&store.ListWorlds() is [{Continental:true}],"Create a named continent and save immediately");
            string id=WorldId;var spot=Land.Landing;
            if(!prior)Tap(Key.F2);
            Tap(Key.F1);
            Check(!ShowHud && frameCounter.Visible,"F1 hides the HUD independently of the FPS counter");
            Tap(Key.F1);
            ulong limit=Time.GetTicksMsec()+15000;
            while(!frameCounter.HasSample && Time.GetTicksMsec()<limit)await Draw();
            Check(frameCounter.HasSample,"FPS counter measured rendered frames");
            await Snap("FrameRate");
            if(!prior)Tap(Key.F2);
            await Snap("Woodland");
            if(FlightEnabled){
                Tap(Key.H);await Draw();await Snap("FlightGuide");Tap(Key.H);
                var original=GetViewport().GetCamera3D();
                var start=Walker.Position;
                var now=Seconds;
                Tap(Key.F3);
                Check(Flying && original.Current,"Player takes off in solo play");
                Input.ActionPress("flight_up");Input.ActionPress("run");Input.ActionPress("walk_s");
                await Step(15);Input.ActionRelease("walk_s");await Step(17);
                Input.ActionRelease("flight_up");Input.ActionRelease("run");
                using var turn=new InputEventMouseMotion{ScreenRelative=new Vector2(-730,187)};
                Input.ParseInputEvent(turn);Input.FlushBufferedEvents();
                await Draw(2);await Snap("Flight");
                Check(Walker.Position.Y>start.Y+35 && Camera.Rotation.X<-.4f && Seconds>now,
                    "The player climbs and looks down while the world runs");
                Tap(Key.F1);await Draw();await Snap("FlightClean");Tap(Key.F1);
                Tap(Key.F5);
                var airborne=store.ReadNamed(id).State.Frame;
                var destination=Flat(Walker.Position);
                Check(airborne.Seconds>now && Flat(airborne.Users[0].Pos.Vec()).DistanceTo(destination)<3.5f,
                    "Mid-flight save records ground near the new location");
                Tap(Key.F3);
                await Step(6);
                Check(!Flying && original.Current && Walker.IsOnFloor() && Flat(Walker.Position).DistanceTo(destination)<3.5f
                    && Flat(start).DistanceTo(destination)>12,"Player lands at the flight destination");
                await Snap("Landed");
            }
            Input.ActionPress("walk_w");await Draw(7);Input.ActionRelease("walk_w");await Draw(2);
            var saved=Walker.Position;
            Tap(Key.Escape);await Draw(2);
            Check(InMenu&&IsPaused&&!Hud.Visible,"Escape opens the pause menu");
            double time=Seconds;
            await Hit("save");await Snap("Pause");
            Check(IsPaused&&InMenu&&time==Seconds&&store.ReadNamed(id).State.Frame.Seconds==time,"Manual save persists player time and solo stays paused");
            await Hit("title",true);
            Check(AtTitle&&InMenu&&Walker==null&&store.ListWorlds().Count==1,"Return to title releases the world");
            await Snap("Title");
            await Hit("continue",true);
            Check(!InMenu&&Land.Continental&&WorldId==id&&Land.Landing==spot&&Walker.Position.DistanceTo(saved)<.2f,"Continue restores world, terrain and player position");
            Tap(Key.Escape);await Draw();await Hit("new");
            menu.NameEntry.Text="Aspen Vale";menu.SeedEntry.Text="11209";await Hit("create");
            Check(InMenu&&menu.NameEntry.Visible&&store.ListWorlds().Count==1,"Same name cannot overwrite an existing world");
            menu.NameEntry.Text="North Ridge";Tap(Key.Enter);await Draw(4);
            Check(!InMenu&&Seed==11209&&Land.Landing==spot&&WorldId!=id&&store.ListWorlds().Count==2,"Same seed, separate worlds via pause menu and Enter");
            Tap(Key.F5);await Draw();
            Check(Notice=="Game saved","Quick save from the field");
            Tap(Key.Escape);await Draw();await Hit("load");await Snap("Load");await Hit("slot1",true);
            Check(!InMenu&&WorldId==id&&WorldName=="Aspen Vale","Load older world from list");
            Tap(Key.Escape);await Draw();await Hit("title",true);
            await Hit("continue",true);
            Check(Wilderness&&Survival&&WorldId==id&&store.ListWorlds().Count==2,"Continue stays in the last Survival world");
            Tap(Key.Escape);await Draw();await Hit("resume");
            Check(!InMenu&&!IsPaused&&Input.MouseMode==Input.MouseModeEnum.Captured,"Resume returns mouse control to the game");
            GD.Print("PASS  World menu: "+count+" checks");RequestExit();
        }catch(Exception ex){GD.PrintErr("FAIL  menu "+ex);RequestExit(1);}
    }
}
