using Godot;
public partial class FieldGuide {
    private void Label(string s,Font font,int size,float x,float y,Color c)=>Ink(s,font,size,Left+x,Top+y,c,false,false);
    private void RightLabel(string s,Font font,int size,float x,float y,Color c)=>Label(s,font,size,x-Width(s,font,size),y,c);
    private void VLine(float x,float y1,float y2)=>Stroke(new(Left+x,Top+y1),new(Left+x,Top+y2),rule,1);
    private void FieldNotes(){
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
        Step(2,"timber","Use T over timber to load the pack. Close with Tab, then use Q to lead your tame.");
        Step(3,"saddle","Press F by the camp stockpile to unload. Tab opens your own inventory.");
        Label("In inventory, X drops a stack. Shift + X drops one item. Use E to pick it back up.",body,16,34,541,muted);
    }
}
