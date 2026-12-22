using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

public partial class Expedition
{
    // Only entered by the offline --shoot fixture, after the sample save.
    async Task TrailKitStudy(Vector2 origin, Func<string, Task> photo)
    {
        var args=OS.GetCmdlineUserArgs();
        if(!args.Contains("--kit-ride"))await photo("Arrival");
        string[] tools={"axe","hammer","hoe","knife","pipe","bloom"};
        me.Bag["dart"]=5;
        for(int i=0;i<tools.Length;i++){
            me.Bag[tools[i]]=1;
            BindSlot(i,tools[i]);
        }
        if(args.Contains("--kit-ride")){
            await TrailKitRide(origin,photo,args.Contains("--sample-take"));
            return;
        }
        Walker.Position=Surface(origin+new Vector2(-1.1f,1.9f),.035f);
        SetCamera(.096f,-.125f);
        for(int i=0;i<tools.Length;i++){
            SelectSlot(i);
            await Step(20);
            if(HeldItem!=tools[i])throw new InvalidOperationException(HeldItem);
            Notice="";
            await photo(tools[i]);
            var count=handGear.FindChildren("*","MeshInstance3D",true,false).Cast<MeshInstance3D>()
                .Where(part=>part.IsVisibleInTree()).Sum(part=>part.Mesh.GetFaces().Length/3);
            GD.Print($"Hand {tools[i]} {count} triangles");
        }
        SelectSlot(0);
        Tap(Key.V);
        await Step(22);
        await photo("Shoulder");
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
            await photo(name);
        }
        traveler.Rotation=new(0,-2.74f,0);
        Walker.Position=At(-.62f,.01f,-.96f);
        for(int i=0;i<20;i++)traveler.Animate(.05,0);
        await Look("Ranger",At(-2.52f,1.18f,1.09f),At(-.57f,1.00f,-1),44);
        herd[0].Body.Hide();
        await Look("Camp",At(.32f,1.84f,3.71f),At(1.52f,1.87f,-2.15f),56);
        traveler.Hide();
        var animal=herd[1];
        await Look("Leather",At(3.27f,2.41f,1.4f),At(2.96f,2.23f,-1.34f),39);
        await Look("Saddle",At(.13f,2.64f,3.83f),At(3.21f,1.9f,-1.52f),41);
        await Look("Bags",At(4.86f,2.84f,.8f),At(3.15f,2.15f,-1.14f),35);
        animal.Skin.SetGear("harness",0);
        await Look("Frame",At(2.22f,3.24f,.96f),At(2.95f,2.19f,-1.28f),39);
        animal.Skin.SetGear("harness",24);
        await Look("Freight",At(5.23f,3.07f,1.86f),At(3.22f,2.52f,-1.16f),35);
        await Look("Haul",At(.13f,2.64f,3.83f),At(3.21f,1.9f,-1.52f),41);
        animal.Skin.SetGear("saddle",6);
        animal.Skin.SetRider(true);
        for(int i=0;i<15;i++)animal.Skin.Animate(.05f,0,"well");
        await Look("Mounted",At(3.46f,2.37f,3.71f),At(3.24f,2.05f,-1.52f),48);
        await Look("Seat",At(3.85f,2.61f,2.81f),At(3.09f,2.54f,-1.30f),36);
    }

    // Two takes, 30 Hz. Keep the normal first-person view, then follow the
    // loaded animal from the side to expose the moving girth and stirrups.
    async Task TrailKitRide(Vector2 origin,Func<string,Task> photo,bool sample)
    {
        var tide=herd[1];
        var pose=tide.State;
        bool Draw(int f)=>!sample || f%16==0 || f is 95 or 215;
        Walker.Position=Surface(origin+new Vector2(-.27f,1.57f),.035f);
        SetCamera(.08f,-.107f);
        SelectSlot(0);
        Notice="";
        await Step(19);
        for(int f=0;f<96;f++)
        {
            if(f==33){ SelectSlot(1); Notice=""; }
            if(f==64){ SelectSlot(4); Notice=""; }
            SetCamera(.51f-1.19f*Mathf.SmoothStep(0,1,f/95f),-.114f+.195f*Mathf.SmoothStep(0,1,f/95f));
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            if(Draw(f))await photo($"Kit{f:000}");
        }
        Tap(Key.Q);
        Stock.Toggle(Stock.Parts.Single(p=>p.Site.Kind==Piece.StockGate));
        tide.Body.Position=Surface(origin+new Vector2(2.11f,6.3f),.04f);
        tide.Body.Rotation=Vector3.Up*Mathf.Pi;
        pose.Angle=Mathf.Pi;
        pose.Pos=new(tide.Body.Position);
        pose.Pack.Items["timber"]=6;
        Walker.Position=Surface(origin+new Vector2(3.89f,6.6f),.04f);
        string error=MountAnimal(me,pose.Id);
        if(error!=null)throw new InvalidOperationException(error);
        SetCamera(Mathf.Pi-.16f,-.245f);
        ShowHud=false;
        var lens=new Camera3D {Near=.06f,Far=480,Fov=43};
        island.AddChild(lens);
        lens.MakeCurrent();
        await Step(14);
        try
        {
            Input.ActionPress("bridle");
            Input.ActionPress("walk_w");
            for(int f=96;f<216;f++)
            {
                if(f==152)Input.ActionRelease("bridle");
                if(f==184){Camera.MakeCurrent();ShowHud=true;}
                if(f==192)Input.ActionPress("run");
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                if(!Mounted || !tide.Skin.Visible)throw new InvalidOperationException($"Seat at {f}");
                if(!Draw(f))continue;
                float t=(f-96)/143f, a=-.23f-.47f*t;
                var point=tide.Body.Position+new Vector3(0,1.95f,.27f);
                float dist=6.70f+1.16f*Mathf.SmoothStep(.02f,.85f,t);
                lens.Position=point+new Vector3(dist*Mathf.Cos(a),1.23f+.24f*t,dist*Mathf.Sin(a));
                lens.LookAt(point);
                if(f%16==0)GD.Print($"Ride {f} speed {pose.Speed:F1} m/s");
                await photo($"Kit{f:000}");
            }
            Expect(pose.Speed>6,"Loaded ride reached a sprint");
        }
        finally
        {
            Input.ActionRelease("walk_w");
            Input.ActionRelease("bridle");
            Input.ActionRelease("run");
        }
    }
}
