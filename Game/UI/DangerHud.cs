using Godot;
using System;

public partial class Expedition {
    internal float WhistleCooldown=>Math.Max(0,(float)((me?.NextCall??0)-Seconds));
    // One panel describes one hunter. Anything after this player comes first,
    // then whichever visible or active hunter is closest.
    internal HunterState Threat {
        get{
            if(Danger==null)return null;
            Stalker best=null;
            float score=float.PositiveInfinity;
            foreach(var s in hunters){
                float range=s.Pos.DistanceTo(Flat(Walker.Position))-(s.State.Target==PlayerId?100:0);
                if(range>=score || !ShowsHunter(s))continue;
                best=s;score=range;
            }
            return best?.State;
        }
    }
    bool ShowsHunter(Stalker s){
        float range=Flat(s.State.Pos.Vec()-Walker.Position).Length();
        return s.State.Mode=="patrol"?range<19 && HunterVisible(s):range<35;
    }
    // A roaming hunter has no map marker. The player must actually see it.
    bool HunterVisible(Stalker s){
        if(Camera==null)return false;
        var chest=s.State.Pos.Vec()+Vector3.Up*1.22f;
        if(!Camera.IsPositionInFrustum(chest))return false;
        using var ray=PhysicsRayQueryParameters3D.Create(Camera.GlobalPosition,chest,7);
        return GetWorld3D().DirectSpaceState.IntersectRay(ray).Count==0;
    }
    internal HunterState HunterBeside(string id)=>HunterNear(id)?.State;
}

