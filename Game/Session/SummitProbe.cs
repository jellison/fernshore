using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;

// A camp on a mountain top, alone and with a guest. Tools/summit_lan_test.py runs the
// game several times over one save and compares the GROUND and CAMP lines they print.
// The host carries both players to where they are needed. Everything they do there goes
// through the tools, the commands and the protocol.
public partial class Expedition {
    async void ProbeSummit(string mode){
        try{
            async Task Until(Func<bool> ok,string message,int seconds=60){
                for(int t=0;t<60*seconds && !ok();t++)await Step();
                if(!ok())throw new InvalidOperationException($"{message} · {Notice} · {NetStatus} · {Walker.Position} · revision {Revision}");
                GD.Print("PASS  "+message);
            }
            await Step(6);
            if(mode.EndsWith("guest"))await Until(()=>IsGuest,"The guest was let into the world",120);
            SetPause(false);
            var top=Land.HeightsOf(Land.Home).Mountains.MaxBy(m=>m.Height);
            var camp=Stock.Snap(top.Green,false,Piece.Foundation).Xz;
            var abroad=Abroad(3);
            int summit=Seed;
            Vector2 seat=camp+new Vector2(0,5),visit=camp+new Vector2(12,0),mound=abroad+new Vector2(5,0);

            // The same bits on both sides, or somebody walks in the air.
            void Compare(string name,Vector2 middle){
                var heights=Enumerable.Range(0,49*49).SelectMany(i=>BitConverter.GetBytes(Land.Height(middle.X+i%49-24,middle.Y+i/49-24)));
                GD.Print($"GROUND {name} {Convert.ToHexString(SHA256.HashData(heights.ToArray()),0,8)}");
                var parts=Stock.Capture().Parts.OrderBy(p=>p.Id,StringComparer.Ordinal).ToArray();
                GD.Print($"CAMP {name} {parts.Length} {Convert.ToHexString(SHA256.HashData(RecordFormat.Bytes(parts)),0,8)}");
            }
            // What feet and rays meet is the ground that everything else asks about.
            async Task Stands(string name,Vector2 middle){
                await Step(3);
                float off=0;
                for(int z=-10;z<=10;z++)for(int x=-10;x<=10;x++){
                    var p=middle+new Vector2(x+.3f,z+.6f);
                    using var ray=PhysicsRayQueryParameters3D.Create(Surface(p,20),Surface(p,-5),1);
                    var hit=GetWorld3D().DirectSpaceState.IntersectRay(ray);
                    off=Math.Max(off,hit.Count==0?99:Math.Abs(((Vector3)hit["position"]).Y-Land.Height(p.X,p.Y)));
                }
                float above=Walker.Position.Y-Land.Height(Walker.Position.X,Walker.Position.Z);
                Expect(off<.02f && above is >-.1f and <.3f,$"The {name} is solid where it is seen within {off:0.000} m, and the player stands {above:0.00} m above it");
            }
            // Three seconds of standing still and a few steps, away from everything built.
            async Task Settle(string name){
                var from=Walker.Position;
                float moved=0;
                for(int t=0;t<180;t++){
                    await Step();
                    if(Seed!=summit)throw new InvalidOperationException($"The visit ended after {t} ticks: {NetStatus}");
                    moved=Math.Max(moved,Walker.Position.DistanceTo(from));
                }
                var to=Enumerable.Range(0,32).Select(i=>Flat(from)+Vector2.FromAngle(i*Mathf.Tau/32)*5)
                    .Where(p=>ClearStride(Flat(from),p,null,.6f)).MaxBy(p=>Math.Min(p.DistanceTo(camp),p.DistanceTo(mound)));
                await Walk(to);
                Expect(moved<.3f && Flat(Walker.Position).DistanceTo(to)<1,$"The player neither falls nor slides {name}, and walks on");
            }
            async Task Hold(string item,int slot){
                if(SlotItem(slot)!=item)BindSlot(slot,item);
                await Until(()=>SlotItem(slot)==item,$"The {item} is on the hotbar",10);
                if(HeldItem!=item)SelectSlot(slot);
                await Until(()=>HeldItem==item,$"The {item} is in hand",10);
            }
            async Task Do(Operation op){
                long before=Revision;
                Issue(op);
                for(int t=0;t<600 && Revision==before;t++)await Step();
                if(Revision==before)throw new InvalidOperationException($"{op} was refused: {Notice}");
            }
            Task Level(Vector2 p,float height)=>Do(new Operation("level",X:p.X,Z:p.Y,Height:height));
            Task Place(Vector2 p,Piece kind,bool turned=false)=>Do(new Operation("place",X:p.X,Z:p.Y,Kind:kind,Turned:turned));
            // A levelled place with a foundation, and a mound beside it. Three changes.
            async Task Settlement(Vector2 p){
                await Hold("hoe",0);
                await Level(p,Land.Height(p.X,p.Y));
                await Level(p+Vector2.Up*6,Land.Height(p.X,p.Y-6)+1.4f);
                await Hold("hammer",1);
                await Place(p,Piece.Foundation);
            }
            void Carry(Member u,Vector2 p){
                u.Body.Position=Arriving(p);u.Body.Velocity=Vector3.Zero;
                EnsureSpace(u);
                if(u==me)StreamWorld(true);
            }
            void Equip(Member u){u.Bag["hoe"]=u.Bag["hammer"]=1;u.Bag["timber"]=40;}
            Member Guest()=>players.Values.FirstOrDefault(u=>u!=me);

            if(mode=="summit-alone"){
                Carry(me,seat);Equip(me);await Step(30);
                await Hold("hoe",0);
                float level=Land.Height(camp.X,camp.Y);
                int edits=Land.CaptureEdits().Count;
                await AimAt(Surface(camp));Click();
                await Until(()=>Land.CaptureEdits().Count>edits,"A click with the hoe levels the summit",2);
                foreach(var side in new[]{new Vector2(2,0),new(0,-1),new(2,-1),new(0,1),new(2,1)})await Level(camp+side,level);
                await Level(camp+new Vector2(7,-2),level+1.4f);
                await Hold("hammer",1);
                await Place(camp,Piece.Foundation);await Place(camp+new Vector2(2,0),Piece.Foundation);
                await Place(camp+Vector2.Up,Piece.Wall);await Place(camp+Vector2.Left,Piece.Wall,true);
                await Place(camp+Vector2.Down,Piece.Door);await Place(camp,Piece.Roof);
                await Place(camp+new Vector2(2,0),Piece.Chest);
                Expect(Stock.Parts.Count==7 && Walker.Position.Y>Coast.LowestTop-2,$"A hut with a chest stands on the top at {Walker.Position.Y:0} m");
                Compare("alone",camp);await Stands("summit",camp);
                Tap(Key.F5);await Step(2);
                Expect(SaveStatus.StartsWith("Saved"),"The game saves on the summit");
            }else if(mode=="summit-host"){
                Compare("alone",camp);await Stands("reopened summit",camp);
                await Until(()=>Guest()!=null,"A guest came",120);
                var guest=Guest();
                Equip(guest);Carry(guest,visit);
                await Until(()=>guest.Held=="hoe","The guest is ready on the summit");
                long before=Revision;
                await Settlement(camp+new Vector2(-8,8));
                await Until(()=>Revision==before+6,"The guest built and used the hoe here too");
                Compare("together",camp);await Stands("shared summit",camp);
                // Nobody has been to the other land. The guest hears of work there first.
                Quiet(abroad);Carry(me,abroad);await Step(20);
                await Hold("hoe",0);
                await Level(mound,Land.Height(mound.X,mound.Y)+1.5f);
                await Level(mound+Vector2.One,Land.Height(mound.X,mound.Y));
                Compare("abroad",mound);
                await Until(()=>guest.Held==null,"The guest heard of it");
                Carry(guest,abroad+Vector2.Left*2);Carry(me,seat);
                await Until(()=>Guest()==null,"The guest left the game on the other land",120);
                Tap(Key.F5);
            }else if(mode=="summit-guest"){
                long before=Revision;
                Compare("alone",camp);
                await Until(()=>Flat(Walker.Position).DistanceTo(visit)<3 && Have("hoe")==1,"The guest is on the summit");
                await Step(30);
                await Stands("summit",camp);await Hold("hoe",0);
                await Until(()=>Revision==before+3,"The guest saw the host build and use the hoe");
                await Settlement(camp+new Vector2(8,8));
                Compare("together",camp);await Stands("shared summit",camp);
                await Until(()=>Revision>before+6,"The host used the hoe on another land");
                Expect(!Land.Ready(abroad) && heldStrokes.Count>0,"That land is not ready for the guest");
                await Until(()=>Revision==before+8 && heldStrokes.Count==0,"The strokes there wait for it",120);
                Compare("abroad",mound);
                Issue(new Operation("select"));
                await Until(()=>Flat(Walker.Position).DistanceTo(abroad)<6,"The guest is on the other land");
                await Step(60);
                Compare("abroad",mound);await Stands("other land",mound);
                await Settle("there");await Step(30);
                GD.Print($"LEFT AT {Walker.Position.X:0.0} {Walker.Position.Y:0.0} {Walker.Position.Z:0.0}");
                DisconnectSession();
            }else if(mode=="summit-later-host"){
                Expect(!Land.Ready(abroad),"The land where the guest sleeps is not ready");
                Compare("together",camp);await Stands("summit",camp);
                await Until(()=>Guest()!=null,"The guest came back",120);
                Compare("abroad",mound);
                var guest=Guest();
                await Until(()=>guest.Held=="hoe","The guest looked around there");
                Carry(guest,visit);
                await Until(()=>Guest()==null,"The guest left again",120);
            }else if(mode=="summit-later-guest"){
                GD.Print($"BACK AT {Walker.Position.X:0.0} {Walker.Position.Y:0.0} {Walker.Position.Z:0.0}");
                await Settle("on coming back");
                Compare("abroad",mound);await Stands("other land",mound);
                await Hold("hoe",0);
                await Until(()=>Flat(Walker.Position).DistanceTo(visit)<3,"The guest is on the summit again");
                await Step(30);
                Compare("together",camp);await Stands("summit",camp);await Settle("up here");
                DisconnectSession();
            }else throw new ArgumentException(mode);
            Expect(Coast.Waits==0,"Nothing had to wait for a land that was not ready");
            RequestExit();
        }catch(Exception e){GD.PrintErr("FAIL  "+e);RequestExit(1);}
    }

