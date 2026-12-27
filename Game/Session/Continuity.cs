using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Runtime.InteropServices;
using Godot;

public partial class Expedition
{
    public string WorldId {get;private set;}
    public string PlayerId {get;private set;}
    public string DinoId {get;private set;}
    public string SaveStatus {get;private set;}="New coast";
    public int PlayerCount => players.Count;
    public bool Dedicated {get;private set;}
    public string SeatId {get;private set;}
    public string LeaderId {get;private set;}
    public long Revision {get;private set;}
    public double Seconds {get;private set;}
    WorldStore store;
    string profile=RecordFormat.Id();
    bool loopback,saveBlocked,starterFixture;
    int port=27417;
    double autosave;
    long localSeq;
    volatile bool quitSignal;
    string stopPath;
    PosixSignalRegistration interrupt,terminate;
    readonly Dictionary<string,UserPose> sleeping=new();
    readonly Dictionary<string,List<Receipt>> history=new();

    // The installation identity never enters a shared world file. A moved world
    // can identify a returning player without importing another world's items.
    string UserKey(string localID)=>Convert.ToHexString(SHA256.HashData(
        Encoding.UTF8.GetBytes(WorldId+localID)),0,16).ToLowerInvariant();
    void StartSession(string[] args) {
        string Option(string k)=>args.FirstOrDefault(a=>a.StartsWith(k+"=",StringComparison.Ordinal))?[(k.Length+1)..];
        Dedicated=args.Contains("--dedicated") && !IsTesting;
        loopback=args.Contains("--loopback");
        if(Option("--stop-file") is string stop && Path.IsPathFullyQualified(stop))stopPath=stop;
        if(int.TryParse(Option("--port"),out int configured) && configured>0 && configured<=65535)port=configured;
        int seed=417;
        bool custom=int.TryParse(Option("--seed"),out int chosen);
        if(custom)seed=chosen;
        if(!IsTesting) {
            try {
                string path=Option("--save-dir")??ProjectSettings.GlobalizePath(Dedicated?"user://server":"user://coasts");
                store=new WorldStore(Path.GetFullPath(path));
                profile=store.Profile;
            } catch(Exception ex) { SaveError(ex,true); }
        }
        // Isolated regression scenarios exercise the original gate and mounted actor.
        starterFixture=loopback && Option("--save-dir")!=null && DisplayServer.GetName()=="headless" &&
            args.Contains("--starter-fixture") && (Dedicated||args.Contains("--host")||Option("--probe")!=null);
        bool survival=!IsTesting&&!starterFixture;
        if(!custom && store!=null)seed=survival?store.LastSurvivalSeed:store.LastSeed;
        string world=Option("--world");
        string newName=Option("--new-world")?.Trim();
        bool direct=Dedicated || IsTesting || custom || world!=null || newName!=null ||
            args.Contains("--host") || args.Contains("--survival") ||
            Option("--join")!=null || loopback && Option("--probe")!=null;
        if(!direct){
            TitleScreen();
            if(loopback && Option("--save-dir")!=null && args.Contains("--menu-test"))MenuTest();
            return;
        }
        if(!IsTesting && (world!=null || newName!=null)){
            AtTitle=true;
            string problem;
            if(world!=null){
                try{
                    var data=store?.ReadNamed(world);
                    problem=data==null?"World not found":EnterSession(data);
                }catch(Exception e){SaveError(e);problem=SaveStatus;}
            }else problem=NewSession(newName,custom?seed:RollSeed());
            if(problem!=null){
                GD.PrintErr(problem);
                if(Dedicated)RequestExit(2);else TitleScreen(problem);
                return;
            }
        }else OpenWorld(seed,survival);
        if(IsTesting)return;
        if(Dedicated && saveBlocked){ RequestExit(2);return; }
        if(!saveBlocked && SaveStatus=="New coast" && !SaveWorld() && Dedicated){ RequestExit(2);return; }
        if(Dedicated||args.Contains("--host")) {
            if(!OperatingSystem.IsWindows()){
                interrupt=PosixSignalRegistration.Create(PosixSignal.SIGINT,c=>{c.Cancel=true;quitSignal=true;});
                terminate=PosixSignalRegistration.Create(PosixSignal.SIGTERM,c=>{c.Cancel=true;quitSignal=true;});
            }
            StartHosting();
            if(!Hosting&&Dedicated) RequestExit(3);
        } else if(Option("--join") is string target)JoinHost(target);
        if(Option("--probe") is string probe && loopback && Option("--save-dir")!=null){
            if(probe.StartsWith("survival-"))SurvivalProbe(probe);else if(probe.StartsWith("risk-"))ExpeditionProbe(probe);else if(probe.StartsWith("field-"))ProbeField(probe);else if(probe.StartsWith("summit-"))ProbeSummit(probe);else ProbeSession(probe);
        }
    }
    void SaveError(Exception ex,bool protect=false) {
        saveBlocked|=protect;
        SaveStatus=ex is RetiredWorldException?RetiredWorldException.Reason:
            ex is InvalidDataException?"Save unreadable. Original preserved.":
            ex is UnauthorizedAccessException?"Save folder is not writable.":
            protect?"Save unavailable. Check other running sessions.":"Could not access this save.";
        GD.PrintErr(ex is RetiredWorldException?SaveStatus:SaveStatus+" "+ex.Message);
        Tell(SaveStatus,6);
    }
    void ResetMembers(){
        WorldId=RecordFormat.Id(); DinoId=Survival?null:RecordFormat.Id(); PlayerId=UserKey(profile);
        brackenPack=Survival?null:new PackData { Gear="saddle" };ClearCargo();
        recipeChests.Clear();recipeCamp=null;
        LeaderId=SeatId=null; Revision=localSeq=0;Seconds=autosave=0;
        sleeping.Clear();history.Clear();players.Clear();peerUsers.Clear();
        me=new Member(PlayerId,Walker,traveler);
        if(!Dedicated)players[PlayerId]=me;
        else { Walker.CollisionLayer=0;Walker.CollisionMask=0; }
    }
    void OpenWorld(int seed,bool survival) {
        DiskWorld source=null;
        try { source=store?.Read(seed,survival); }catch(Exception ex){ SaveError(ex,true); }
        Rebuild(seed,survival);
        if(source!=null) {
            LoadDisk(source);
            SaveStatus="Restored coast "+Seed;
        } else if(saveBlocked)Tell(SaveStatus,7);
    }
    void RestoreLand(CoastState state){
        if(state.WorldName!=WorldName || state.Camp.Survival!=Survival || !RecordFormat.Valid(state))throw new InvalidDataException("Invalid world snapshot");
        WorldId=state.World;DinoId=state.Frame.Dino?.Id;Revision=state.Revision;
        Land.RestoreEdits(state.Terrain);
        if(!Dedicated&&!Survival)island.GetNode<Node3D>("TimberStore").Position=Surface(Camp.Depot);
        Land.AlignFlora(Trees);
        RestoreCamp(state.Camp);
        if(!Survival){
            var d=state.Frame.Dino;
            brackenPack=d.Pack??new PackData {Gear="saddle"};
            Dino.Position=d.Pos.Vec();Dino.Rotation=new(0,d.Angle,0);
            Dino.Velocity=Vector3.Zero;
        }
        ClearPopulation();
        RestorePopulation(state.Regions);
        RestoreMeadow(state);
        RestoreDanger(state.Frame.Danger);
        previousFoot=Survival?default:Flat(Dino.Position);
        Finished=state.Frame.Finished;Seconds=state.Frame.Seconds;
    }
    void RestoreCamp(CampData camp){
        Stock.Restore(camp);
        Starter=Survival?null:Stock.Parts.FirstOrDefault(s=>s.Site.Xz==new Vector2(-2,-3)&&s.Site.IsGate);
        Focus=null;Valid=false;
    }
    void LoadDisk(DiskWorld source){
        var state=source.State;
        AwaitLands(state.Frame,UserKey(profile));
        RestoreLand(state);
        PlayerId=UserKey(profile);players.Clear();
        me=new Member(PlayerId,Walker,traveler);
        foreach(var user in state.Frame.Users)sleeping[user.Id]=user;
        foreach(var r in source.History)Remember(r);
        if(!Dedicated){
            players[PlayerId]=me;
            if(sleeping.Remove(PlayerId,out var prior)){
                me.Apply(prior);
                yaw=prior.Angle;pitch=prior.Pitch;
                SeatId=state.Frame.Dino?.Rider==PlayerId?PlayerId:null;
                LeaderId=state.Frame.Dino?.Leader==PlayerId?PlayerId:null;
                if(!Mounted)EnsureSpace(me);
            } else EnsureSpace(me);
            localSeq=LastSeq(PlayerId);
            me.Angle=yaw;me.Look=pitch;
            Seating();
        }
        if(Land.Continental)StreamWorld(true);
        ReleaseAbsentLeaders();
        SetView(false);UpdateObjective();Hud.QueueRedraw();
        GD.Print($"RESTORE world={WorldId} seed={Seed} rev={Revision} timber={Stock.TimberLeft}");
    }
    SceneFrame CaptureFrame(bool disk=false,Member viewer=null) {
        me.Angle=yaw;me.Look=pitch;
        IEnumerable<UserPose> poses=players.Values.Select(u=>disk && Flying && u==me
            ? u.Pose() with {Pos=new Point(flightSavePoint),Speed=0} : u.Pose());
        if(disk)poses=poses.Concat(sleeping.Values);
        var dino=Survival?null:new AnimalPose(DinoId,new Point(Dino.Position),Dino.Rotation.Y,angleGlide,SeatId,LeaderId,brackenPack);
        return new SceneFrame(dino,poses.ToArray(),Finished,Blocked,Seconds,RecordHerd(viewer),
            Danger.With(RecordHunters(viewer)),disk?null:RouteReport());
    }
    CoastState Snapshot(bool disk=false,Member viewer=null)=>new(RecordFormat.Version,WorldId,Seed,Revision,Stock.Capture(),
        Land.CaptureEdits(),CaptureFrame(disk,viewer),field,WorldName,
        disk&&Land.Continental?regions.Values.ToArray():null,Land.Weights);
    DiskWorld DiskImage()=>new(Snapshot(true),history.Values.SelectMany(l=>l).ToArray(),DateTime.UtcNow);
    bool SaveWorld(bool reset=false){
        if(IsTesting||Training||AtTitle)return true;
        if(store==null||saveBlocked||Connecting||IsGuest)return false;
        autosave=0;
        try {
            if(reset && !Wilderness)store.Reset(DiskImage());else store.Write(DiskImage());
            SaveStatus="Saved at "+DateTime.Now.ToString("HH:mm:ss")+" on this computer";
            return true;
        } catch(Exception ex) {SaveError(ex);return false;}
    }
    public void SaveNow(){
        if(Training){Tell("Practice is temporary   ·   H then P to leave");return;}
        if(IsGuest||Connecting){Tell("The host saves this world");return;}
        if(SaveWorld()) Tell("Game saved");
        else Tell(SaveStatus);
    }
    public void ChangeCoast(int seed,bool reset){
        if(AtTitle||Training||IsGuest||Connecting||Hosting||Dedicated || !SaveWorld())return;
        bool survival=Survival;
        DiskWorld target=null;
        try {
            if(!reset)target=store?.Read(seed,survival);
        } catch(Exception ex){SaveError(ex);return;}
        var previous=DiskImage();
        Rebuild(seed,survival);
        if(target!=null)LoadDisk(target);
        if(!SaveWorld(reset)){
            Rebuild(previous.State);
            LoadDisk(previous);return;
        }
        SetPause(false);Tell((reset?"Restarted ":"Opened ")+"coast "+seed);
    }
    void SaveAndClose() {
        if(Hosting){
            foreach(var peer in peerUsers.Keys.ToArray())Leave(peer);
        }
        if(!IsGuest && !Connecting)SaveWorld();
        link?.Dispose();link=null;
        store?.Dispose();store=null;
        interrupt?.Dispose();terminate?.Dispose();
    }
}
