using Godot;
public partial class FieldGuide {
    private void Label(string s,Font font,int size,float x,float y,Color c)=>Ink(s,font,size,Left+x,Top+y,c,false,false);
    private void RightLabel(string s,Font font,int size,float x,float y,Color c)=>Label(s,font,size,x-Width(s,font,size),y,c);
    private void VLine(float x,float y1,float y2)=>Stroke(new(Left+x,Top+y1),new(Left+x,Top+y2),rule,1);
    private void FieldNotes(){
        if(Game.Survival){SurvivalNotes();return;}
        Label("Taming a Parasaur",title,23,34,155,parchment);
        RightLabel("Approach slowly and watch the crest.",body,16,830,155,muted);
        VLine(429,176,294);
        void Route(float x,string key,Color tint,string heading,string a,string b,string c){
            DrawItem(key,new(Left+x+13,Top+188),34);
            Label(heading,bold,18,x+39,194,tint);
            Label(a,body,17,x,229,parchment);
            Label(b,body,17,x,258,parchment);
            Label(c,body,17,x,287,parchment);
        }
        Route(34,"bloom",amber,"Contented   ·   Faster recovery at rest",
            "Face a grazing animal from 4–6 m away.",
            "Press E to offer a Sunbloom. Stand still.",
            "Step back between offers. It takes three.");
        Route(454,"dart",new Color("d3a7ed"),"Resilient   ·   Shorter exhaustion",
            "Drag the reed pipe to slot 7. Close with Tab.",
            $"Press 7. Aim from {CoastKit.ShotMin}–{CoastKit.ShotMax} m and left-click.",
            $"Guard within {(int)CoastKit.WatchDistance} m for {CoastKit.WatchSeconds} s. Feed with E.");
        Separator(316);
        Label("The timber run",title,23,34,355,parchment);
        RightLabel("Four windfalls   ·   24 timber",body,16,830,355,muted);
        void Step(int n,string key,string text){
            float y=391+36*n;
            DrawItem(key,new(Left+50,Top+y),32);
            Label(text,body,17,85,y+6,parchment);
        }
        Step(0,"harness","Face a tame and press F. Fit a harness for hauling or a saddle to ride with E.");
        Step(1,"axe","Craft an axe with C. Follow the trail north past the herd. Harvest fallen trunks with E.");
        Step(2,"timber","Load timber with T. Close with Tab. J leads one tame. Shift + J calls or stops the group.");
        Step(3,"saddle","Press F by the camp stockpile to unload. Tab opens your own inventory.");
        Label("In inventory, X drops a stack. Shift + X drops one item. Use E to pick it back up.",body,16,34,541,muted);
    }
    private void DepartureKit(){
        if(Game.Wilderness){
            Label("Bag",bold,17,252,606,parchment);
            Label(Cargo.Kg(Game.BagWeight)+" / "+Cargo.Kg(Cargo.Limit),body,16,302,606,muted);
            RightLabel("X   Drop stack     ·     Shift + X   Drop one",body,16,830,606,muted);
            return;
        }
        Label("In your bag",bold,17,252,606,parchment);
        void Needed(int x,string key,string name){
            bool ready=Game.Have(key)>0;
            DrawItem(key,new(Left+x,Top+600),30);
            Label(name,body,16,x+20,606,ready?mint:amber);
            if(!ready)Ink("×",bold,20,Left+x+64,Top+607,amber,false,false);
            else{
                Stroke(new(Left+x+65,Top+600),new(Left+x+69,Top+604),mint,2);
                Stroke(new(Left+x+69,Top+604),new(Left+x+76,Top+595),mint,2);
            }
        }
        Needed(383,"axe","Axe");Needed(489,"reed","Fiber");
        DrawItem("bloom",new(Left+593,Top+600),30);
        bool flower=Game.Have("bloom")>0;
        Label(flower?"Sunbloom  ✓":"Sunbloom  ×",body,16,614,606,flower?mint:amber);
        bool aid=flower && Game.Have("reed")>0;
        RightLabel(aid?"Aid ready":"Need "+(flower?"Fiber":Game.Have("reed")>0?"flower":"both"),bold,15,830,606,aid?mint:amber);
    }
    private void SurvivalNotes(){
        void Heading(float y,string text,string hint){
            Label(text,title,22,34,y,parchment);
            RightLabel(hint,body,16,830,y,muted);
        }
        void Step(float y,string item,string text){
            DrawItem(item,new(Left+48,Top+y-6),29);
            Label(text,body,16,76,y,parchment);
        }
        if(Game.Wilderness){
            Heading(140,"Gathering and building","E   Gather     ·     C   Crafting     ·     Q   Put away");
            Step(172,"axe","Gather flint and driftwood for tools. In Tab, drag a tool to any slot. Press its number to equip.");
            Step(201,"hoe","Hold left click and drag the hoe to level ground. A flint axe cuts fallen logs for timber.");
            Step(230,"hammer",$"Right-click with the hammer to build or salvage. Use timber in your bag or chests within {Game.StorageReach} m.");
        }else{
            Heading(140,"A place to settle","Choose dry ground with room to turn a mount.");
            Step(172,"axe","Gather flint and driftwood with E. Press C and double-click the flint axe.");
            Step(201,"hammer","Use an axe to cut fallen logs. Equip a hammer and right-click to build. A hoe levels land.");
            Step(230,"wood","A chest costs 4 timber. Press F to open and T to store. Build a shelter for 8 or design your own.");
        }
        Separator(248);

        if(Game.Wilderness)Heading(281,"Parasaur traits","Alt   Walk quietly");
        else Heading(281,"The meadow herd","Look north of the landing. Hold Alt to walk quietly.");
        VLine(429,296,420);
        void Route(float x,string key,Color accent,string heading,string a,string b,string c,string d){
            DrawItem(key,new(Left+x+12,Top+308),31);
            Label(heading,bold,17,x+36,314,accent);
            Label(a,body,16,x,343,parchment);
            Label(b,body,16,x,367,parchment);
            Label(c,body,16,x,391,parchment);
            Label(d,body,16,x,415,parchment);
        }
        Route(34,"bloom",amber,"Contented   ·   Faster recovery at rest",
            "Face a grazing Parasaur from 4–6 m away.",
            "Press E to offer a Sunbloom. Stay still.",
            "Step back after each bite. Offer three in all.",
            "To switch methods, press G to end feeding.");
        Route(454,"dart",new Color("d3a7ed"),"Resilient   ·   Shorter exhaustion",
            "Craft a knife, reed pipe and sleep dart.",
            "Tab   Slot the pipe. Close and press its key.",
            $"Left-click at {CoastKit.ShotMin}–{CoastKit.ShotMax} m. Guard within 4 m for {CoastKit.WatchSeconds} s.",
            "Press E to feed a Sunbloom before it wakes.");
        Separator(434);

        if(Game.Wilderness)Heading(466,"Riding and cargo","F   Pack     ·     T   Transfer timber");
        else Heading(466,"Ride or haul",$"Best delivery   ·   {Game.Stock.LargestHaul} timber     /     Goal   ·   {Cargo.Haul} in a harness");
        var saddle=Game.PlanFor("saddle").Cost;
        Step(495,"harness","F   Fit gear. E   Ride with a saddle. J   Lead one tame. Shift + J   Call or stop the group.");
        Step(521,"saddle",$"A harness takes {Game.PlanFor("harness").Cost["reed"]} fiber. A saddle needs a knife, {saddle["wood"]} driftwood, {saddle["reed"]} fiber and {saddle["timber"]} timber.");
        Step(547,"timber",Game.Wilderness?
            $"Face a tame. T loads your timber into its pack or unloads the pack within {Game.StorageReach} m of a chest.":
            $"Face a tame. T loads timber or unloads within {Game.StorageReach} m of a chest. N points home. Z draws danger away.");
    }
}
