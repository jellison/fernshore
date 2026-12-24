using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static System.MathF;

public partial class Expedition
{
    // Cracks are built here from plain blocks on the practice coast, so these
    // checks do not depend on where the seeds put rocks.
    public async Task<int> CheckPinches()
    {
        if(!IsTesting)throw new InvalidOperationException();
        int checks=0;
        void Check(bool ok,string message){Expect(ok,message);checks++;}
        Rebuild(417);SetPause(false);
        foreach(var b in herd.ToArray())RemoveBeast(b);
        foreach(var s in hunters.ToArray())RemoveHunter(s);
        var pad=new Vector2(-4,5);
        Dino.Position=Surface(new(9,3),.04f);
        var rocks=new List<StaticBody3D>();
        void Block(Vector2 at,Vector3[] points){
            var body=new StaticBody3D{CollisionLayer=2,CollisionMask=0,Position=Surface(at)};
            body.AddChild(new CollisionShape3D{Shape=new ConvexPolygonShape3D{Points=points}});
            island.AddChild(body);rocks.Add(body);
        }
        // Two upright stones, this far apart along x and this tall.
        void Slot(Vector2 at,float gap,float tall,float length){
            foreach(int side in new[]{-1,1})Block(at+Vector2.Right*side*(gap*.5f+.6f),
                (from x in new[]{-.6f,.6f} from y in new[]{-.5f,tall} from z in new[]{-length*.5f,length*.5f} select new Vector3(x,y,z)).ToArray());
        }
        void Clear(){
            foreach(var r in rocks){island.RemoveChild(r);r.QueueFree();}
            rocks.Clear();
        }
        async Task Clean(){
            Rest();Clear();
            foreach(var part in Stock.Parts.ToArray())if(part.Site.Xz.DistanceTo(pad)<6)Stock.Remove(part);
            me.Hp=100;Stamina=1;me.Pinch=new();
            await Step(2);
        }
        void Rest(){Input.ActionRelease("walk_w");Input.ActionRelease("run");}
        async Task Put(CharacterBody3D body,Vector2 at,float up=0){
            body.Position=Surface(at,up+.01f);body.Velocity=Vector3.Zero;await Step(20);
        }
        float highest=0;
        // Seconds until the body stands clear on the ground, or -1.
        async Task<float> Out(Member who,CharacterBody3D body,Vector2 at,float away,Func<int,InputState> input,int seconds=5){
            float from=body.Position.Y,top=from;
            for(int t=0;t<60*seconds;t++){
                // Eased back to the side they came from, a player turns around.
                if(who==me && t==120)SetCamera(PI,-.05f);
                if(who!=me){who.Control=input(t);who.LastInput=Seconds;}
                await Step();
                top=Max(top,body.Position.Y);
                if(body.IsOnFloor() && Flat(body.Position).DistanceTo(at)>away && Abs(body.Position.Y-Land.Height(body.Position.X,body.Position.Z))<.2f){
                    highest=top-from;return t/60f;
                }
            }
            highest=top-from;return -1;
        }

        // One key held, or nothing but the jump key.
        await Clean();Slot(pad,.64f,.45f,1.6f);await Put(Walker,pad);
        int before=PinchesEased;
        await Step(120);
        Check(PinchesEased==before && Flat(Walker.Position).DistanceTo(pad)<.1f,"A player who asks for nothing is left where they are, even in a crack");
        SetCamera(0,-.05f);Input.ActionPress("walk_w");
        float took=await Out(me,Walker,pad,1,null);
        Check(took>=0 && PinchesEased>before && highest<=PinchRise+.05f,$"Holding forward in a crack 4 cm too narrow gets the player out in {took:0.0} s, {highest:0.00} m up at most");
        await Clean();Slot(pad,.64f,.45f,1.6f);await Put(Walker,pad);
        for(int t=0;t<180 && Flat(Walker.Position).DistanceTo(pad)<.02f && Walker.Position.Y-Land.Height(pad.X,pad.Y)<.3f;t++){if(t%30==0)Tap(Key.Space);await Step();}
        Check(Flat(Walker.Position).DistanceTo(pad)>=.02f || Walker.Position.Y-Land.Height(pad.X,pad.Y)>=.3f,"Tapping jump alone works in the same crack");

        // The host moves its guests by the same rule. A guest only sees the result.
        await Clean();Walker.Position=Surface(pad+new Vector2(5,0),.04f);
        var guest=MakeVisitor(RecordFormat.Id());
        Slot(pad,.64f,.45f,1.6f);await Put(guest.Body,pad);
        took=await Out(guest,guest.Body,pad,1,t=>new(0,-1,t%2==0,t%30==5));
        Check(took>=0 && highest<=PinchRise+1.1f,$"A guest gets out in {took:0.0} s on the host");
        players.Remove(guest.Id);guest.Body.QueueFree();

        // Riding. Bracken and a tame from the herd are driven in different places.
        foreach(bool bracken in new[]{true,false}){
            await Clean();
            var body=Dino;
            if(!bracken){
                AddBeast(NewGrazer(pad,0,0,new Random(5)));
                FinishTame(herd[^1],"Contented");herd[^1].State.Pack.Gear="saddle";body=herd[^1].Body;
            }else brackenPack.Gear="saddle";
            body.Position=Surface(pad,.04f);
            Walker.Position=Surface(pad+Vector2.Right*2,.04f);await Step(3);
            string no=Execute(me,new Operation("mount",bracken?DinoId:herd[^1].State.Id),out _);
            Slot(pad,2*DinoRadius-.04f,1.3f,1.2f);await Put(body,pad);
            before=PinchesEased;
            SetCamera(0,-.05f);Input.ActionPress("walk_w");
            took=await Out(me,body,pad,1.4f,null);
            Check(no==null && took>=0 && PinchesEased>before && highest<=PinchRise+.05f,$"{(bracken?"Bracken":"A tame Parasaur")} carries its rider out of a crack in {took:0.0} s {no}");
            Rest();
            Execute(me,new Operation("dismount",bracken?DinoId:herd[^1].State.Id),out _);
            if(Mounted){ReleaseSeat(me);Seating();}
            if(!bracken)foreach(var b in herd.ToArray())RemoveBeast(b);
            Dino.Position=Surface(new(9,3),.04f);
        }

        // Bracken stands where the short way out would be.
        await Clean();Slot(pad,.64f,.45f,1.6f);await Put(Walker,pad);
        Dino.Position=Surface(pad+Vector2.Up*1.32f,.04f);await Step(2);
        float nearest=9;before=PinchesEased;
        SetCamera(0,-.05f);Input.ActionPress("walk_w");
        for(int t=0;t<300;t++){await Step();nearest=Min(nearest,Flat(Walker.Position).DistanceTo(Flat(Dino.Position)));}
        Check(PinchesEased>before && nearest>PlayerRadius+DinoRadius-.04f,$"Nobody is eased into an animal. Closest {nearest-PlayerRadius-DinoRadius:0.00} m between them");
        Dino.Position=Surface(new(9,3),.04f);

        // Nothing helps in a crack closed at both ends. That may not count against
        // the player later on, in another crack on higher ground.
        await Clean();
        var high=pad;
        for(int z=-60;z<60;z++)for(int x=-60;x<60;x++){
            var q=new Vector2(x,z);
            if(Land.Height(x,z)>Land.Height(high.X,high.Y) && Dry(q) && !Trees.Blocked(x,z,3) && !Land.Steep(q,1.5f,.12f))high=q;
        }
        float rises=Land.Height(high.X,high.Y)-Land.Height(pad.X,pad.Y);
        Slot(pad,.64f,3,1.6f);
        foreach(int side in new[]{-1,1})Block(pad+Vector2.Down*side*(PlayerRadius+.6f),
            (from x in new[]{-.7f,.7f} from y in new[]{-.5f,3f} from z in new[]{-.55f,.55f} select new Vector3(x,y,z)).ToArray());
        await Put(Walker,pad);
        before=PinchesEased;
        SetCamera(0,-.05f);Input.ActionPress("walk_w");
        await Step(150);
        bool sealedIn=PinchesEased==before && me.Pinch.Floor<float.PositiveInfinity && Flat(Walker.Position).DistanceTo(pad)<.3f;
        // Not Clean, which would forget the failed search as well.
        Clear();
        for(int t=0;t<180;t++){SetCamera(t*.02f,-.05f);await Step();}
        Rest();Slot(high,.64f,.45f,1.6f);await Put(Walker,high);
        SetCamera(0,-.05f);Input.ActionPress("walk_w");
        took=await Out(me,Walker,high,1,null);
        Check(sealedIn && rises>3 && took>=0,$"After a crack with no way out, one {rises:0} m higher up still lets the player go in {took:0.0} s");

        // Between a stone and something somebody built, only this side is open.
        foreach(var kind in new[]{Piece.Wall,Piece.FootGate}){
            await Clean();
            Walker.Position=Surface(pad+new Vector2(6,0),.04f);await Step(2);
            var part=Stock.Place(new Site(new(kind==Piece.Wall?-5:-4,5),false,kind));
            Check(part!=null && !part.Open,$"A closed {(kind==Piece.Wall?"wall":"gate")} stands on the pad");
            var beside=part.Site.Xz+Vector2.Down*(.18f+PlayerRadius-.02f);
            // The far face of the gap is .64 m from the wall.
            Block(beside+Vector2.Down*(PlayerRadius-.02f+.6f),(from x in new[]{-1.2f,1.2f} from y in new[]{-.5f,.45f} from z in new[]{-.6f,.6f} select new Vector3(x,y,z)).ToArray());
            await Put(Walker,beside);
            int crossed=0;float rise=0,from=Walker.Position.Y;
            Input.ActionPress("walk_w");
            for(int t=0;t<60*30;t++){
                // Straight at the wall, with a jump twice a second.
                SetCamera(0,-.05f);
                if(t%30==10)Tap(Key.Space);
                await Step();
                var local=Walker.Position-new Vector3(part.Site.Xz.X,0,part.Site.Xz.Y);
                if(local.Z<.1f && Abs(local.X)<part.Site.Width*.5f)crossed++;
                if(Walker.IsOnFloor())rise=Max(rise,Walker.Position.Y-from);
            }
            Check(crossed==0 && rise<=.6f,$"30 s of running at a {(kind==Piece.Wall?"wall":"closed gate")} from a crack beside it never leads through or onto it. Highest footing {rise:0.00} m");
            // Then away from it, a new heading every second.
            await Put(Walker,beside);before=PinchesEased;
            int after=-1;
            for(int t=0;t<300 && after<0;t++){
                SetCamera(PI*.5f+PI*.5f*(t/60),-.05f);
                await Step();
                if(Flat(Walker.Position).DistanceTo(beside)>1)after=t;
            }
            Check(after>=0,$"Any other way leads out from beside it in {after/60f:0.0} s ({PinchesEased-before} times eased)");
        }

        // Pressing on without being squeezed.
        await Clean();Walker.Position=Surface(pad+new Vector2(6,0),.04f);await Step(2);
        var wall=Stock.Place(new Site(new(-5,5),false,Piece.Wall));
        await Put(Walker,wall.Site.Xz+Vector2.Down*1.2f);
        before=PinchesEased;
        SetCamera(0,-.05f);Input.ActionPress("walk_w");Input.ActionPress("run");
        for(int t=0;t<600;t++){if(t%40==20)Tap(Key.Space);await Step();}
        Check(PinchesEased==before && Walker.Position.Z>wall.Site.Xz.Y,"Leaning on a wall and jumping at it for 10 s is not a squeeze");
        await Clean();Slot(pad+Vector2.Up*1.5f,.3f,1.6f,1);await Put(Walker,pad);
        // Jumping can wedge a player in the gap, off the ground. That may only end
        // below, on the side they came from.
        float ground=Walker.Position.Y,footing=0,peak=0,far=Walker.Position.Z;
        SetCamera(0,-.05f);Input.ActionPress("walk_w");Input.ActionPress("run");
        for(int t=0;t<1800;t++){
            // Whoever slides off the stones starts over in front of them.
            if(Abs(Walker.Position.X-pad.X)>.5f)Walker.Position=Surface(pad,.04f);
            if(t%40==20)Tap(Key.Space);
            await Step();
            peak=Max(peak,Walker.Position.Y-ground);far=Min(far,Walker.Position.Z);
            if(Walker.IsOnFloor())footing=Max(footing,Walker.Position.Y-ground);
        }
        Check(footing<.2f && peak<1.05f && far>pad.Y-1,$"30 s of jumping into a gap 30 cm wide leads neither through nor up. Highest footing {footing:0.00} m, highest jump {peak:0.00} m");
        await Clean();
        Walker.Position=Surface(pad,.04f);before=PinchesEased;
        for(int t=0;t<60*40;t++){
            // A lap around the camp clearing at a run, with jumps.
            var p=Flat(Walker.Position);
            SetCamera(Face((p-new Vector2(0,1)).Orthogonal()-(p-new Vector2(0,1))*(p.Length()>7?.6f:-.1f)),-.05f);
            Input.ActionPress("walk_w");Input.ActionPress("run");
            if(t%50==25)Tap(Key.Space);
            if(t%200==0)Stamina=1;
            await Step();
        }
        Check(PinchesEased==before,"Forty seconds of running and jumping around camp never set it off");
        await Clean();
        return checks;
    }
}
