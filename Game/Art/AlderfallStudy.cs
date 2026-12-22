using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

public partial class Expedition
{
    // --shoot --forage --alderfall uses the disposable forage clearing.
    async Task AlderfallStudy(Func<string,Task> photo)
    {
        field=field with {Discoveries=CoastKit.Materials.Keys.ToArray()};
        foreach(string item in CoastKit.Materials.Keys)me.Bag[item]=item=="timber"?12:3;
        foreach(string item in CoastKit.Plans.Keys)me.Bag[item]=item=="dart"?6:1;
        string[] belt={"axe","spear","pipe","bloom","saddle","hoe","harness","hammer"};
        for(int i=0;i<belt.Length;i++)BindSlot(i,belt[i]);
        SetCamera(0,-.23f);
        SelectSlot(0);
        Notice="";
        await Step(16);
        await photo("Field");
        Tap(Key.Tab);await Step(3);await photo("Pack");
        Tap(Key.Tab);Tap(Key.C);await Step(3);await photo("Craft");
        Tap(Key.Tab);SetCamera(-.65f,-.46f);
        SelectSlot(5);await Step(6);await photo("Blocked");
        SetCamera(.45f,-.34f);await Step(6);await photo("Level");
        SelectSlot(7);
        Click(MouseButton.Right);await Step(3);await photo("Build");
        Tap(Key.Key3);await Step(3);await photo("Placement");
        Tap(Key.Escape);Tap(Key.H);await Step(3);await photo("Guide");
        SetPause(true);
        Hud.Visible=false;
        traveler.Hide();
        await RecoveryStudy(photo,false);
        Rebuild(417,true);
        SetPause(false);
        SetCamera(0,-.16f);
        await Step(8);
        Hud.Visible=false;
        await photo("Trail");
        SetPause(true);
        var coast=new Camera3D{Near=.1f,Far=480,Fov=58};
        island.AddChild(coast);
        coast.MakeCurrent();
        coast.Position=Surface(new(-12,6),2.9f);
        coast.LookAt(new Vector3(-34,.15f,-15));
        await photo("Sound");
        coast.Position=Surface(new(-14,-9),1.4f);
        coast.LookAt(new Vector3(-17,.58f,-27));
        await photo("Shore");
    }

    // Animate the real rig through the down, dressed and mobile stages.
    // Only the camera and the time of each transition are choreographed.
    async Task RecoveryStudy(Func<string,Task> photo,bool motion)
    {
        var origin=Land.Landing;
        var view=new Camera3D{Near=.045f,Far=480,Fov=40};
        island.AddChild(view);
        view.MakeCurrent();
        if(!motion){
            var pack=new RecoveryArt{Position=Surface(origin+new Vector2(-.65f,-3),.01f)};
            var pouch=new RecoveryArt{Loose=true,Position=Surface(origin+new Vector2(.62f,-2.7f),.01f)};
            island.AddChild(pack);
            island.AddChild(pouch);
            var target=pack.Position+new Vector3(.58f,.89f,0);
            view.Position=target+new Vector3(.88f,.24f,-3.2f);
            view.LookAt(target);
            await photo("Recovery");
            pack.Free();pouch.Free();
        }
        var patient=new BrackenVisual{Position=Surface(origin+new Vector2(.15f,-3),0)};
        patient.SetGear(null,0);
        island.AddChild(patient);
        var rig=patient.Rig;
        Vector3 FocusNeck()=>rig.GlobalTransform*(rig.GetBoneGlobalPose(rig.FindBone("Neck")).Origin
            .Lerp(rig.GetBoneGlobalPose(rig.FindBone("Nape")).Origin,.58f));
        if(motion){
            for(int i=0;i<60;i++)patient.Animate(1.0/60,0,"critical");
            var focus=FocusNeck();
            for(int frame=0;frame<120;frame++){
                string stage=frame<28?"critical":frame<52?"stable":"wounded";
                patient.Animate(1.0/30,0,stage);
                float t=Mathf.SmoothStep(0,112,frame);
                focus=focus.Lerp(FocusNeck(),.42f);
                view.Position=focus+new Vector3(-4.16f-2.32f*t,.77f,-1.62f-1.47f*t);
                view.LookAt(focus+new Vector3(0,.31f+.126f*t,-.12f));
                await photo($"Aid{frame:000}");
            }
            return;
        }
        foreach(string stage in new[]{"critical","stable","wounded"}){
            for(int i=0;i<95;i++)patient.Animate(1.0/60,0,stage);
            var at=FocusNeck();
            view.Position=at+new Vector3(stage=="wounded"?-5.62f:-4.62f,.65f,-1.63f);
            view.LookAt(at+new Vector3(0,.36f,-.17f));
            await photo(stage);
        }
    }
}
