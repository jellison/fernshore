using Godot;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

public partial class Expedition
{
    // An isolated field guide. Only --shoot changes the positions in this glade.
    public async Task ForageStudy(string folder)
    {
        if(!IsTesting)throw new InvalidOperationException();
        RenderingServer.RenderLoopEnabled=false;
        try
        {
            var args=OS.GetCmdlineUserArgs();
            // The chest and demonstration patches are laid out for the original clearing.
            Rebuild(11209,true,"Alderfall Grove",valley:true);
            StageWildlife();
            var origin=Land.Landing;
            var spots=field.Spots.ToArray();
            int Place(string kind,float x,float z,bool shore=false)
            {
                int i=Array.FindIndex(spots,p=>p.Kind==kind && p.Shore==shore);
                var at=origin+new Vector2(x,z);
                spots[i]=spots[i] with { X=at.X,Z=at.Y };
                return i;
            }
            int[] samples={Place("bloom",-1.41f,-1.96f),Place("stone",1.4f,-2.27f),
                Place("wood",-1.22f,-4.68f),Place("poppy",1.68f,-5.08f),
                Place("reed",-2.3f,-7.15f),Place("timber",.92f,-8.5f),Place("timber",-4.8f,-3.07f,true)};
            // Keep the two natural blue reed beds clear of the demonstration trees.
            foreach(int j in new[]{15,16})
            {
                var siteAt=origin+new Vector2(j==15?4.8f:-5.7f,-7.35f);
                spots[j]=spots[j] with { X=siteAt.X,Z=siteAt.Y };
            }
            SetField(field with {Spots=spots});
            var site=new Site(origin+new Vector2(3,-1),false,Piece.Chest);
            Stock.Exchange(site.Cost);
            var box=Stock.Place(site)??throw new InvalidOperationException(Stock.Check(site));
            box.Items=new(){{"axe",1},{"spear",1}};
            RefreshVisibility();
            Expect(samples.All(i=>patchArt[i].Gatherable && !Trees.Blocked(spots[i].X,spots[i].Z,.6f)),
                "Seven open gathering sites near the chest");
            if(args.Contains("--sample-world"))
            {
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
                if(frame.SaveJpg(Path.Combine(folder,name+".jpg"),.982f)!=Error.Ok)throw new IOException(name);
                GD.Print("Photo "+name);
                RenderingServer.RenderLoopEnabled=false;
            }
            if(args.Contains("--aid-motion")){
                SetPause(true);
                Hud.Visible=false;
                traveler.Hide();
                await RecoveryStudy(Photo,true);
                return;
            }
            if(args.Contains("--alderfall")){
                await AlderfallStudy(Photo);
                return;
            }
            if(args.Contains("--tool-motion"))
            {
                await ToolMotion(samples[5],Photo,args.Contains("--sample-take"));
                return;
            }
            if(args.Contains("--gather-walk"))
            {
                await GatherWalk(samples,Photo,args.Contains("--sample-take"));
                return;
            }
            SetCamera(0,-.35f);
            await Step(8);
            await Photo("Arrival");
            SetPause(true);
            Hud.Visible=false;
            var view=new Camera3D{Near=.055f,Far=480,Fov=42};
            island.AddChild(view);
            view.MakeCurrent();
            foreach(int i in samples)
            {
                var spot=spots[i];
                string name=spot.Shore?"shore":spot.Kind;
                var node=patchArt[i];
                GD.Print($"Model {name} {node.Mesh.GetFaces().Length/3} triangles {node.Mesh.GetAabb()}");
                bool low=name is "wood" or "stone" or "timber" or "shore";
                float dist=name switch {"timber"=>2.56f,"shore"=>2.14f,"reed"=>2.11f,"bloom" or "poppy"=>1.96f,_=>1.65f};
                view.Position=node.Position+new Vector3(name=="timber"?-.55f:.23f,low?.76f:.68f,.87f)*dist;
                view.LookAt(node.Position+Vector3.Up*(low?.157f:name=="reed"?.69f:.586f));
                await Photo(name);
            }
            view.Position=Surface(origin+new Vector2(-2.68f,-.39f),1.29f);
            view.LookAt(Surface(origin+new Vector2(1.24f,-6.2f),.55f));
            await Photo("Glade");
            traveler.Show();
            Walker.Position=Surface(origin+new Vector2(-.63f,-3.02f),.01f);
            traveler.Rotation=new(0,2.67f,0);
            traveler.HoldPipe(false,false,0,-.32f);
            traveler.Carry("bloom",0);
            for(int j=0;j<16;j++)traveler.Animate(.04f,0);
            view.Position=Surface(origin+new Vector2(-2.25f,.36f),1.17f);
            view.LookAt(Surface(origin+new Vector2(-.26f,-3.03f),.88f));
            await Photo("Wren");
            view.Position=Surface(origin+new Vector2(-.32f,.18f),1.04f);
            view.LookAt(Surface(origin+new Vector2(-.18f,-2.96f),.91f));
            view.Fov=40;
            await Photo("Forager");
            traveler.Hide();
            // Find the shelf side of a real tree using the local geometry.
            var oaks=Trees.GetChildren().OfType<MultiMeshInstance3D>()
                .Where(t=>t.Name.ToString().StartsWith("Oak_")).Select(t=>t.Multimesh).ToList();
            var oak=oaks.SelectMany(m=>Enumerable.Range(0,m.InstanceCount).Select(m.GetInstanceTransform))
                .MinBy(t=>t.Origin.DistanceSquaredTo(Walker.Position));
            using var bark=oaks[0].Mesh.SurfaceGetArrays(0);
            var corners=bark[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var direction=oak.Basis*corners[^1];
            direction.Y=0;
            var outward=direction.Normalized();
            view.Position=oak.Origin+outward*2.18f+Vector3.Up*.99f+outward.Cross(Vector3.Up)*.64f;
            view.LookAt(oak.Origin+outward*.42f+Vector3.Up*.74f);
            await Photo("Shelves");
        }
        finally { RenderingServer.RenderLoopEnabled=true; }
    }

    // Show both camera views with the normal inputs and hit timers.
    async Task ToolMotion(int index,Func<string,Task> photo,bool preview)
    {
        var tree=field.Spots[index];
        me.Bag["spear"]=me.Bag["axe"]=1;
        BindSlot(0,"spear");BindSlot(1,"axe");SelectSlot(1);
        Walker.Position=Surface(Xz(tree)+Vector2.Down*.98f,.04f);
        await AimAt(Surface(Xz(tree),1.12f));
        await Step(18);
        Notice="";
        var side=new Camera3D{Near=.06f,Far=450,Fov=45};
        island.AddChild(side);
        for(int f=0;f<190;f++)
        {
            if(f is 49 or 151)
            {
                Tap(Key.V);
                Hud.Visible=f==151;
                if(f==49)side.MakeCurrent();else Camera.MakeCurrent();
            }
            if(f is >=49 and <117)
            {
                float tilt=Mathf.SmoothStep(90,115,f);
                side.Position=Walker.Position+new Vector3(3.14f+tilt,.98f,.56f+.42f*tilt);
                side.LookAt(Walker.Position+new Vector3(0,1.05f+.56f*tilt,-.69f));
            }
            if(f is 12 or 32 or 61 or 81)
            {
                Expect(plant?.Id==tree.Id,"Centered on tree");
                Click();
            }
            if(f==117)
            {
                Expect(Have("timber")==4*TimberYield(tree) && patchArt[index].Spent,"Felled the tree in four blows");
                await Step(120);
                Walker.Position=Surface(Land.Landing+new Vector2(0,-2.9f),.04f);
                side.Position=Walker.Position+new Vector3(4.05f,1.28f,.23f);
                side.LookAt(Walker.Position+new Vector3(0,1.07f,-1.14f));
                SelectSlot(0);
            }
            if(f is 117 or 151)
            {
                hunter.Position=Surface(Flat(Walker.Position)+Vector2.Up*2.18f+Vector2.Right*(f==117?.84f:.42f),.03f);
                hunter.Velocity=Vector3.Zero;
                Hunt.Pos=new(hunter.Position);
                Hunt.Angle=f==117?2.03f:1.63f;
                State("distracted",5);
                SetCamera(0,-.18f);
            }
            if(f is 130 or 164)Click();
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            if(!preview || f is 2 or 17 or 21 or 55 or 66 or 70 or 96 or 111 or 126 or 137 or 158 or 167 or 171 or 184)
                await photo($"Tool{f:000}");
        }
        side.QueueFree();
        Expect(Hunt.Health.Hp==50,"Two jabs landed");
    }

    // Six short approaches, captured with fixed 30 Hz rendering. Only the
    // starting marks and the spear and axe are staged. Use normal controls.
    async Task GatherWalk(int[] samples,Func<string,Task> photo,bool preview)
    {
        me.Bag["spear"]=me.Bag["axe"]=1;
        BindSlot(0,"spear");BindSlot(1,"axe");
        int frame=0;
        foreach(int take in new[]{0,1,2,4,3,5})
        {
            int index=samples[take];
            var patch=field.Spots[index];

            if(take==5)SelectSlot(1);
            float height=take switch {1 or 2=>.24f,5=>1.04f,4=>.69f,_=>.61f};
            var target=Surface(Xz(patch),height);
            var offset=new Vector2(take%2==0?.32f:-.35f,1).Normalized();
            Walker.Position=Surface(Xz(patch)+offset*(take==5?3.14f:2.63f),.042f);
            await AimAt(target);
            await Step(12);
            Notice="";
            int before=Have(patch.Kind);
            Input.ActionPress("bridle");
            Input.ActionPress("walk_w");
            try
            {
                for(int f=0;f<60;f++,frame++)
                {
                    var delta=target-(Walker.Position+Vector3.Up*1.64f);
                    float drift=1-Mathf.SmoothStep(0,1,f/25f);
                    SetCamera(Face(Flat(delta))+.16f*drift,Mathf.Atan2(delta.Y,Flat(delta).Length())+.19f*drift+(take==5?.4f:.064f)*Mathf.SmoothStep(39,61,f));
                    if(f==19)Input.ActionRelease("walk_w");
                    if(f==28)
                    {
                        Expect(plant?.Id==patch.Id,"Aimed at "+patch.Kind);
                        if(take==5)Click();else Tap(Key.E);
                    }
                    await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    if(f==39)Expect(clippings.Count==1 && patchArt[index].Spent==(take!=5),
                        "One harvest effect for "+patch.Kind);
                    if(!preview || f is 0 or 24 or 37 or 57)await photo($"Pick{frame:000}");
                }
                Expect(Have(patch.Kind)==before+CoastKit.Materials[patch.Kind].Yield && patchArt[index].Gatherable==(take==5),
                    "Picked "+patch.Kind+" once");
            }
            finally
            {
                Input.ActionRelease("walk_w");
                Input.ActionRelease("bridle");
            }
        }
    }
}
