using Godot;

public partial class FieldGuide
{
    public bool SatchelOpen {get; private set;}
    private ulong lastCraftUntil;

    private static readonly (string Key,Color Tint)[] materials={
        ("bloom",new("ffd176")),
        ("wood",new("e5ad7c")),
        ("stone",new("c9d2d3")),
        ("reed",new("94c8ef")),
        ("poppy",new("d3a7ed"))
    };
    private static readonly string[] crafts={"knife","pipe","dart"};

    public void OpenSatchel(){
        Page(false);
        SatchelOpen=true;
        lastCraftUntil=0;
    }
    private string Missing(int index){
        var item=CoastKit.Plans[crafts[index]];
        if(Game.Connecting)return "Connecting";
        if(Game.Mounted)return "Dismount";
        if(item.Product!="dart" && Game.Have(item.Product)>0)return "In satchel";
        if(item.NeedsKnife && Game.Have("knife")==0)return "Need knife";
        if(!Game.Known(item.Product))return "Undiscovered";
        foreach(var (key,amount) in item.Cost)
            if(Game.Have(key)<amount)return "Need supplies";
        return null;
    }
    private void Make(int index){
        // Recheck stock on click. A guest can still have an action pending at the host.
        if(!SatchelOpen || Missing(index)!=null)return;
        Game.Craft(crafts[index]);
        lastCraftUntil=Time.GetTicksMsec()+3000;
    }
    private void SatchelPanel(){
        void Label(string s,Font font,int size,float x,float y,Color c)=>Ink(s,font,size,Left+x,Top+y,c,false,false);
        void VLine(float x,float y1,float y2)=>Stroke(new(Left+x,Top+y1),new(Left+x,Top+y2),rule,1);
        Label("My supplies",title,24,34,145,parchment);
        Label("Craft by hand",title,24,296,145,parchment);
        const string shared="Recipes shared with the group";
        Label(shared,body,15,830-Width(shared,body,15),144,muted);
        VLine(265,128,372);
        for(int i=0;i<materials.Length;i++){
            var (key,tint)=materials[i];
            float y=183+i*44;
            int count=Game.Have(key);
            SupplyGlyph(key,Left+51,Top+y,tint);
            Label(CoastKit.Materials[key].Label,body,18,81,y+6,count>0?parchment:muted);
            string n=count.ToString();
            Label(n,bold,18,232-Width(n,bold,18),y+6,count>0?mint:muted);
        }
        for(int i=0;i<crafts.Length;i++){
            int index=i;
            var item=CoastKit.Plans[crafts[i]];
            float y=194+i*72;
            bool known=Game.Known(item.Product);
            string issue=Missing(index);
            SupplyGlyph(item.Product,Left+315,Top+y,known?amber:muted);
            string label=item.Label+(item.Product=="dart"?"   × "+Game.Have("dart"):"");
            Label(label,bold,19,352,y-3,known?parchment:muted);
            float x=352;
            foreach(var (key,amount) in item.Cost){
                if(x>352){
                    Label("+",body,15,x+8,y+19,muted);
                    x+=25;
                }
                string cost=amount+" "+CoastKit.Materials[key].Label;
                Label(cost,body,16,x,y+19,Game.Have(key)>=amount?mint:muted);
                x+=Width(cost,body,16);
            }
            Button(685,y-23,145,issue??(index+1)+"   Craft",()=>Make(index),issue==null,issue==null);
            if(i<2)Stroke(new(Left+296,Top+y+36),new(Left+830,Top+y+36),rule,1);
        }
        Separator(393);
        Label("Parasaur field notes",title,23,34,430,parchment);
        const string orders="Face your tame and press F to follow or wait.";
        Label(orders,body,16,830-Width(orders,body,16),429,muted);
        VLine(429,451,560);
        void Route(float x,string key,Color tint,string heading,string a,string b,string c){
            SupplyGlyph(key,Left+x+13,Top+462,tint);
            Label(heading,bold,18,x+39,468,tint);
            Label(a,body,17,x,505,parchment);
            Label(b,body,17,x,531,parchment);
            Label(c,body,17,x,557,parchment);
        }
        Route(34,"bloom",materials[0].Tint,"Contented   ·   Faster recovery at rest",
            "Walk up and face a grazer from 4–6 m.",
            "Press E to offer a Sunbloom. Stand still.",
            "Step back between offers. It takes three.");
        Route(454,"dart",materials[4].Tint,"Resilient   ·   Shorter exhaustion",
            $"Fire a dart with the pipe from {CoastKit.ShotMin}–{CoastKit.ShotMax} m. Press T.",
            $"Keep watch within {(int)CoastKit.WatchDistance} m for {CoastKit.WatchSeconds} seconds.",
            "Press E to offer a Sunbloom before it wakes.");
        Separator(579);
        bool recent=Time.GetTicksMsec()<lastCraftUntil && !string.IsNullOrWhiteSpace(Game.Notice);
        TextRow(recent?Game.Notice:"Gather with E. A flint knife lets you cut purple Duskbells.",621,576,
            recent?amber:mint);
        Button(648,595,182,"B   Close satchel",()=>Game.SetPause(false));
    }

