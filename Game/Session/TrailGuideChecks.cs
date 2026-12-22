using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

public partial class Expedition {
    public async Task<int> CheckTrailGuide(){
        if(!IsTesting)throw new InvalidOperationException();
        int n=0;
        void Check(bool ok,string title){Expect(ok,title+"   ·   "+Seed);n++;}
        foreach(var seed in new[]{417,932}){
            Rebuild(seed,true);SetPause(false);await Step(5);
            ClearSelection();
            var bag=me.Bag;
            Check(SurvivalAdvice().Where==Xz(AvailableSupply("wood")),"The first bearing leads to real driftwood");
            bag["wood"]=2;
            Check(SurvivalAdvice().Where==Xz(AvailableSupply("stone")),"Gathering wood changes the bearing to flint");
            bag.Clear();bag["axe"]=1;
            Check(SurvivalAdvice().Where==Xz(AvailableSupply("timber",true)),"The first cut points along the shore");
            bag["timber"]=12;
            FixtureEquip("hammer");
            Issue(new Operation("place",X:3,Z:10,Kind:Piece.Chest));
            Issue(new Operation("place",X:-4,Z:5,Kind:Piece.Shelter));
            Tap(Key.Q);
            var chest=Stock.Parts.Single(p=>p.Site.Kind==Piece.Chest);
            Check(SurvivalAdvice().Where==Xz(AvailableSupply("bloom")),"A bare satchel at camp points to flowers");
            var b=herd[0];var a=b.State;
            PlaceTestAnimal(b,new(0,-23));
            a.Leader=PlayerId;a.Mood="follow";
            Walker.Position=Surface(new(0,-26),.04f);
            var pack=a.Pack.Items;pack["timber"]=6;
            var log=AvailableSupply("timber",false);
            var cue=SurvivalAdvice();
            Check(cue.Where==Xz(log) && cue.Load==6 && cue.Heading.Contains("6 / 24"),"A partial load keeps the next inland windfall in view");
            var idx=Array.IndexOf(field.Spots,log);
            field.Spots[idx]=log with {Ready=Seconds+120};
            Check(SurvivalAdvice().Where!=cue.Where && SurvivalAdvice().Where==Xz(AvailableSupply("timber",false)),
                "A windfall cut by a friend disappears from the guide");
            bag["timber"]=6;
            Check(SurvivalAdvice().Where==b.Pos && SurvivalAdvice().Goal.Contains("Load"),"Loose timber directs the player to the carrier");
            Tap(Key.N);
            Check(SurvivalAdvice().Where==chest.Site.Xz && Have("timber")==6,"Returning early also works before stowing a bundle");
            Tap(Key.N);
            bag.Remove("timber");pack["timber"]=12;
            var before=Revision;
            Tap(Key.N);
            Check(TrackingCamp && SurvivalAdvice().Where==chest.Site.Xz && Revision==before && pack["timber"]==12,
                "N turns a half load toward a real chest without changing cargo or world state");
            Tap(Key.N);
            Check(!TrackingCamp && SurvivalAdvice().Where==Xz(AvailableSupply("timber",false)),"N resumes the run without reissuing orders");
            a.Pack.Gear="saddle";
            int fit=Cargo.Capacity("saddle",a)/Cargo.Mass("timber");
            pack["timber"]=fit-1;
            Check(SurvivalAdvice().Where==chest.Site.Xz,"A saddle without space for another bundle turns home");
            a.Pack.Gear="harness";pack["timber"]=24;
            Check(SurvivalAdvice().Where==chest.Site.Xz && SurvivalAdvice().Load==24,
                "The full harness points toward storage automatically");
            pack["timber"]=18;
            foreach(var (p,i) in field.Spots.Select((p,i)=>(p,i)))
                if(p.Kind=="timber"&&!p.Shore)field.Spots[i]=p with {Ready=Seconds+120};
            Check(SurvivalAdvice().Where==chest.Site.Xz,"An exhausted forest sends even a partial load home");
            Tap(Key.N);
            Walker.Position=Surface(new(2,7),.04f);
            b.Body.Position=Surface(new(0,5),.04f);
            chest.Items["timber"]=750;
            Check(SurvivalAdvice().Goal.Contains("room"),"A full chest gets a storage warning");
            chest.Items.Clear();
            Check(SurvivalAdvice().Goal.Contains("Unload"),"A nearby empty chest prompts an unload");
            Stock.Remove(chest);
            Check(!TrackingCamp && SurvivalAdvice().Where==null,"Dismantling the destination leaves no phantom bearing");
        }
        Rebuild(417);SetPause(false);await Step(4);
        Tap(Key.N);
        Check(!Survival && !TrackingCamp,"Sandbox never receives a Survival marker");
        return n;
    }
}
