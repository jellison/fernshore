using Godot;
using System;
using System.Linq;
using System.Collections.Generic;
using static CoastKit;

public partial class Expedition {
    // Slots point into the owner's bag. Binding, swapping and clearing never
    // relocate a stack or move weight out of the player's carried load.
    public static bool CanBind(string item)=>item is "pipe" or "spear" or "axe" or "hammer" or "hoe" or "bloom" or "harness" or "saddle";
    public static bool ValidBindings(UserPose user){
        if(!double.IsFinite(user.LastShot)||user.Selected is < -1 or >=8)return false;
        if(user.Belt==null)return user.Selected==-1;
        if(user.Belt.Length!=8||user.Selected>=0&&user.Belt[user.Selected]==null)return false;
        for(int i=0;i<8;i++){
            var item=user.Belt[i];
            if(item!=null&&(!CanBind(item)||user.Bag==null||user.Bag.GetValueOrDefault(item)<1||
                Array.IndexOf(user.Belt,item)!=i))return false;
        }
        return true;
    }
    public string SlotItem(int i)=>i is >=0 and <8 ? me?.Belt[i]:null;
    int? SlotNumber(string item){
        int i=Array.IndexOf(me.Belt,item);
        return i>=0?i+1:null;
    }
    public string HeldItem=>me==null||Mounted?null:me.Held;
    public int ActiveSlot=>HeldItem==null?-1:me.Selected;
    public void BindSlot(int slot,string kind)=>Issue(new Operation("bind",Slot:slot,Item:kind));
    public void SwapSlots(int a,int b)=>Issue(new Operation("swap",Slot:a,Other:b));
    string BeltAction(Member u,Operation op,out string note){
        int slot=op.Slot;
        note=null;
        if(op.Op=="select"&&slot==-1){u.Selected=-1;return null;}
        if(slot is <0 or >=8)return "Choose a hotbar slot";
        var belt=u.Belt;
        if(op.Op=="select"){
            if(Riding(u))return "Dismount to use a tool";
            if(op.Item==null||belt[slot]!=op.Item||u.Bag.GetValueOrDefault(op.Item)<=0)
                return "Check your hotbar";
            u.Selected=slot;return null;
        }
        var held=u.Held;
        if(op.Op=="swap"){
            if(op.Other is <0 or >=8||belt[slot]==null)return "Choose an item on your hotbar";
            (belt[slot],belt[op.Other])=(belt[op.Other],belt[slot]);
        }else{
            if(op.Item!=null){
                if(!CanBind(op.Item))return "Only usable items go on the hotbar";
                if(u.Bag.GetValueOrDefault(op.Item)<=0)return "Take that item into your satchel first";
                int prior=Array.IndexOf(belt,op.Item);
                if(prior>=0)belt[prior]=null;
                note=Cargo.Label(op.Item)+"   ·   Press "+(slot+1)+" to equip";
            }
            belt[slot]=op.Item;
        }
        u.Selected=held==null?-1:Array.IndexOf(belt,held);
        return null;
    }
    void SelectSlot(int i){
        if(Mounted){Tell("Dismount to use the hotbar");return;}
        string item=SlotItem(i);
        if(item!=null){
            bool wasActive=ActiveSlot==i;
            ResetTool(Tool.Explore);
            Issue(wasActive?new Operation("select"):new Operation("select",Slot:i,Item:item));
        }
    }
    void CycleSlot(int dir){
        int at=ActiveSlot;
        if(at<0)at=dir>0?7:0;
        for(int j=0;j<8;j++){
            at=(at+dir+8)%8;
            if(at!=ActiveSlot&&SlotItem(at)!=null){SelectSlot(at);return;}
        }
    }
    bool aimHeld;
    HandGear handGear;
    double lastSwing=-10;
    public bool Aiming=>aimHeld&&!Hud.SatchelOpen&&!IsPaused&&HeldItem=="pipe";
    public bool ShotReady{get;private set;}
    float Recoil(Member u)=>Math.Clamp(1-(float)(Seconds-u.LastShot)/.3f,0,1);
    float ToolStroke(){
        float swing=(float)((Seconds-lastSwing)/.34);
        return swing is >=0 and <=1 ? Mathf.Sin(Mathf.Pi*swing) : 0;
    }
    void ShowGear(float dt){

        if(HeldItem!="pipe")aimHeld=false;
        Camera.Fov=Mathf.Lerp(Camera.Fov,Aiming?50:66,1-Mathf.Exp(-14*dt));
        if(handGear==null)return;
        handGear.Visible=!shoulder&&HeldItem!=null;
        float speed=IsGuest?latest?.Users.FirstOrDefault(v=>v.Id==PlayerId)?.Speed??0:Flat(Walker.GetRealVelocity()).Length();
        float kick=HeldItem switch {
            "axe"=>ChopPhase(me), "spear"=>JabPhase(me), "pipe"=>Recoil(me), _=>ToolStroke()
        };
        handGear.Present(shoulder?null:HeldItem,Aiming,kick,speed,dt,Have("dart")>0);
    }
    void HandHint(){
        ShotReady=false;
        if(HeldItem==null||recoveryTarget!=null||Hud.BuildOpen||Mode!=Tool.Explore)return;
        switch(HeldItem){
            case "pipe":
                if(subject?.State.Mood=="resting"||subject?.State.Trait!=null)return;
                var mark=TracePipe(me,Camera.Position,-Camera.Basis.Z);
                bool loaded=Have("dart")>0;
                ShotReady=loaded&&Seconds-me.LastShot>=.72&&mark!=null&&FreeTarget(mark,me);
                Tip=Aiming?"5–14 m   ·   Left click   Fire":"Left click   Fire    ·    Hold right   Aim";
                if(!loaded){
                    if(plant==null)Hint="Out of darts   ·   C   Craft";
                    return;
                }
                if(ShotReady)Hint=Aiming?"":"Left click   ·   Sleep dart   ·   "+mark.Name;
                else if(mark!=null&&mark.State.Trust==0&&mark.State.Visitor==null&&mark.State.Mood!="resting")
                    Hint="Dart range   ·   5–14 m";
                else if(subject==null&&plant==null&&Focus==null)Hint=Aiming?"":"Hold right mouse to aim";
                break;
            case "spear":Tip="Left click   Jab   ·   2.3 m";break;
            case "hammer":
                Tip="Right click   Choose a building piece";
                break;
            case "bloom":if(subject?.State is {Trait:null})Tip="Left click   ·   Offer Sunbloom";break;
            case "harness":case "saddle":Tip="Left click   ·   Fit "+Cargo.Label(HeldItem);break;
        }
    }
    void UseSlot(){
        string item=HeldItem;
        switch(item){
            case "pipe":
                Issue(new Operation("dart",Slot:me.Selected,AimYaw:yaw,AimPitch:pitch,Shoulder:shoulder));
                break;
            case "hammer":
                Tell("Right click   Choose a building piece");
                break;
            case "spear":
                if(Seconds-me.JabStart>=JabDuration && Seconds>=me.StepEnd)
                    Issue(new Operation("jab",Slot:me.Selected,AimYaw:yaw,AimPitch:pitch,Shoulder:shoulder));
                break;
            case "axe":
                if(Seconds>=me.StepEnd && Seconds-Math.Max(me.ChopStart,me.LastChopRequest)>=ChopDuration){
                    me.LastChopRequest=Seconds;
                    Issue(new Operation("chop",plant?.Kind=="timber"?plant.Id:null));
                }
                break;
            case "bloom":
                if(subject!=null&&subject.State.Trait==null)Issue(new Operation("offer",subject.State.Id));
                else Tell("Face a wild Parasaur");
                break;
            case "saddle":case "harness":
                if(SelectCargo()){
                    // Require an aimed tame. The F menu also has a nearest-animal fallback.
                    if(Inspected?.Id==CargoId||canRide&&CargoId==DinoId)Equip(item);
                    else Tell("Aim at a tame to fit its gear");
                    ClearCargo();
                }else Tell("Stand beside your tame");
                break;
        }
    }
}
