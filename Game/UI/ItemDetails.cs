using System;
using Godot;

public partial class FieldGuide {
    static string UseFor(string key)=>key switch {
        "timber"=>"Build from your bag or nearby storage.",
        "wood"=>"Shape into handles, pipes and saddles.",
        "stone"=>"Combine with driftwood to craft hand tools.",
        "reed"=>"Bind a harness, saddle, pipe or dart.",
        "bloom"=>"Offer to a wild Parasaur with E.",
        "poppy"=>"Combine with fiber to make a sleep dart.",
        "knife"=>"Equip to cut Duskbells. Keep for crafting.",
        "axe"=>"Equip and click a fallen tree to gather timber.",
        "hammer"=>"Right-click to choose. Left-click to build or salvage.",
        "hoe"=>"Hold left-click and drag to level the ground.",
        "pipe"=>"Assign a slot, equip it, then left-click to fire.",
        "dart"=>"Use with a reed pipe from 5–14 m away.",
        "harness"=>"Fit to a tame for extra carrying capacity.",
        "saddle"=>"Fit to a Parasaur to ride it with E.",
        _=>""
    };
    void DrawDrag(){
        var key=held.Source.Key;
        var r=new Rect2(cursor-new Vector2(30,30),new Vector2(60,60));
        Plate(r.Position.X,r.Position.Y,60,60,amber);
        DrawItem(key,cursor,52);
        int amount=held.One?1:held.Count;
        bool transfer=held.Slot<0 && PackOpen && !(held.Source.Pack&&Crafting) && GridBounds(!held.Source.Pack).Grow(5).HasPoint(cursor);
        if(transfer)amount=Math.Min(amount,Game.Transferable(key,!held.Source.Pack));
        string badge=amount==0?"No room":amount.ToString();
        Ink(badge,bold,16,cursor.X,cursor.Y+25,amount==0?coral:parchment,true);
    }
    void DrawDetails(Tile item){
        string key=item.Key;
        var anchor=GridItem(key,item.Pack);
        if(!anchor.HasArea())return;
        var plan=item.Plan?Game.PlanFor(key):null;
        int rows=item.Plan?plan.Cost.Count+(plan.NeedsKnife?1:0):0;
        int w=PanelWidth,h=item.Plan?147+rows*32:PackOpen?150:119;
        float x=Start(item.Pack);
        float y=Margin+InventoryHeight(item.Pack)+8;
        Plate(x,y,w,h,new Color("93a689"));
        DrawItem(key,new(x+32,y+30),44);
        Ink(Cargo.Label(key),title,20,x+63,y+36,amber,false,false);
        if(!item.Pack&&!item.Plan&&Expedition.CanBind(key)){
            int slot=BoundSlot(key);
            RightText(slot>=0?"Hotbar   "+(slot+1):"1–8   Assign",bold,14,x+w-15,y+36,slot>=0?mint:muted);
        }
        Ink(UseFor(key),body,15,x+15,y+70,parchment,false,false);
        Stroke(new(x+15,y+82),new(x+w-15,y+82),rule,1);
        if(item.Plan){
            bool shared=Game.NearbyChestCount>0;
            Ink("Required",bold,14,x+15,y+103,muted,false,false);
            if(shared){
                RightText("Bag",bold,14,x+245,y+103,muted);
                RightText("Chests",bold,14,x+333,y+103,muted);
                RightText("Need",bold,14,x+w-15,y+103,muted);
            }else RightText("Have / Need",bold,14,x+w-15,y+103,muted);
            float top=y+127;
            void Ingredient(string ingredient,int n,bool tool=false){
                int have=Game.CraftCount(ingredient);
                DrawItem(ingredient,new(x+29,top-4),28);
                Ink(Cargo.Label(ingredient)+(tool?"   ·   kept":""),body,16,x+53,top+2,parchment,false,false);
                if(shared){
                    int carried=Game.Have(ingredient);
                    RightText(carried.ToString(),bold,16,x+245,top+2,carried>0?parchment:muted);
                    RightText((have-carried).ToString(),bold,16,x+333,top+2,have>carried?parchment:muted);
                    RightText(n.ToString(),bold,16,x+w-15,top+2,have<n?coral:mint);
                }else RightText(have+"  /  "+n,bold,16,x+w-15,top+2,have<n?coral:mint);
                top+=32;
            }
            foreach(var (material,n) in plan.Cost)Ingredient(material,n);
            if(plan.NeedsKnife)Ingredient("knife",1,true);
            string reason=CraftIssue(key);
            Ink(reason??"Ready to craft",bold,15,x+15,y+h-14,reason==null?mint:amber,false,false);
            RightText(Cargo.Kg(Cargo.Mass(key)),bold,15,x+w-15,y+h-14,muted);
        }else{
            int count=Amount(key,item.Pack),mass=Cargo.Mass(key);
            Ink(Cargo.Kg(mass)+" each",body,15,x+15,y+105,muted,false,false);
            RightText(count+"  ·  "+Cargo.Kg(mass*count)+" total",bold,15,x+w-15,y+105,mint);
            if(PackOpen){
                int n=Game.Transferable(key,!item.Pack);
                string hint=n>0?"T    Move "+n+(item.Pack?" to inventory":ChestOpen?" to chest":" to pack"):
                    TransferIssue(item.Pack);
                Ink(hint,bold,15,x+15,y+136,amber,false,false);
            }
        }
    }
}