public partial class FieldGuide {
    static readonly Color dangerRed=new("ff9979"),blood=new("ff7d61"),dangerBg=new("391f1dec");
    float RangeTo(Vector3 at)=>Expedition.Flat(at-Game.Walker.Position).Length();
    string DistanceText(Vector3 at)=>Mathf.RoundToInt(RangeTo(at))+" m";
    static string TimeLeft(double seconds){
        var left=Math.Max(0,(int)Math.Ceiling(seconds));
        return $"{left/60}:{left%60:00}";
    }
    // Orient locators to the live camera, including the mounted rear view.
    void Pointer(Vector2 center,Vector3 world,Color tint){
        var d=Expedition.Flat(world-Game.Walker.Position);
        var forward=Expedition.Flat(-Game.Camera.GlobalBasis.Z);
        Vector2 dir=Vector2.Up.Rotated(forward.AngleTo(d)),across=new(-dir.Y,dir.X);
        for(int i=0;i<4;i++){
            float start=i*Mathf.Pi*.5f;
            DrawArc(center,15,start+.17f,start+1.40f,10,new Color(tint,.65f),1.5f,true);
        }
        DrawColoredPolygon(new[]{center+dir*11,center-dir*7+across*7,center-dir*3,center-dir*7-across*7},tint);
        DrawColoredPolygon(new[]{center+dir*11,center-dir*3,center-dir*7-across*7},tint.Darkened(.25f));
    }
    // Resolved once per redraw. Sight lines cost a ray each.
    HunterState threat;
    bool FindThreat()=>(threat=Game.Threat)!=null;
    bool Searching=>threat is {Mode:"chase" or "warning",Lost:>.1f};
    bool CanStep=>!Game.Mounted&&Game.DodgeCooldown<=0&&Game.Stamina>=.18f;
    string WhistleHint(HunterState h){
        if(h.Mode is "windup" or "lunge")return "Keep clear of the lunge";
        if(Game.Walker.Position.DistanceTo(h.Pos.Vec())>24)return "Get within 24 m to whistle";
        if(Game.WhistleCooldown>0)return $"Whistle ready in {Mathf.CeilToInt(Game.WhistleCooldown)} s";
        return "Z   Whistle to draw it away";
    }
    string ThreatTip(){
        var h=threat;
        if(Searching)return "Stay out of sight";
        if(Game.Mounted)return "Turn away and ride clear";
        if(h.Mode=="patrol")return "Keep your distance";
        if(h.Mode=="distracted")return "Use the opening to get clear";
        if(h.Target==Game.PlayerId)return CanStep?"Ctrl   Dodge across the lunge":"Move out of its path";
        return WhistleHint(h);
    }
    void DrawThreat(){
        var h=threat;
        string prey=h.Target==null?null:h.Target==Game.PlayerId?"you":Game.AnimalName(h.Target)??"a friend";
        bool struck=h.Mode is "windup" or "lunge";
        bool hostile=struck || h.Mode is "warning" or "chase";
        string now=h.Mode switch {
            "warning" or "chase" when Searching=>prey==null?"Searching":"Searching for "+prey,
            "warning"=>prey==null?"Calling":"Watching "+prey,
            "chase"=>prey==null?"Closing in":"Chasing "+prey,
            "windup"=>Game.Mounted?"Veer away!":h.Target!=Game.PlayerId?
                (prey==null?"Preparing to strike":"Aiming at "+prey):
                SatchelOpen?"Tab   Close inventory":BuildOpen?"Esc   Close build menu":CanStep?"Ctrl   Dodge sideways!":"Move sideways!",
            "lunge"=>prey==null?"Lunging!":"Lunging at "+prey,
            "recover"=>"Recovering",
            "distracted"=>"Distracted",
            _=>"Roaming"
        };
        var col=struck?blood:hostile?dangerRed:amber;
        var pos=h.Pos.Vec();
        float x=cx-174,y=63;
        Box(x,y,348,66,hostile?dangerBg:Shade(.91f),8);
        // Three scored claw cuts pick out the warning before the windup.
        for(int i=0;i<3;i++){
            var tip=new Vector2(x+31+8*i,y+16+Math.Abs(i-1)*5);
            DrawColoredPolygon(new[]{tip,tip+new Vector2(-7,14),tip+new Vector2(-16,32),tip+new Vector2(-12,14)},col);
        }
        Ink("Utahraptor",title,21,x+57,y+27,parchment,false,false);
        Ink(now,bold,16,x+57,y+50,col,false,false);
        RightText(DistanceText(pos),bold,17,x+282,y+38,parchment);
        Pointer(new(x+313,y+33),pos,col);
        if(h.Mode is "windup" or "warning"){
            var progress=1f-Mathf.Clamp(h.Time/(struck?Expedition.Windup:Expedition.Warning),0,1);
            DrawRect(new Rect2(x+10,y+61,328,3),new Color(col,.23f));
            DrawRect(new Rect2(x+10,y+61,328*progress,3),col);
        }
    }
    void DrawVitals(bool threat){
        var hp=Mathf.Clamp(Game.Health,0,100);
        var col=hp<=34?blood:hp<67?dangerRed:mint;
        float x=Size.X-229,y=Size.Y-112;
        Box(x,y,200,39,Shade(.87f),6);
        // A small heart, with a full-width bar for the player's own health.
        var c=new Vector2(x+22,y+19);
        DrawCircle(c+new Vector2(-3,-2),4,col);DrawCircle(c+new Vector2(3,-2),4,col);
        DrawColoredPolygon(new[]{c+new Vector2(-7,-1),c+new Vector2(7,-1),c+new Vector2(0,7)},col);
        DrawRect(new Rect2(x+41,y+16,101,7),new Color(1,1,1,.22f));
        DrawRect(new Rect2(x+41,y+16,101*hp/100,7),col);
        RightText(Mathf.CeilToInt(hp).ToString(),bold,16,x+185,y+25,col);
        if(Game.Mounted||SatchelOpen||(!threat&&Game.DodgeCooldown<=0))return;
        string prompt=Game.DodgeCooldown>0?$"Dodge   {Game.DodgeCooldown:0.0} s":Game.Stamina<.18f?"Low stamina":"Ctrl   Dodge";
        Box(x-135,y,128,39,Shade(.87f),6);
        Ink(prompt,bold,16,x-71,y+25,CanStep?amber:muted,true,false);
    }
    void DrawTrackers(){
        var d=Game.Danger;
        if(d==null)return;
        float x=SatchelOpen?cx-164.5f:29,y=SatchelOpen?138:Game.Wilderness?80:163;
        // A blocked follower is an exception worth reporting even without
        // a route marker, particularly when the player has several tames.
        if(Game.Wilderness && !SatchelOpen && Game.BlockedId is {} blocked){
            string reason=Game.BlockedAdvice switch {
                "Open the gate"=>"Gate closed",
                "Widen the gate"=>"Gate too narrow",
                "No way round nearby"=>"No way round",
                _=>"Path blocked"
            };
            Box(x,y,329,40,Shade(.85f),6);
            Diamond(x+18,y+20,5,amber);
            Ink(Game.AnimalName(blocked),bold,16,x+34,y+26,parchment,false,false);
            Ink(reason,body,16,x+116,y+26,amber,false,false);
            RightText(DistanceText(Game.AnimalPosition(blocked)),bold,16,x+313,y+26,parchment);
            y+=47;
        }
        // Keep every active deadline visible, even outside simulation range.
        foreach(var (id,wound) in d.Wounds){
            if(wound.Stage=="well" && wound.Hp<100){
                Box(x,y,329,44,Shade(.87f),6);
                var where=Game.AnimalPosition(id);
                Pointer(new(x+26,y+22),where,amber);
                Ink(Game.AnimalName(id)??"Parasaur",bold,16,x+50,y+28,parchment,false,false);
                DrawRect(new Rect2(x+130,y+19,111,6),new Color(1,1,1,.25f));
                DrawRect(new Rect2(x+130,y+19,111*wound.Hp/100,6),wound.Hp<35?blood:amber);
                RightText(Mathf.CeilToInt(wound.Hp)+" HP",bold,15,x+313,y+28,parchment);
                y+=51;
                continue;
            }
            if(wound.Stage is not ("critical" or "stable" or "wounded"))continue;
            bool critical=wound.Stage=="critical";
            var col=critical?dangerRed:mint;
            Vector3 pos=Game.AnimalPosition(id);
            string label=wound.Stage switch {"critical"=>"Bleeding","stable"=>"Stable",_=>"Wounded"};
            bool details=critical&&!SatchelOpen;
            Box(x,y,329,details?68:44,critical?dangerBg:Shade(.85f),6);
            Pointer(new(x+26,y+22),pos,col);
            Ink(Game.AnimalName(id)??"Parasaur",bold,16,x+50,y+28,parchment,false,false);
            Ink(label,body,15,x+127,y+28,col,false,false);
            RightText(DistanceText(pos),body,15,x+251,y+28,parchment);
            RightText(TimeLeft(wound.Until-Game.Seconds),bold,17,x+313,y+28,col);
            if(details && Game.Survival){
                // This row stays visible under an attack warning. Show what is
                // in the bag, without offering an action from across the map.
                void Supply(float left,string item,string label){
                    bool ready=Game.Have(item)>0;
                    DrawItem(item,new(left,y+49),22);
                    Ink(label+(ready?"   1 / 1":"   0 / 1"),body,15,left+18,y+54,ready?mint:dangerRed,false,false);
                }
                Supply(x+27,"reed","Fiber");
                Supply(x+166,"bloom","Sunbloom");
            }else if(details){
                string hint=Game.Mounted?"Dismount to treat the wound":Game.HunterBeside(id) is {} near?
                    (near.Target==Game.PlayerId?"Lead the hunter away":WhistleHint(near)):
                    Game.Have("reed")<1||Game.Have("bloom")<1?"Need 1 Fiber and 1 Sunbloom":"E   Treat with Fiber and Sunbloom";
                Ink(hint,body,15,x+19,y+54,parchment,false,false);
            }
            y+=details?75:51;
        }
        DeathCache closest=null;
        int markers=0;
        foreach(var cache in d.Caches){
            if(cache.Loose)continue;
            markers++;
            if(closest==null||RangeTo(cache.Pos.Vec())<RangeTo(closest.Pos.Vec()))closest=cache;
        }
        if(closest==null)return;
        if(Game.Survival)closest=Game.OwnGear()??closest;
        string name=closest.Owner==Game.PlayerId?"Your gear":
            Game.AnimalName(closest.Owner) is string animal?animal+"’s pack":"Gear cache";
        if(markers>1)name+="   +"+(markers-1);
        Box(x,y,329,44,Shade(.87f),6);
        Pointer(new(x+26,y+22),closest.Pos.Vec(),amber);
        Ink(name,bold,16,x+50,y+28,parchment,false,false);
        RightText(DistanceText(closest.Pos.Vec()),bold,16,x+313,y+28,amber);
    }
    bool DrawAid(){
        if(Game.Danger==null)return false;
        foreach(var a in Game.Danger.Aid){
            if(a.Player!=Game.PlayerId)continue;
            float remain=Mathf.Clamp((float)(a.Until-Game.Seconds),0,2);
            float y=cy+44;
            Box(cx-139,y,278,55,Shade(.9f),7);
            Ink("Treating "+Game.AnimalName(a.Animal),bold,17,cx,y+24,mint,true,false);
            DrawRect(new Rect2(cx-117,y+35,234,5),new Color(1,1,1,.28f));
            DrawRect(new Rect2(cx-117,y+35,234*(1-remain/2),5),mint);
            return true;
        }
        return false;
    }
}