    // Draw each outline in canvas coordinates so it stays crisp at any window size.
    private void SupplyGlyph(string key,float x,float y,Color color){
        var p=new Vector2(x,y);
        void L(float x1,float y1,float x2,float y2,float width=1.8f)=>Stroke(p+new Vector2(x1,y1),p+new Vector2(x2,y2),color,width);
        void S(params Vector2[] path){
            for(int i=0;i<path.Length;i++)path[i]+=p;
            DrawPolyline(path,color,1.8f,true);
        }
        switch(key){
            case "bloom":
                for(int i=0;i<7;i++){
                    var d=Vector2.FromAngle(i*Mathf.Tau/7f-.2f);
                    var side=d.Orthogonal()*2.7f;
                    S(d*5,d*10+side,d*14,d*10-side,d*5);
                }
                DrawCircle(p,3.5f,color,true,-1,true);
                break;
            case "wood":
                S(new(-13,9),new(0,-1),new(1,-11),new(5,-13),new(4,-4),new(12,-9),new(14,-5),new(-9,13),new(-13,9));
                L(-9,6,-5,9); L(-3,4,7,-3,1.1f);
                break;
            case "stone":
                S(new(-14,5),new(-8,-7),new(5,-12),new(13,1),new(8,10),new(-6,11),new(-14,5));
                S(new(-14,5),new(-4,0),new(5,-12),new(6,-1),new(8,10),new(-4,0),new(-6,11));
                L(6,-1,13,1);
                break;
            case "reed":
                S(new(-2,14),new(-2,-3),new(-7,-14),new(-8,-5),new(-2,1));
                S(new(2,14),new(2,-5),new(8,-14),new(8,-5),new(2,0));
                L(-12,-6,-3,6); L(11,-5,3,8);
                L(-6,7,6,5,2.3f); L(-6,10,6,8,2.3f);
                break;
            case "poppy":
                S(new(-11,14),new(-12,-2),new(-9,-10),new(-3,-13),new(3,-11),new(5,-6));
                S(new(5,-6),new(0,-3),new(-1,3),new(-4,7),new(1,7),new(4,10),new(8,7),new(13,8),new(10,3),new(10,-3),new(5,-6));
                L(5,9,5,13); L(-11,12,-5,9);
                break;
            case "knife":
                S(new(-12,9),new(-3,0),new(1,4),new(-8,13),new(-12,9));
                S(new(-4,-1),new(12,-14),new(9,-4),new(2,4));
                L(-6,-2,4,6,2.5f); L(-9,6,-5,10); L(-6,3,-2,7);
                break;
            case "pipe":
                S(new(-14,9),new(10,-15),new(15,-10),new(-9,14),new(-14,9));
                L(-10,5,-5,10); L(-7,2,-2,7); L(6,-11,11,-6);
                break;
            case "dart":
                L(-13,13,9,-9,2.3f);
                S(new(5,-7),new(14,-14),new(9,-4),new(5,-7));
                S(new(-3,3),new(-4,-3),new(-10,3),new(-10,10),new(-3,10),new(3,4),new(-3,3));
                break;
        }
    }
}
