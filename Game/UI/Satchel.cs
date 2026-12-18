using Godot;

public partial class FieldGuide
{
    public bool SatchelOpen {get; private set;}
    private enum SatchelPage { Craft, Cargo, Notes }
    private SatchelPage satchelPage;
    private ulong actionUntil;
    private string selectedItem;
    private static readonly (string Key,Color Tint)[] materials={
        ("bloom",new("ffd176")), ("wood",new("e5ad7c")), ("stone",new("c9d2d3")),
        ("reed",new("94c8ef")), ("poppy",new("d3a7ed")), ("timber",new("e5ad7c"))
    };
    private static readonly string[] crafts={"knife","pipe","dart","harness","saddle","axe"};

    public void OpenSatchel(bool cargo=false){
        Page(false);
        SatchelOpen=true;
        // Keep transfers anchored to one animal while others move nearby in co-op.
        Game.SelectCargo();
        selectedItem="timber";
        ChoosePage(cargo?SatchelPage.Cargo:SatchelPage.Craft);
    }
    private void ChoosePage(SatchelPage page){
        satchelPage=page;
        actionUntil=0;
        targets.Clear();
        QueueRedraw();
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
        if(!SatchelOpen || Missing(index)!=null)return;
        Game.Craft(crafts[index]);
        actionUntil=Time.GetTicksMsec()+3000;
    }
    private void Label(string s,Font font,int size,float x,float y,Color c)=>Ink(s,font,size,Left+x,Top+y,c,false,false);
    private void RightLabel(string s,Font font,int size,float x,float y,Color c)=>Label(s,font,size,x-Width(s,font,size),y,c);
    private void VLine(float x,float y1,float y2)=>Stroke(new(Left+x,Top+y1),new(Left+x,Top+y2),rule,1);
    private void WeightBar(float x,float y,float length,int load,int limit){
        DrawRect(new Rect2(Left+x,Top+y,length,5),rule);
        if(load>0 && limit>0)DrawRect(new Rect2(Left+x,Top+y,length*Mathf.Min(1f,(float)load/limit),5),
            load>limit?new Color("ffa688"):mint);
    }
    private void SatchelPanel(){
        // Sub-navigation leaves the session tabs reachable from every page.
        void Tab(float x,float width,string text,SatchelPage page){
            Rect2 r=new(Left+x,Top+112,width,42);
            bool hover=r.HasPoint(GetLocalMousePosition());
            bool current=satchelPage==page;
            targets.Add((r,()=>ChoosePage(page)));
            Ink(text,bold,17,r.GetCenter().X,Top+140,current?amber:hover?parchment:muted,true,false);
            Stroke(new(Left+x,Top+154),new(Left+x+width,Top+154),current?amber:hover?muted:rule,current?3:1);
        }
        Tab(34,105,"Craft",SatchelPage.Craft);
        Tab(139,141,"X   Cargo",SatchelPage.Cargo);
        Tab(280,142,"Field notes",SatchelPage.Notes);
        int weight=Game.BagWeight;
        bool heavy=weight>Cargo.Limit;
        Label(heavy?"Overloaded":"My satchel",bold,15,493,137,heavy?new Color("ffa688"):parchment);
        string mass=Cargo.Kg(weight)+" / "+Cargo.Kg(Cargo.Limit);
        RightLabel(mass,bold,15,830,137,heavy?new Color("ffa688"):mint);
        WeightBar(493,149,337,weight,Cargo.Limit);

        string hint;
        if(satchelPage==SatchelPage.Cargo)hint=CargoPanel();
        else if(satchelPage==SatchelPage.Notes){
            FieldNotes();
            hint="Face your tame and press F to follow or wait.";
        }else{
            CraftPanel();
            hint="Gather with E. A flint knife lets you cut purple Duskbells.";
        }
        Separator(579);
        bool recent=Time.GetTicksMsec()<actionUntil && !string.IsNullOrWhiteSpace(Game.Notice);
        string message=recent?Game.Notice:hint;
        int size=17;
        while(size>13 && Width(message,body,size)>590)size--;
        TextRow(message,621,590,recent?amber:mint,34,size);
        Button(648,595,182,"B   Close satchel",()=>Game.SetPause(false));
    }
    private void CraftPanel(){
        Label("My supplies",title,22,34,196,parchment);
        Label("Craft by hand",title,22,296,196,parchment);
        RightLabel("Recipes shared with the group",body,15,830,195,muted);
        VLine(265,178,553);
        for(int i=0;i<materials.Length;i++){
            var (key,tint)=materials[i];
            float y=237+i*58;
            int count=Game.Have(key);
            SupplyGlyph(key,Left+51,Top+y,tint);
            Label(CoastKit.Materials[key].Label,body,18,81,y+6,count>0?parchment:muted);
            RightLabel(count.ToString(),bold,17,240,y+6,count>0?mint:muted);
        }
        for(int i=0;i<crafts.Length;i++){
            int index=i;
            var item=CoastKit.Plans[crafts[i]];
            float y=237+i*58;
            bool known=Game.Known(item.Product);
            string issue=Missing(index);
            SupplyGlyph(item.Product,Left+315,Top+y,known?amber:muted);
            string label=item.Label+(item.Product=="dart"?"   × "+Game.Have("dart"):"");
            Label(label,bold,18,352,y-2,known?parchment:muted);
            float x=352;
            foreach(var (key,amount) in item.Cost){
                if(x>352){
                    Label("+",body,15,x+8,y+18,muted);
                    x+=25;
                }
                string cost=amount+" "+CoastKit.Materials[key].Label;
                Label(cost,body,15,x,y+18,Game.Have(key)>=amount?mint:muted);
                x+=Width(cost,body,15);
            }
            Button(685,y-23,145,issue??(index+1)+"   Craft",()=>Make(index),issue==null,issue==null);
            if(i<crafts.Length-1)Stroke(new(Left+296,Top+y+29),new(Left+830,Top+y+29),rule,1);
        }
    }
    private void FieldNotes(){
        Label("Taming a Parasaur",title,23,34,198,parchment);
        RightLabel("Approach slowly and watch the crest.",body,16,830,198,muted);
        VLine(429,219,337);
        void Route(float x,string key,Color tint,string heading,string a,string b,string c){
            SupplyGlyph(key,Left+x+13,Top+231,tint);
            Label(heading,bold,18,x+39,237,tint);
            Label(a,body,17,x,272,parchment);
            Label(b,body,17,x,301,parchment);
            Label(c,body,17,x,330,parchment);
        }
        Route(34,"bloom",materials[0].Tint,"Contented   ·   Faster recovery at rest",
            "Face a grazing animal from 4–6 m away.",
            "Press E to offer a Sunbloom. Stand still.",
            "Step back between offers. It takes three.");
        Route(454,"dart",materials[4].Tint,"Resilient   ·   Shorter exhaustion",
            $"Aim the pipe from {CoastKit.ShotMin}–{CoastKit.ShotMax} m away. Press T.",
            $"Keep watch within {(int)CoastKit.WatchDistance} m for {CoastKit.WatchSeconds} seconds.",
            "Press E to offer a Sunbloom before it wakes.");
        Separator(359);
        Label("The timber run",title,23,34,398,parchment);
        RightLabel("Four windfalls   ·   24 timber",body,16,830,398,muted);
        void Step(int n,string key,string text){
            float y=434+36*n;
            SupplyGlyph(key,Left+50,Top+y,amber);
            Label(text,body,17,85,y+6,parchment);
        }
        Step(0,"harness","Press X beside a tame. Fit a harness for hauling or a saddle to ride with E.");
        Step(1,"axe","Craft an axe. Follow the trail north past the herd. Harvest fallen trunks with E.");
        Step(2,"timber","Open Cargo, select Timber and load the pack. Lead your tame through the wide gate.");
        Step(3,"saddle","Bring the pack beside the camp stockpile. Press X to unload the timber for building.");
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
            case "timber":
                foreach(var d in new Vector2[]{new(0,-6),new(-6,5),new(6,5)}){
                    DrawArc(p+d,5.4f,0,Mathf.Tau,18,color,1.8f,true);
                    DrawCircle(p+d,1.5f,color);
                }
                break;
            case "harness":
                S(new(-13,-6),new(-7,-11),new(7,-11),new(13,-6),new(13,10),new(3,10),new(3,-4),new(-3,-4),new(-3,10),new(-13,10),new(-13,-6));
                L(-13,-4,-3,-4);L(3,-4,13,-4);L(-13,1,-3,1);L(3,1,13,1);
                L(-8,0,-8,4,2.2f);L(8,0,8,4,2.2f);
                break;
            case "saddle":
                S(new(-14,-9),new(-9,-11),new(-5,-6),new(5,-6),new(9,-12),new(13,-11),new(10,-1),new(3,2),new(-9,2),new(-14,-9));
                L(-9,2,-12,7);L(10,-1,12,6);L(-12,7,-4,7);L(4,6,12,6);
                S(new(0,2),new(0,7),new(4,12),new(-4,12),new(0,7));
                break;
            case "axe":
                S(new(-13,11),new(6,-12),new(9,-10),new(-10,13),new(-13,11));
                S(new(-4,-6),new(1,-11),new(9,-5),new(14,-4),new(10,4),new(3,6),new(3,0),new(-4,-6));
                L(5,-6,0,-1);L(8,-5,3,0);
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