    // No wildlife around a place, so that nothing happens to whoever stands there.
    void Quiet(Vector2 p){
        var middle=Cell.At(p);
        for(int z=-2;z<=2;z++)for(int x=-2;x<=2;x++)regions.TryAdd(new(middle.X+x,middle.Z+z),new RegionState{At=new(middle.X+x,middle.Z+z)});
    }
    // Dry, gentle ground on a land that nobody has asked about, below its mountains.
    Vector2 Abroad(int column){
        // One land may be mountain all over, so go on to the next.
        for(int next=column;next<column+6;next++){
            var middle=(Vector2)Land.Middle(Land.Home.X+next,Land.Home.Y);
            for(int i=0;i<20000;i++){
                var p=(middle+Vector2.FromAngle(i*2.4f)*(4*Mathf.Sqrt(i))).Floor();
                float h=Land.DistantHeight((int)p.X,(int)p.Y);
                if(h is >4 and <30 && Land.BiomeAt((int)p.X,(int)p.Y)==Coast.Biome.Woodland && Enumerable.Range(0,8).All(k=>{
                    var q=p+Vector2.FromAngle(k*Mathf.Tau/8)*6;return Math.Abs(Land.DistantHeight((int)q.X,(int)q.Y)-h)<1;}))return p;
            }
        }
        throw new InvalidOperationException("No gentle ground there");
    }
}
