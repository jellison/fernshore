using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.IO;
using Godot;

public partial class Expedition
{
    public bool IsGuest {get;private set;}
    public bool Connecting {get;private set;}
    public bool Hosting {get;private set;}
    public string LocalAddress {get;private set;}=Lan.LocalAddress();
    public string HostAddress {get;private set;}="";
    public string NetStatus {get;private set;}="";
    Lan link;
    DiskWorld localBackup;
    string endReason;
    readonly Dictionary<int,string> peerUsers=new();
    readonly Dictionary<int,Queue<double>> peerActions=new();
    float frameTime, inputTime;
    SceneFrame latest;
    float interpolation;
    InputState lastInput=new();

    public void StartHosting(){
        if(Flying){NetStatus="Land before starting co-op";return;}
        if(AtTitle||Training||link!=null || !SaveWorld())return;
        try {
            link=new Lan();
            link.Listen(port,loopback?IPAddress.Loopback:IPAddress.Any);
            LocalAddress=loopback?"127.0.0.1":Lan.LocalAddress();
            Hosting=true;
            NetStatus="Hosting on "+LocalAddress+"   ·   TCP "+port;
            Tell("Hosting this world");
            GD.Print($"LISTEN port={port} world={WorldId} dedicated={Dedicated}");
        } catch(Exception e) {
            link?.Dispose();link=null;
            NetStatus="Could not host on TCP "+port+". Check whether it is already in use.";
            Tell(NetStatus);GD.PrintErr(e.Message);
        }
    }
    public void JoinHost(string address){
        if(Flying){NetStatus="Land before starting co-op";return;}
        if(Training||link!=null||Dedicated||!SaveWorld())return;
        localBackup=AtTitle?null:DiskImage();
        visitingFromTitle=AtTitle;
        link=new Lan();
        HostAddress=address;NetStatus="Joining "+address;Connecting=true;endReason=null;
        try{link.Connect(address,port);}
        catch(Exception ex){GD.PrintErr(ex.Message);EndVisit("Could not connect");}
    }
    public void DisconnectSession(){
        if(Hosting){
            Broadcast(new Packet("bye",Note:"Host closed the session"));
            foreach(int peer in peerUsers.Keys.ToArray())Leave(peer);
            link.Dispose();link=null;Hosting=false;
            SaveWorld();
            NetStatus="Hosting stopped";Tell(NetStatus);return;
        }
        if(Connecting||IsGuest)EndVisit(Connecting?"Canceled":"Disconnected");
    }
    void EndVisit(string reason) {
        link?.Dispose();link=null;
        bool restore=IsGuest;
        Connecting=IsGuest=false;latest=null;
        if(restore&&localBackup!=null){
            Rebuild(localBackup.State);
            LoadDisk(localBackup);
        }
        if(visitingFromTitle){
            visitingFromTitle=false;
            TitleScreen(reason);
        }else if(restore)SetPause(true);
        localBackup=null;
        NetStatus=reason;
        endReason=null;
        Tell(NetStatus,4);
    }
    void Send(int peer,Packet p)=>link?.Send(peer,RecordFormat.Encode(p));
    void Broadcast(Packet p){
        if(!Hosting||peerUsers.Count==0)return;
        var data=RecordFormat.Encode(p);
        foreach(int peer in peerUsers.Keys)link.Send(peer,data);
    }
    // Each guest hears about the wildlife around their own character.
    void SendFrames(){
        if(peerUsers.Count==0)return;
        var shared=CaptureFrame(viewer:me);
        foreach(var (peer,id) in peerUsers){
            if(loading.ContainsKey(peer) && link.Behind(peer))continue;
            var viewer=players[id];
            Send(peer,new Packet("frame",Frame:shared with {Herd=RecordHerd(viewer),Danger=Danger.With(RecordHunters(viewer))}));
        }
    }
    void Leave(int peer){
        peerActions.Remove(peer);arriving.RemoveAll(a=>a.Peer==peer);loading.Remove(peer);
        if(!peerUsers.Remove(peer,out var id)||!players.TryGetValue(id,out var person))return;
        if(Riding(person)){
            if(Seat(person,false)!=null){ReleaseSeat(person);EnsureSpace(person);Seating();}
        }
        if(LeaderId==id){LeaderId=null;ResetFollower(DinoId);}
        StopAid(id);
        sleeping[id]=person.Pose() with{Speed=0};
        players.Remove(id);ReleaseAbsentLeaders();
        island.RemoveChild(person.Body);person.Body.QueueFree();
        Tell("A traveler left");GD.Print($"LEFT {id} active={players.Count}");
        if(!shuttingDown)SaveWorld();
    }
    void Reject(int peer,string message){
        Send(peer,new Packet("reject",Note:message));link.Drop(peer);
    }
    void ProcessClient(int peer,Packet p){
        if(!peerUsers.TryGetValue(peer,out var id)){
            if(p.Type!="hello"||p.Seq!=RecordFormat.Version||!RecordFormat.IsId(p.Profile)){
                Reject(peer,"Use the same version of Fernshore");return;
            }
            id=UserKey(p.Profile.ToLowerInvariant());
            if(players.ContainsKey(id)){Reject(peer,"Profile already in this world");return;}
            if(players.Count>=10 || (!sleeping.ContainsKey(id)&&sleeping.Count+players.Count>=256)){
                Reject(peer,"Coast is full");return;
            }
            if(!Arrive(peer,p,sleeping.TryGetValue(id,out var before)?Flat(before.Pos.Vec()):Land.Landing))return;
            var visitor=MakeVisitor(id);
            // Wake the wildlife around the arrival before describing it.
            UpdateWildlife(true);
            peerUsers[peer]=id;peerActions[peer]=new();
            Send(peer,new Packet("welcome",Player:id,Seq:LastSeq(id),State:Snapshot(viewer:visitor)));
            loading[peer]=Time.GetTicksMsec()+LoadTime;
            Tell("A traveler joined");
            GD.Print($"JOINED {id} active={players.Count}");
            return;
        }
        loading.Remove(peer);
        var u=players[id];
        if(p.Type=="input"&&p.Input is {} i) {
            if(!float.IsFinite(i.X)||!float.IsFinite(i.Z)||!float.IsFinite(i.Angle)||!float.IsFinite(i.Pitch)
                ||Math.Abs(i.X)>1.01f||Math.Abs(i.Z)>1.01f||Math.Abs(i.Angle)>1e6f||Math.Abs(i.Pitch)>1.6f)
                throw new InvalidDataException();
            u.Control=i with {Jump=i.Jump||u.Control.Jump};
            u.LastInput=Seconds;
        } else if(p.Type=="act" && p.Action is {} act && !string.IsNullOrWhiteSpace(act.Op) && act.Op.Length<=16){
            var recent=peerActions[peer];
            while(recent.Count!=0&&recent.Peek()<Seconds-1)recent.Dequeue();
            if(recent.Count>=48){Reject(peer,"Too many requests");return;}
            recent.Enqueue(Seconds);
            Send(peer,new Packet("ack",Result:ApplyCommand(u,act)));
        } else link.Drop(peer);
    }
    void ProcessHost(Packet p){
        if(p.Type is "bye" or "reject"){
            endReason=(p.Note?.Length??0) is >0 and <=110?p.Note:"Host ended the session";
            link.Drop(0);return;
        }
        if(Connecting){
            if(p.Type=="wait")return;
            if(p.Type!="welcome"||!RecordFormat.Valid(p.State)||(!p.State.Camp.Survival&&!starterFixture)||!RecordFormat.IsId(p.Player)||
               !p.State.Frame.Users.Any(a=>a.Id==p.Player)||p.Seq<0)throw new InvalidDataException();
            IsGuest=true;Connecting=false;
            Rebuild(p.State);
            AwaitLands(p.State.Frame,p.Player);
            RestoreLand(p.State);
            PlayerId=p.Player;localSeq=p.Seq;
            me=new Member(PlayerId,Walker,traveler);
            players.Clear();players[PlayerId]=me;
            ReceiveFrame(p.State.Frame,true);
            if(Land.Continental)StreamWorld(true);
            lastInput=new();inputTime=.2f;
            SetView(false);UpdateObjective();AtTitle=false;ResumeSession();
            NetStatus="Connected to "+HostAddress;Tell("Joined "+DisplayName);
            GD.Print($"JOIN world={WorldId} player={PlayerId} rev={Revision}");
            link.Keep(0);
            return;
        }
        switch(p.Type){
            case "jab" when p.Player!=null:
                if(players.TryGetValue(p.Player,out var attacker)){
                    attacker.JabStart=Seconds;
                    attacker.JabShoulder=p.Action?.Shoulder==true;
                }
                break;
            case "swing" when p.Player!=null:
                if(players.TryGetValue(p.Player,out var actor))actor.ChopStart=Seconds;
                break;
            case "impact":case "miss":ChopFeedback(p.Note,p.Type=="impact");break;
            case "frame":ReceiveFrame(p.Frame,false);break;
            case "edit" when p.Change is {} change:
                if(change.Revision!=Revision+1)throw new InvalidDataException("Out-of-sequence edit");
                if(change.Field!=null && CoastKit.ValidField(change.Field,Land.Continental)) ReceiveField(change.Field);
                else if(change.Camp!=null && change.Camp.Survival==Survival && change.Camp.StackId==Stock.StackId)RestoreCamp(change.Camp);
                else if(change.Brush is {} b && Land.OnMap(b.X,b.Z)&&b.Height>=.5f&&b.Height<=Coast.Ceiling(Land.Continental))ReceiveStroke(b);
                else throw new InvalidDataException();
                Revision=change.Revision;
                break;
            case "ack" when p.Result?.Player==PlayerId:Feedback(p.Result);break;
            default:throw new InvalidDataException("Unknown session packet");
        }
    }
    void PollNetwork(){
        KeepLoading();
        link?.Poll(
            peer=>{if(Connecting)Send(0,new Packet("hello",Profile:profile,Seq:RecordFormat.Version));},
            (peer,text)=>{
                try{
                    if(Hosting && text.Length>2048)throw new InvalidDataException();
                    var p=RecordFormat.Decode<Packet>(text)??throw new InvalidDataException();
                    if(Hosting)ProcessClient(peer,p);else ProcessHost(p);
                } catch(Exception e){
                    GD.PrintErr("Dropped invalid message: "+e.Message);link?.Drop(peer);
                }
            },
            (peer,reason)=>{
                if(Hosting)Leave(peer);
                else EndVisit(endReason??reason);
            });
        if(Hosting)LetIn();
    }
    void ReceiveFrame(SceneFrame f,bool first){
        if(!RecordFormat.Valid(f,Land.Continental,Survival)||f.Users.Length>10||f.Dino?.Id!=DinoId||!f.Users.Any(u=>u.Id==PlayerId))
            throw new InvalidDataException("Bad frame");
        latest=f;interpolation=.05f;Seconds=f.Seconds;
        foreach(string id in players.Keys.Where(k=>!f.Users.Any(u=>u.Id==k)).ToArray()){
            var body=players[id].Body;players.Remove(id);island.RemoveChild(body);body.QueueFree();
        }
        var oldMount=RideBody(me);
        SeatId=f.Dino?.Rider;LeaderId=f.Dino?.Leader;brackenPack=f.Dino?.Pack;
        ReceiveHerd(f,first);
        AcceptDanger(f.Danger,first);
        var newMount=RideBody(me);
        bool changed=oldMount!=newMount;
        if(!Survival && (first||changed && newMount==Dino)){
            Dino.Position=f.Dino.Pos.Vec();
            Dino.Rotation=new(0,f.Dino.Angle,0);
        }
        if(changed && RideHerd(me) is {} b){
            b.Body.Position=b.State.Pos.Vec();
            b.Body.Rotation=new(0,b.State.Angle,0);
        }
        foreach(var pose in f.Users){
            bool added=!players.TryGetValue(pose.Id,out var u);
            u??=MakeVisitor(pose.Id);
            if(u==me && !first && pose.Deaths!=u.Deaths)AfterDeath();
            if(first||added||u==me&&changed||pose.Deaths!=u.Deaths)u.Apply(pose);
            var oldItem=u.Held;
            u.SetVitals(pose);
            u.Look=pose.Pitch;u.Angle=pose.Angle;
            u.Bag=pose.Bag;u.Energy=pose.Energy;u.Tired=pose.Tired;
            if(u==me&&oldItem!=u.Held){
                Hud.CloseBuild();ResetTool(Tool.Explore);
            }
            if(u==me&&(first||changed)){
                if(first){yaw=pose.Angle;pitch=pose.Pitch;}
                else if(newMount!=null){yaw=newMount.Rotation.Y;pitch=-.22f;}
                else {
                    var delta=pose.Pos.Vec()-oldMount.Position;
                    yaw=Mathf.Atan2(delta.X,delta.Z);pitch=-.08f;
                }
                lookBack=false;ResetTool(Tool.Explore);
            }
        }
        Seating();
        guestTrouble=f.Trouble;
        Blocked=f.Blocked;
        if(!Finished&&f.Finished&&!first){audio.Call();Tell("Crossing complete");}
        Finished=f.Finished;
        UpdateObjective();
    }
    void Interpolate(float dt){
        if(latest==null)return;
        float alpha=interpolation>0?Math.Min(1,dt/interpolation):1;
        interpolation-=dt;
        void Blend(CharacterBody3D body,Point pos){
            var target=pos.Vec();
            body.Position=body.Position.DistanceSquaredTo(target)>5?target:body.Position.Lerp(target,alpha);
        }
        BlendHerd(alpha);
        if(!Survival){
            Blend(Dino,latest.Dino.Pos);
            Dino.Rotation=new(0,Mathf.LerpAngle(Dino.Rotation.Y,latest.Dino.Angle,alpha),0);
            angleGlide=latest.Dino.Speed;
        }
        foreach(var pose in latest.Users){
            var u=players[pose.Id];
            if(RideBody(u) is {} mount){u.Body.Position=mount.Position+Vector3.Up*2;continue;}
            var before=u.Body.Position;
            Blend(u.Body,pose.Pos);
            // Reconstruct the short dodge from the host's shared cooldown.
            bool dodging=pose.NextDodge-Seconds>1.05-.205;
            var vector=Flat(u.Body.Position-before);
            float head=!dodging && u.Held is not ("pipe" or "axe" or "spear") && (u!=me||Mode==Tool.Explore) && vector.LengthSquared()>.000003f ?
                MathF.Atan2(-vector.X,-vector.Y):pose.Angle;
            AnimateVisitor(u,head,pose.Speed,dt,dodging);
        }
    }
    void SendControl(InputState i,float dt){
        inputTime+=dt;
        bool moving=i.X!=0||i.Z!=0;
        bool wasMoving=lastInput.X!=0||lastInput.Z!=0;
        if(i.Jump||i.Focus!=lastInput.Focus||i.Run!=lastInput.Run||moving!=wasMoving||inputTime>=.05f){
            Send(0,new Packet("input",Input:i));inputTime=0;lastInput=i;
        }
    }
}
