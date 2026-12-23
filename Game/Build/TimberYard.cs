using Godot;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

public partial class Expedition
{
    // Built with ordinary placements and a one-time supply of timber. This is
    // only used by --shoot. The playable sample uses a normal named world.
    public async Task TimberYard(string folder)
    {
        if (!IsTesting) throw new InvalidOperationException();
        RenderingServer.RenderLoopEnabled=false;
        try
        {
            // The lodge plan needs the original clearing's level ground and grid alignment.
            Rebuild(11209,true,"Alderfall Lodge",valley:true);
            StageWildlife();
            var origin=Land.Landing;
            Segment Build(Piece kind,int x,int z,bool turn=false)
            {
                var site=new Site(origin+new Vector2(x,z),turn,kind);
                Stock.Exchange(site.Cost);
                return Stock.Place(site) ?? throw new InvalidOperationException($"{site} {Stock.Check(site)}");
            }
            foreach(int x in new[]{-3,-1})
            foreach(int z in new[]{-7,-5,-3})
            {
                Build(Piece.Foundation,x,z);
                Build(Piece.Floor,x,z);
            }
            foreach(int x in new[]{-3,-1}) Build(Piece.Wall,x,-8);
            foreach(int x in new[]{-4,0})
            foreach(int z in new[]{-7,-5}) Build(Piece.Wall,x,z,true);
            var siding=Build(Piece.Wall,-3,-4);
            var door=Build(Piece.Door,-1,-4);
            foreach(int x in new[]{-3,-1})
            foreach(int z in new[]{-7,-5}) Build(Piece.Roof,x,z);
            var box=Build(Piece.Chest,-3,-3);
            box.Items=new(){{"hammer",1},{"hoe",1},{"axe",1},{"timber",36},{"wood",4},{"stone",4}};
            Build(Piece.Shelter,4,-6);
            var gate=Build(Piece.StockGate,0,4);
            var foot=Build(Piece.FootGate,8,0,true);
            foreach(int sign in new[]{-1,1})
            {
                for(int x=3;x<8;x+=2) Build(Piece.Wall,x*sign,4);
                for(int z=3;z>=-5;z-=2)
                    if(sign<0 || Math.Abs(z)>1) Build(Piece.Wall,8*sign,z,true);
            }
            bool outfitted=OS.GetCmdlineUserArgs().Contains("--trail-kit");
            if(outfitted)
            {
                PlaceTestAnimal(herd[1],origin+new Vector2(3.5f,-1.55f),1.69f);
                herd[1].State.Pack=new PackData { Gear="saddle" };
                PlaceTestAnimal(herd[0],origin+new Vector2(-4.38f,1.23f),-1.75f);
                herd[0].State.Pack.Items["timber"]=24;
                box.Items["spear"]=1;
                box.Items["pipe"]=1;
                box.Items["dart"]=8;
                box.Items["bloom"]=4;
            }
            RefreshVisibility();
            if(!siding.Sided || !Camp.Valid(Stock.Capture())) throw new InvalidOperationException("Invalid lodge");
            GD.Print($"Yard {Stock.Parts.Count} pieces, {Stock.Delivered} timber");
            foreach(var group in Stock.Parts.GroupBy(p=>p.Site.Kind==Piece.Wall && !p.Sided?"Palisade":p.Site.Kind.ToString()))
            {
                var meshes=group.First().Body.FindChildren("*","MeshInstance3D",true,false).Cast<MeshInstance3D>().ToList();
                GD.Print($"Kit {group.Key} {group.Count()} x {meshes.Sum(m=>m.Mesh.GetFaces().Length/3)} triangles");
            }
            if(OS.GetCmdlineUserArgs().Contains("--sample-world"))
            {
                // Write an unclaimed world. Each installation creates a fresh
                // local profile, with no test character or personal save data.
                var sample=DiskImage();
                var frame=sample.State.Frame with { Users=Array.Empty<UserPose>() };
                using var worlds=new WorldStore(Path.Combine(folder,"Sample"));
                worlds.Write(sample with { State=sample.State with { Frame=frame } });
                GD.Print("Sample world "+worlds.ReadNamed(WorldId).State.World);
            }
            SetPause(false);
            await Step(12);
            async Task Photo(string name)
            {
                if(!WantsPhoto(name))return;
                RenderingServer.RenderLoopEnabled=true;
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var frame=GetViewport().GetTexture().GetImage();
                if(frame.SaveJpg(Path.Combine(folder,name+".jpg"),.982f)!=Error.Ok)
                    throw new IOException(name);
                GD.Print("Photo "+name);
                RenderingServer.RenderLoopEnabled=false;
            }
            if(outfitted)
            {
                await TrailKitStudy(origin,Photo);
                return;
            }
            if(OS.GetCmdlineUserArgs().Contains("--lodge-walk"))
            {
                // Clear the chase camera through the gate, then use regular
                // movement, door targeting and collision on the way inside.
                Stock.Toggle(gate);
                Walker.Position=Surface(origin+new Vector2(0,2.8f),.04f);
                SetCamera(MathF.Atan(1f/6.8f),-.122f);
                Tap(Key.V);
                await Step(10);
                bool sample=OS.GetCmdlineUserArgs().Contains("--sample-take");
                for(int i=0;i<180;i++){
                    if(i==6){ Input.ActionPress("bridle"); Input.ActionPress("walk_w"); }
                    if(i==98)Tap(Key.E);
                    if(i==168){ Input.ActionRelease("walk_w"); Input.ActionRelease("bridle"); }
                    await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    if(!sample || i%20==0 || i==179)await Photo($"Visit{i:000}");
                }
                if(!door.Open || Walker.Position.Z>=door.Site.Xz.Y)
                    throw new InvalidOperationException($"Lodge entry failed at {Walker.Position} / {Hint}");
                GD.Print("PASS  Walk onto the deck, open the door and enter the lodge");
                return;
            }
            await Photo("Arrival");
            Tap(Key.V);
            await Step(6);
            await Photo("Courtyard");
            SetPause(true);
            Hud.Visible=false;
            var view=new Camera3D{Near=.055f,Far=480};
            island.AddChild(view);
            view.MakeCurrent();
            Vector3 At(float x,float y,float z)=>Surface(origin+new Vector2(x,z),y);
            async Task Look(string name,Vector3 from,Vector3 focus,float fov=46)
            {
                view.Position=from;
                view.Fov=fov;
                view.LookAt(focus);
                await Photo(name);
            }
            await Look("Gates",At(2,2.22f,11.5f),At(0,1.49f,4));
            Stock.Toggle(gate);
            await Look("Yard",At(.17f,4.5f,5.21f),At(.81f,1.33f,-3.2f),45);
            Walker.Position=At(-1.13f,.015f,-.82f);
            traveler.Rotation=new Vector3(0,.12f,0);
            for(int i=0;i<21;i++)traveler.Animate(.05,0);
            await Look("Lodge",At(-5.26f,1.79f,1.84f),At(-1.70f,1.29f,-3.37f),40);
            traveler.Hide();
            await Look("Chest",At(-1.77f,1.09f,-1.52f),At(-3,.57f,-3),35);
            await Look("Tiles",At(-6.78f,5.26f,-2.57f),At(-2,2.35f,-5.8f),40);
            await Look("Door",At(-.32f,1.38f,-1.16f),At(-1,1.4f,-4),59);
            Stock.Toggle(door);
            await Look("Hall",At(-1.22f,1.45f,-2.15f),At(-1.54f,1.02f,-5.4f),63);
            await Look("Wicket",At(2.84f,1.54f,-1.65f),At(8,1.46f,0));
            Stock.Toggle(foot);
            await Look("Barn",At(1.49f,2.07f,3.27f),At(3.94f,2.02f,-5.4f),36);
            Walker.Position=At(-.78f,.025f,-1.18f);
            traveler.Show();
            traveler.Rotation=new Vector3(0,-.98f,0);
            for(int i=0;i<16;i++)traveler.Animate(.05,0);
            var animal=herd[1];
            animal.Body.Position=At(3.44f,.01f,-1.37f);
            animal.Body.Rotation=new(0,1.81f,0);
            animal.Skin.Posture("alert");
            for(int i=0;i<20;i++)animal.Skin.Animate(.05f,0,"well");
            await Look("Shelter",At(-1.52f,1.48f,3.84f),At(1.85f,1.84f,-2.36f),46);
            await Look("Valley",At(-.43f,1.79f,5.62f),At(1.19f,1.56f,-2.7f),43);
        }
        finally { RenderingServer.RenderLoopEnabled=true; }
    }
}
