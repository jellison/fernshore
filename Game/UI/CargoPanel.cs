using System;
using Godot;

public partial class FieldGuide {
    private static readonly string[] packOrder={
        "timber","wood","stone","reed","bloom","poppy","knife","axe","pipe","dart","harness","saddle"
    };
    // Each button takes its item and direction from the visible selection.
    // The host rechecks the bound animal, distance, cargo and equipment on click.
    private string CargoPanel(){
        string name=Game.CargoName,gear=Game.Gear,key=selectedItem;
        bool near=name!=null,canAct=!Game.Connecting&&!Game.Mounted;
        bool busy=near&&Game.PackBusy;
        bool pack=near&&gear!=null,ready=canAct&&pack&&!busy;
        bool store=canAct&&Game.AtStockpile;
        int weight=pack?Game.PackWeight:0,limit=pack?Game.PackCapacity(gear):0;
        int count=Game.Have(key),loaded=pack?Game.PackCount(key):0;
        int timber=pack?Game.PackCount("timber"):0;
        string help=Game.Mounted?"Dismount to change equipment or move cargo.":
            busy?"Wait for the rider to dismount.":
            !near?"Face a tame up close and reopen Cargo with X.":
            !pack?"Craft a pack harness or saddle, then fit it here.":
            Game.BagWeight>Cargo.Limit?"You’re overloaded. Move supplies to the pack or stockpile.":
            gear=="saddle"?"Your satchel also counts toward the saddle limit while riding.":
            "Lead a harnessed animal with F. Fit a saddle to ride.";
        var mouse=GetLocalMousePosition();
        void Rule(float y)=>Stroke(new(Left+412,Top+y),new(Left+830,Top+y),rule,1);
        void ActionButton(float x,float y,float w,string label,Action handler,bool enabled,
                          string hoverTip=null,bool highlight=false){
            Rect2 r=new(Left+x,Top+y,w,37);
            bool hover=r.HasPoint(mouse);
            if(enabled)targets.Add((r,()=>{
                handler();
                actionUntil=Time.GetTicksMsec()+2800;
            }));
            if(hover && hoverTip!=null)help=hoverTip;
            var fill=highlight?amber:panelButton;
            if(hover)fill=highlight?fill.Lightened(.14f):hoverButton;
            Box(r.Position.X,r.Position.Y,w,r.Size.Y,enabled?fill:new Color("162c2b"));
            Ink(label,bold,16,r.GetCenter().X,r.Position.Y+24,!enabled?new Color("8aa59f"):highlight?night:parchment,true,false);
        }

        Label("Supplies",title,21,34,195,parchment);
        RightLabel("Satchel",bold,15,278,194,mint);
        RightLabel("Pack",bold,15,357,194,mint);
        VLine(387,178,558);
        for(int i=0;i<packOrder.Length;i++){
            var item=packOrder[i];
            int mine=Game.Have(item),theirs=pack?Game.PackCount(item):0;
            float y=222+29*i;
            Rect2 r=new(Left+34,Top+y-14,337,28);
            bool hover=r.HasPoint(mouse),selected=key==item;
            targets.Add((r,()=>{selectedItem=item;actionUntil=0;}));
            if(selected||hover)Box(r.Position.X,r.Position.Y,r.Size.X,r.Size.Y,selected?panelButton:hoverButton,4);
            if(selected)Diamond(Left+46,Top+y,4,amber);
            Label(Cargo.Label(item),selected?bold:body,16,59,y+5,selected?amber:mine+theirs>0?parchment:muted);
            RightLabel(mine.ToString(),bold,16,278,y+5,mine>0?mint:muted);
            RightLabel(pack?theirs.ToString():"–",bold,16,357,y+5,theirs>0?mint:muted);
        }
        Label(name??"Animal pack",title,21,412,195,parchment);
        string fitted=gear=="saddle"?"Saddle":"Harness";
        RightLabel(!near?"No tame in reach":!pack?"No gear":fitted+"    "+Cargo.Kg(weight)+" / "+Cargo.Kg(limit),
            bold,15,830,194,busy?amber:mint);
        WeightBar(412,207,418,weight,limit);
        if(near){
            string message=busy?"A friend is riding "+name+".":
                !pack?"Fit a harness for cargo or a saddle to ride.":
                gear=="saddle"?"Riding load with satchel    "+Cargo.Kg(weight+Game.BagWeight)+" / "+Cargo.Kg(limit):
                weight>Game.PackCapacity("saddle")?"Unload "+Cargo.Kg(weight-Game.PackCapacity("saddle"))+" before fitting a saddle.":
                "A harness carries cargo. A saddle lets you ride.";
            void Fit(float x,float w,string next,string caption){
                string issue=Game.GearIssue(next);
                bool active=next==gear;
                string action=next==null?"Remove":active?"Fitted":"Fit "+caption;
                string preview=next==null?"Return the equipment to your satchel.":
                    caption+" after fitting    "+Cargo.Kg(weight)+" / "+Cargo.Kg(Game.PackCapacity(next));
                ActionButton(x,226,w,action,()=>Game.Equip(next),canAct&&!busy&&!active&&issue==null,
                    active?"Currently fitted":issue??preview,!active&&issue==null);
                if(next!=null){
                    int capacity=Game.PackCapacity(next);
                    string sub=caption+"   "+Cargo.Kg(capacity);
                    Ink(sub,body,14,Left+x+w/2,Top+281,weight>capacity?amber:muted,true,false);
                }
            }
            Fit(412,145,"harness","Harness");
            Fit(565,145,"saddle","Saddle");
            Fit(718,112,null,"");
            TextRow(message,306,418,gear=="saddle"&&weight+Game.BagWeight>limit?amber:muted,412,15);
        }else{
            TextRow(Game.Mounted?"Dismount before moving supplies.":"Stand beside a tame and open Cargo with X.",251,418,parchment,412);
            TextRow("A harness lets your tame haul a heavier load.",277,418,muted,412,16);
            TextRow("Fit a saddle to ride with a lighter pack.",300,418,muted,412,16);
        }

        Rule(320);
        SupplyGlyph(key,Left+427,Top+344,amber);
        Label(Cargo.Label(key),bold,18,454,350,parchment);
        RightLabel(Cargo.Kg(Cargo.Mass(key))+" each",body,15,830,349,muted);
        string loadNote="Move "+Cargo.Label(key)+" from your satchel to the pack.";
        string takeNote="Move "+Cargo.Label(key)+" from the pack to your satchel.";
        ActionButton(412,364,96,"Load 1",()=>Game.Transfer(key,true,false),ready&&count>0,ready?loadNote:null);
        ActionButton(514,364,96,"Load all",()=>Game.Transfer(key,true,true),ready&&count>0,ready?loadNote:null);
        ActionButton(632,364,96,"Take 1",()=>Game.Transfer(key,false,false),ready&&loaded>0,ready?takeNote:null);
        ActionButton(734,364,96,"Take all",()=>Game.Transfer(key,false,true),ready&&loaded>0,ready?takeNote:null);

        Rule(419);
        Label("Camp stockpile",title,20,412,448,parchment);
        RightLabel(Game.Stock.TimberLeft+" timber",bold,16,830,448,store?mint:muted);
        if(store){
            bool carried=Game.Have("timber")>0,available=Game.Stock.TimberLeft>0;
            const string put="Store timber from your satchel for building.";
            const string get="Take timber from camp into your satchel.";
            ActionButton(412,461,96,"Store 1",()=>Game.Store(true,false),carried,put);
            ActionButton(514,461,96,"Store all",()=>Game.Store(true,true),carried,put);
            ActionButton(632,461,96,"Take 1",()=>Game.Store(false,false),available,get);
            ActionButton(734,461,96,"Take all",()=>Game.Store(false,true),available,get);
            bool unload=ready&&timber>0&&Game.UnloadReady;
            string unloadLabel=unload?"Unload "+timber+" timber from "+name:
                busy?"Wait for the rider":timber>0?"Bring "+name+" closer to camp":"No timber in the animal pack";
            ActionButton(412,511,418,unloadLabel,Game.Unload,unload,
                unload?"Transfer the whole timber load to camp in one step.":null,unload);
        }else{
            TextRow("Bring timber to the stockpile at camp.",488,418,muted,412,17);
            TextRow("You can unload a pack there in one step.",515,418,muted,412,17);
            TextRow("Building nearby draws from the stockpile.",542,418,muted,412,17);
        }
        return help;
    }
}
