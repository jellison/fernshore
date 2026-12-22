using Godot;
using System;
using System.Linq;
using System.Collections.Generic;

public partial class Expedition
{
    // All irreversible actions use this one game-thread authority, in every mode.
    // Save a bounded receipt window per player. Earlier sequence numbers remain
    // spent even after their receipts expire.
    long LastSeq(string id)=>history.TryGetValue(id,out var list)?list[^1].Seq:0;
    void Remember(Receipt r){
        if(!history.TryGetValue(r.Player,out var list))history[r.Player]=list=new();
        list.Add(r);
        if(list.Count>64)list.RemoveAt(0);
    }
    void Issue(Operation intent){
        if(Connecting||Dedicated||shuttingDown)return;
        var op=intent with {Seq=++localSeq};
        if(IsGuest)Send(0,new Packet("act",Action:op));
        else Feedback(ApplyCommand(me,op));
    }
    void Feedback(Receipt r){
        if(!string.IsNullOrWhiteSpace(r.Note))Tell(r.Note,2.4f);
        if(!r.Ok)return;
        if(r.Op=="unload")trailChestId=null;
        switch(r.Op){
            case "place":case "refit":audio.Place();break;
            case "remove":audio.RemovePiece();break;
            case "level":audio.Level();break;
            case "gate":audio.Gate();break;
            case "follow":case "lead":case "group":audio.Call();break;
            case "equip":case "unload":case "craft":audio.Place();break;
            case "gather":audio.Level();break;
            case "drop":audio.Level();break;
        }
    }
    Receipt ApplyCommand(Member u,Operation op){
        if(history.TryGetValue(u.Id,out var previous)){
            var known=previous.FirstOrDefault(r=>r.Seq==op.Seq);
            if(known!=null)return known;
        }
        if(op.Seq!=LastSeq(u.Id)+1)return new Receipt(u.Id,op.Seq,false,"Action out of order",op.Op);
        var held=u.Held;
        var error=Execute(u,op,out var note);
        u.PruneBelt();
        if(u==me&&held!=u.Held){
            Hud.CloseBuild();ResetTool(Tool.Explore);
        }
        var result=new Receipt(u.Id,op.Seq,error==null,error??note,op.Op);
        Remember(result);
        if(error==null)autosave=Math.Max(autosave,29);
        return result;
    }
    void Changed(Stroke brush=null){
        Revision++;
        if(Hosting) Broadcast(new Packet("edit",Change:new Edit(Revision,brush==null?Stock.Capture():null,brush)));
    }
    void ShapeLand(Stroke stroke){
        var center=new Vector2(stroke.X,stroke.Z);
        Land.Level(center,BrushRadius,stroke.Height);Trees.GroundChanged(center,BrushRadius);SeatPatches();
    }
    string Execute(Member u,Operation op,out string note){
        note=null;
        bool riding=Riding(u);
        var pos=Flat(u.Body.Position);
        var point=new Vector2(op.X,op.Z);
        if(!point.IsFinite()||!Enum.IsDefined(op.Kind))return "Invalid location";
        if(op.Op=="dismount")return Seat(u,false);
        if(op.Op=="home"){
            if(Survival)return "Walk or ride back to camp";
            if(Threatened(u))return "Evade the Utahraptor first";
            if(u.Bag.GetValueOrDefault("timber")>0 || riding && (RideHerd(u)?.State.Pack??brackenPack).Items.Count>0)
                return "Bring your load home on the trail";
            for(int ring=0;ring<10;ring++)for(int i=0;i<24;i++){
                var p=new Vector2(0,8)+Vector2.FromAngle(i*Mathf.Tau/24)*ring;
                if(Occupied(p,1.2f)||!Stock.Passable(p,1.2f)||!Dry(p)||Trees.Blocked(p.X,p.Y,1.2f))continue;
                var a=RideBody(u)??u.Body;
                a.Position=Surface(p,.08f);a.Velocity=Vector3.Zero;
                if(riding){
                    if(RideHerd(u) is {} mount){mount.State.Pos=new Point(a.Position);mount.State.Speed=0;}
                    else{previousFoot=p;seenPass=false;}
                    u.Body.Position=a.Position+Vector3.Up*2;
                }
                note="Back at the clearing";return null;
            }
            return "Clearing is full";
        }
        if(op.Op is "bind" or "swap" or "select")return BeltAction(u,op,out note);
        if(op.Op=="group")return GroupAction(u,op,out note);
        if(riding && op.Op!="transfer")return "Dismount first";
        // A menu selection, old binding or item in nearby storage isn't a tool in hand.
        if(op.Op=="level" && u.Held!="hoe")return "Equip a hoe to level the ground";
        if((op.Op is "place" or "refit" or "remove") && u.Held!="hammer")
            return "Equip a hammer to build or dismantle";
        switch(op.Op){
            case "stash":case "nearby":return NearbyAction(u,op,out note);
            case "drop":return DropFromBag(u,op,out note);
            case "dart":return FireDart(u,op,out note);
            case "treat":case "recover":case "dodge":case "lure":return RiskAction(u,op,out note);
            case "store":case "unload":case "transfer":case "equip":return CargoAction(u,op,out note);
            case "jab":return StartJab(u,op);
            case "chop":return StartChop(u,op.Id);
            case "gather":case "craft":return KitAction(u,op,out note);
            case "offer":case "lead":case "stay":case "abandon":
                return HerdAction(u,op,out note);
            case "place":
                var site=new Site(point,op.Turned,op.Kind);
                if(point.DistanceTo(pos)>11.2f||Stock.Snap(point,op.Turned,op.Kind)!=site)return "Aim closer to your feet";
                var problem=Stock.Check(site,BuildBudget(u,site));
                if(problem!=null)return problem;
                problem=BuildFrom(u,site,site.Cost,()=>Stock.Place(site)==null?"Site unavailable":null);
                if(problem!=null)return problem;
                Changed();return null;
            case "remove":
            case "gate":
            case "refit":
                var part=Stock.Parts.FirstOrDefault(p=>p.Id==op.Id);
                if(part==null || part.Site.Kind!=op.Kind || part.Open!=op.Open)return "That piece changed";
                if(EdgeDistance(part.Site,pos)>(op.Op=="remove"?11f:7.2f))return "Move closer to the piece";
                if(op.Op=="remove"){
                    if(Stock.CanRemove(part) is string denial)return denial;
                    note="Recovered "+part.Site.Cost+" timber";
                    var failure=BuildFrom(u,part.Site,-part.Site.Cost,()=>{Stock.Remove(part);return null;});
                    if(failure!=null)return failure;
                    if(part==Starter)Starter=null;
                } else{
                    var reason=op.Op=="gate"?Stock.Toggle(part):BuildFrom(u,part.Site,
                        part.Site.Kind==Piece.StockGate?-4:4,()=>Stock.Refit(part));
                    if(reason!=null)return reason;
                    if(op.Op=="refit")note=part.Site.Kind==Piece.StockGate?"Wide opening   ·   −4 timber":"Narrow opening   ·   +4 timber";
                }
                Changed();return null;
            case "level":
                if(pos.DistanceTo(point)>10.3f)return "Move closer to the slope";
                string blocked=Stock.CanLevel(point,BrushRadius);
                if(blocked!=null)return blocked;
                float height=Land.Height(point.X,point.Y);
                if(op.Height is float h && (!float.IsFinite(h)||h<.5f||h>64||Math.Abs(h-height)>3f))return "Choose a nearer height";
                var brush=new Stroke(point.X,point.Y,op.Height??height);
                ShapeLand(brush);Changed(brush);return null;
            case "mount":return MountAnimal(u,op.Id);
            case "wait":
            case "follow":
                if(Survival||op.Id!=DinoId||Down(DinoId))return "Animal unavailable";
                if(SeatId!=null)return "Bracken has a rider";
                SetBrackenLeader(op.Op=="follow"?u.Id:null);
                note=LeaderId!=null?"Bracken is following":"Bracken will wait here";
                return null;
            default:return "Unknown action";
        }
    }
    static Operation ForPiece(string op,Segment s)=>new(op,Id:s.Id,Kind:s.Site.Kind,Open:s.Open);
    public void Order(){
        if(!Mounted && CommandCompanion())return;
        if(Survival){Tell("Look at a tame to give an order",1.4f);return;}
        Issue(new Operation(Following?"wait":"follow",DinoId));
    }
    public void Widen(Segment gate)=>Issue(ForPiece("refit",gate));
    public void Use(){
        if(Mounted)Issue(new Operation("dismount",RideHerd(me)?.State.Id??DinoId));
        else if(Mode==Tool.Explore && Focus?.Site.Kind==Piece.Chest)Hud.ToggleInventory(Key.F);
        else if(Mode==Tool.Explore && Focus?.Site.Kind==Piece.Door)Issue(ForPiece("gate",Focus));
        else if(Mode==Tool.Explore && UseRecovery())return;
        else if(Mode==Tool.Explore && UseMeadow())return;
        else if(Focus!=null&&Focus.Site.Opens)Issue(ForPiece("gate",Focus));
        else if(canRide)Issue(new Operation("mount",DinoId));
        else Tell(Survival?"Approach an animal or a camp piece":"Approach Bracken or a gate",1.4f);
    }
    // FieldCheck stages the rider before testing camera clearance.
    public void Ride(bool on){ if(IsTesting && on!=Mounted)Seat(me,on); }
    void Act(){
        if(Mounted)return;
        if(Mode==Tool.Explore){if(HeldItem!=null)UseSlot();else Use();return;}
        if(Mode==Tool.Level)strokeDelay=.14f;
        if(!Valid){Tell(Hint,1);return;}
        if(Mode!=Tool.Level || Seconds-lastSwing>.32)lastSwing=Seconds;
        if(Mode==Tool.Level){
            heldHeight??=Land.Height(Aim.X,Aim.Y);
            Issue(new Operation("level",X:Aim.X,Z:Aim.Y,Height:heldHeight.Value));
        }else if(Mode==Tool.Salvage){
            if(Focus!=null)Issue(ForPiece("remove",Focus));
            Focus=null;
        }else Issue(new Operation("place",X:Proposal.Xz.X,Z:Proposal.Xz.Y,Kind:Proposal.Kind,Turned:Proposal.Turned));
        Valid=false;
    }
}
