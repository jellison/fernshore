using System.Linq;
using Godot;

public partial class FieldGuide {
    void DrawObservation(){
        float top=Game.Wilderness?27:114;
        float baseline=top+(Game.Wilderness?30:27);
        Box(29,top,329,Game.Wilderness?45:42,Shade(.79f));
        string load=Cargo.Kg(Game.BagWeight)+" / "+Cargo.Kg(Cargo.Limit);
        Ink("Tab",bold,16,43,baseline,amber,false,false);
        Ink(load,bold,16,81,baseline,Game.BagWeight>Cargo.Limit?new Color("ffa688"):parchment,false,false);
        if(!Game.Wilderness && Game.Survival && Game.NearestChestPosition!=null && Game.TameCount>0){
            Ink("N",bold,16,237,baseline,amber,false,false);
            Ink(Game.TrackingCamp?"Trail":"Camp",body,16,258,baseline,parchment,false,false);
        }else{
            if(Game.Wilderness)Stroke(new(226,top+11),new(226,top+34),rule,1);
            Ink("C",bold,16,243,baseline,amber,false,false);
            Ink("Crafting",body,16,263,baseline,parchment,false,false);
        }
        if(Game.Mounted)return;
        var a=Game.Inspected;if(a==null)return;
        float x=Size.X-332, y=(Online||Disconnected)?121:82;
        bool tame=a.Trait!=null, sleeping=a.Mood=="resting";
        string motion=a.Mood switch {
            "alert"=>"Alert","flee"=>"Fleeing","approach"=>"Approaching","roam"=>"Walking",
            "resting"=>"Sleeping","wait"=>"Waiting","follow"=>"Following",_=>"Grazing"
        };
        if(a.Rider!=null)motion="Ridden";
        else if(tame && a.Leader!=null)motion=Game.FollowProblem(a.Id)!=null?"Blocked":
            a.Leader==Game.PlayerId?"Following you":"With a friend";
        float hp=100;
        if(Game.Danger!=null && Game.Danger.Wounds.TryGetValue(a.Id,out var wound)){
            hp=wound.Hp;
            motion=wound.Stage switch {"critical"=>"Critical","stable"=>"Stabilized","wounded"=>"Wounded",_=>motion};
        }
        var accent=hp<=35?dangerRed:tame && motion!="Blocked"?mint:amber;
        Box(x,y,303,tame?190:Game.Wilderness?122:139,Shade(.86f),7);
        void Text(string s,Font f,int sz,float dx,float dy,Color c)=>Ink(s,f,sz,x+dx,y+dy,c,false,false);
        float distance=Expedition.Flat(a.Pos.Vec()).DistanceTo(Expedition.Flat(Game.Walker.Position));
        Text(CoastKit.Names[a.Pattern],title,24,18,34,parchment);
        string range=$"{distance:0.0} m";
        Text(range,bold,17,285-Width(range,bold,17),33,accent);
        Text((tame?a.Trait:"Wild Parasaur")+"   ·   "+motion,body,17,18,61,accent);
        float fill=tame?Mathf.Clamp(hp/100f,0,1):sleeping?a.Guard/CoastKit.WatchSeconds:a.Trust/3f;
        DrawRect(new Rect2(x+18,y+76,267,5),new Color(1,1,1,.22f));
        if(fill>0)DrawRect(new Rect2(x+18,y+76,267*fill,5),accent);
        if(!tame&&!sleeping)for(int i=1;i<3;i++)DrawRect(new Rect2(x+17+i*89,y+75,3,7),night);
        string line=tame?"Level "+(a.Wild.Sum()+a.Bonus.Sum())+"   ·   +"+a.Bonus.Sum()+" bonus levels":
            sleeping?$"Watch   {(int)a.Guard} / {CoastKit.WatchSeconds} s     ·     Wakes in {Mathf.CeilToInt(a.Timer)} s":
            "Trust   "+a.Trust+" / 3     ·     Quality   "+a.Quality+"%";
        Text(line,bold,16,18,108,parchment);
        if(tame){
            Text(a.Trait=="Resilient"?"Shorter exhaustion":"Faster recovery at rest",body,15,18,131,mint);
            Text("HP "+Mathf.CeilToInt(hp)+"  ·  Stamina "+Mathf.RoundToInt(100*a.Energy)+"%  ·  "+a.Quality+"% quality",body,14,18,151,parchment);
            string gear=a.Pack.Gear;
            string label=gear==null?"No gear   ·   F   Fit harness or saddle":(gear=="saddle"?"Saddle":"Harness")+"   ·   "+
                Cargo.Kg(Cargo.Weight(a.Pack.Items))+" / "+Cargo.Kg(Cargo.Capacity(gear,a));
            Text(label,bold,15,18,176,amber);
        }else if(!Game.Wilderness){
            string tip=a.Mood switch {
                "resting"=>"Feed one Sunbloom before it wakes",
                "flee"=>"Keep your distance",
                "alert"=>a.BackOff?"Step back between offers":"Move slowly once it settles",
                "approach"=>"Hold still while it comes closer",
                _=>a.Trust==0?"Walk quietly near the herd":"Step back between offers"
            };
            Text(tip,body,14,18,129,muted);
        }
    }
}
