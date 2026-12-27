using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static System.MathF;

public partial class Expedition
{
    // What followers, hunters, wild animals and food do where the ground steps
    // up. The faces come from the seeds and are not picked by hand.
    public async Task<int> CheckFaces(bool sample=false)
    {
        if(!IsTesting)throw new InvalidOperationException();
        int checks=0;
        void Check(bool ok,string message){Expect(ok,message);checks++;}
        void Clean(){
            foreach(var b in herd.ToArray())RemoveBeast(b);
            foreach(var s in hunters.ToArray())RemoveHunter(s);
            me.Hp=100;Stamina=1;
        }
        void MoveTo(Vector2 p){
            Walker.Position=Arriving(p);Walker.Velocity=Vector3.Zero;
            StreamWorld(true);
        }
        float Level(Vector2 p)=>Land.Height(p.X,p.Y);
        bool OnFace(Vector2 p)=>Land.GroundAt(p.X,p.Y).OnFace(p.X,p.Y);

        const int tiles=18,faces=4;
        int walks=0,walked=0,gaps=0,closed=0,near=0,caught=0,far=0,left=0,offers=0,refused=0,meals=0,fed=0,grazers=0,stuck=0,cornered=0,driven=0,standing=0;
        double pacing=0,longest=0;
        int asked=0,late=0,slowest=0,busy=0;
        int led=0,kept=0;
        float behind=0,shortest=float.PositiveInfinity;
        // The sample is the land that has caught the most mistakes so far.
        int[] seeds=sample?new[]{-72977}:new[]{417,-72977,11209};
        int worlds=seeds.Length;
        foreach(int seed in seeds)
        {
            // 417 starts on gentle ground below its mountain, with no long climb nearby. As
            // woodland alone it has one, on levels of ordinary height.
            Rebuild(seed,true,"Ledger",weights:seed==417?Mix(1,0):Mix(50,50));SetPause(false);
            ClearPopulation();Clean();
            for(int z=-12;z<=12;z++)for(int x=-12;x<=12;x++)regions[new(x,z)]=new RegionState{At=new(x,z)};
            var center=Coast.TileAt(Land.Landing-Land.Seaward*(tiles*Coast.Tile*.5f-24));
            var map=new WalkMap(Land,Trees,seed,center-Vector2I.One*(tiles/2),tiles,DinoRadius);
            map.LargestCutOff(Land.Landing,out _,out _);
            var rng=new Random(77);
            // Many faces, because the short and the long ways are tried apart.
            var climbs=FindClimbs(map,18,new Random(4021),28);

            Beast Put(Vector2 p,Vector2 facing){
                AddBeast(NewGrazer(p,0,Face(facing),rng));
                herd[^1].Body.Position=Surface(p,.04f);
                herd[^1].State.Pos=new(herd[^1].Body.Position);
                return herd[^1];
            }
            async Task<Beast> Companion(Vector2 p){
                var b=Put(p,Flat(Walker.Position)-p);
                FinishTame(b,"Contented");
                b.State.Leader=PlayerId;b.State.Mood="follow";
                await Step(20);
                return b;
            }
            bool Beside(Beast b)=>b.Pos.DistanceTo(Flat(Walker.Position))<5 && Abs(b.Body.Position.Y-Walker.Position.Y)<2.5f;
            async Task<bool> Arrives(Beast b,int seconds){
                for(int t=0;t<60*seconds && !Beside(b);t++)await Step();
                return Beside(b);
            }

            // An animal counts a metre beside a wall as 1.15, so a longer way than this can
            // be too long for it and it stays, as it should.
            float Length(List<Vector2> path)=>path.Zip(path.Skip(1),(a,b)=>a.DistanceTo(b)).Sum();
            foreach(var c in climbs.Where(c=>Length(c.Way)<LongestWay/1.15f).Take(faces))
            {
                // Up with the leader and down again.
                Clean();MoveTo(c.Foot);await Step(3);
                var start=Enumerable.Range(4,60).Select(i=>c.Foot+Vector2.FromAngle(i*2.4f)*(1.6f+i*.09f))
                    .First(q=>map.Piece[map.Near(q)]==1 && Abs(Level(q)-Level(c.Foot))<1.2f);
                var b=await Companion(start);
                foreach(var way in new[]{c.Way,Enumerable.Reverse(c.Way).ToList()}){
                    walks++;
                    string trouble=await WalkWay(map,Walker,way);
                    if(trouble==null && await Arrives(b,20))walked++;
                    else GD.Print($"NOTE  a follower stopped at {b.Pos} on the way from {way[0]} to {way[^1]}. {trouble??FollowProblem(b.State.Id)}   ·   {seed}");
                }
                // The leader is on the other level and left no steps to follow.
                foreach(var (mine,other) in new[]{(c.Rim,c.Foot),(c.Foot,c.Rim)}){
                    gaps++;Clean();MoveTo(mine);await Step(3);
                    b=await Companion(other);
                    if(await Arrives(b,45))closed++;
                    else GD.Print($"NOTE  a follower at {b.Pos} found no way from {other} to {mine}. {FollowProblem(b.State.Id)}   ·   {seed}");
                }
                // Food is only taken by an animal that can walk up to it.
                foreach(bool level in new[]{false,true}){
                    Clean();MoveTo(c.Foot);await Step(3);
                    Vector2 hand=default,animal=default;bool fits=false;
                    var dice=new Random(offers);
                    bool Stand(Vector2 p,Vector2 like)=>map.Piece[map.Near(p)]==1 && Abs(Level(p)-Level(like))<1.8f && !Trees.Blocked(p.X,p.Y,1);
                    for(int i=0;i<6000 && !fits;i++){
                        hand=c.Foot+Vector2.FromAngle(dice.NextSingle()*Tau)*(dice.NextSingle()*6);
                        animal=hand+Vector2.FromAngle(dice.NextSingle()*Tau)*(4.1f+1.7f*dice.NextSingle());
                        if(!Stand(hand,c.Foot) || !Stand(animal,level?c.Foot:c.Rim))continue;
                        using var ray=PhysicsRayQueryParameters3D.Create(Surface(hand,1.54f),Surface(animal,1.2f),7);
                        fits=GetWorld3D().DirectSpaceState.IntersectRay(ray).Count==0;
                    }
                    if(!fits)continue;
                    MoveTo(hand);b=Put(animal,hand-animal);
                    b.State.Mood="graze";b.State.Timer=60;await Step(30);
                    me.Bag["bloom"]=5;SetCamera(Face(animal-hand),0);
                    string answer=Execute(me,new Operation("offer",b.State.Id),out _);
                    if(level)meals++;else offers++;
                    if(answer==null)for(int t=0;t<60*20 && b.State.Mood=="approach";t++)await Step();
                    bool took=b.State.Trust>0 && Abs(b.Body.Position.Y-Walker.Position.Y)<1.8f && me.Bag.GetValueOrDefault("bloom")==4;
                    if(level && took)fed++;
                    else if(!level && (took || answer!=null && answer.Contains("get to you") && me.Bag["bloom"]==5))refused++;
                    else GD.Print($"NOTE  an offer from {hand} to {animal} ended with trust {b.State.Trust}, {b.State.Mood}. {answer}   ·   {seed}");
                }
            }

            async Task<(bool Hit,double Stood,float Away)> Chase(Vector2 from,Vector2 prey,int seconds){
                Clean();MoveTo(prey);
                AddHunter(new HunterState{Pos=new Point(Surface(from,.04f)),Angle=Face(prey-from)});
                await Step(2);
                var s=hunters[^1];
                s.State.Target=PlayerId;State(s,"chase");s.Remember(Walker.Position);
                int stood=0,most=0;
                float away=0;
                for(int t=0;t<60*seconds;t++){
                    await Step();
                    if(Health<100)return (true,most/60d,0);
                    away=Max(away,s.Pos.DistanceTo(from));
                    // It may look about, but not run on the spot.
                    stood=s.State.Mode=="chase" && s.State.Speed<.3f?stood+1:0;
                    most=Math.Max(most,stood);
                }
                return (false,most/60d,s.State.Mode=="chase"?0:away);
            }
            foreach(var c in climbs.Where(c=>c.Way.Count<90).Take(faces))
                foreach(var (from,prey) in new[]{(c.Foot,c.Rim),(c.Rim,c.Foot)}){
                    near++;
                    var (hit,stood,_)=await Chase(from,prey,20);
                    if(hit)caught++;else GD.Print($"NOTE  a hunter at {hunters[^1].Pos} did not get from {from} to {prey}   ·   {seed}");
                    longest=Math.Max(longest,stood);
                }
            foreach(var c in climbs.Where(c=>c.Way.Count>170).Take(faces))
                foreach(var (from,prey) in new[]{(c.Foot,c.Rim),(c.Rim,c.Foot)}){
                    far++;
                    var (hit,stood,away)=await Chase(from,prey,14);
                    if(!hit && away>6)left++;else GD.Print($"NOTE  a hunter at {hunters[^1].Pos} did not leave {prey} for good. It {(hit?"hit":hunters[^1].State.Mode)}   ·   {seed}");
                    pacing=Math.Max(pacing,stood);
                }

            // A short way must not wait for long ones that are being looked for.
            // A search ends at once on ground that isn't loaded, so stand by a long
            // way and use only what is loaded from there.
            Clean();
            var winding=climbs.Where(c=>c.Way.Count>170).ToArray();
            bool Here(Climb c)=>c.Way.All(p=>Land.Holds(Coast.TileAt(p)));
            // Short ways are found close to a ramp only, so look for more of them.
            var quickest=FindClimbs(map,40,new Random(4022),8).Concat(climbs).Where(c=>c.Way.Count<90).ToArray();
            foreach(var stand in winding){MoveTo(stand.Foot);if(quickest.Count(Here)>=2)break;}
            winding=winding.Where(Here).ToArray();
            await Step(3);
            foreach(int others in new[]{0,8,20})
                foreach(var c in quickest.Where(Here).Take(2)){
                    Footing.Quest Look(Vector2 a,Vector2 b)=>footing.Ask(new(){From=a,To=b,Room=DinoRadius,Limit=170,Near=3.1f,
                        Meets=p=>ClearStride(p,b,null,.3f),Leaves=_=>true});
                    var crowd=Enumerable.Range(0,others).Select(i=>Look(winding[i%winding.Length].Foot,winding[i%winding.Length].Rim)).ToArray();
                    await Step(2);
                    if(crowd.Count(q=>!q.Done)>=Math.Min(others,3))busy++;
                    var quick=Look(c.Foot,c.Rim);
                    int ticks=0;
                    while(!quick.Done && ticks<600){await Step();ticks++;}
                    asked++;slowest=Math.Max(slowest,ticks);
                    if(ticks>8){late++;GD.Print($"NOTE  the way from {c.Foot} to {c.Rim} took {ticks} ticks behind {others} others   ·   {seed}");}
                    foreach(var q in crowd)q.Dropped=true;
                }

            // Leave a few grazers at the foot of a face for a minute, then
            // send a hunter after one with its back to the rock.
            foreach(var c in climbs.Take(faces))
            {
                Clean();MoveTo(c.Foot-c.Up*24);
                for(int i=4,k=0;i<90 && k<3;i++){
                    var p=c.Foot+Vector2.FromAngle(i*2.4f)*(.35f*i);
                    if(map.Piece[map.Near(p)]!=1 || Abs(Level(p)-Level(c.Foot))>1.8f || Occupied(p,1.5f))continue;
                    Put(p,c.Up).State.Timer=1+k++;
                }
                var path=new float[herd.Count];
                var last=herd.Select(b=>b.Pos).ToArray();
                for(int t=0;t<60;t++){
                    await Step(60);
                    for(int i=0;i<path.Length;i++){
                        path[i]+=herd[i].Pos.DistanceTo(last[i]);last[i]=herd[i].Pos;
                        if(!OnFace(last[i]))continue;
                        standing++;
                        GD.Print($"NOTE  a grazer in the mood to {herd[i].State.Mood} is on a face at {last[i]}, {Land.CellGrade(Level(last[i].Floor()),Level(last[i].Floor()+Vector2.Right),Level(last[i].Floor()+Vector2.Down),Level(last[i].Floor()+Vector2.One)):0.00} m per metre, after {t+1} s   ·   {seed}");
                    }
                }
                grazers+=path.Length;stuck+=path.Count(d=>d<3);

                Clean();
                var hunter=c.Foot-c.Up*9;
                if(map.Piece[map.Near(hunter)]!=1)continue;
                var prey=Put(c.Foot,c.Up);
                AddHunter(new HunterState{Pos=new Point(Surface(hunter,.04f)),Angle=Face(c.Up)});
                bool hunted=false;float away=0;
                // The chase may lead past the player, who only stands there to keep the
                // animals awake. A hunter that turns on them has left the grazer, and
                // killing them would send them to the landing and the hunter to sleep.
                for(int t=0;t<60*8 && hunters[0].State.Target!=PlayerId;t++){
                    await Step();
                    hunted|=hunters[0].State.Target==prey.State.Id && hunters[0].State.Mode=="chase";
                    away=Math.Max(away,prey.Pos.DistanceTo(c.Foot));
                }
                if(!hunted)continue;
                driven++;if(away<4){cornered++;GD.Print($"NOTE  a grazer stayed at {prey.Pos} by the face   ·   {seed}");}
            }

            // Hundreds of metres over several levels at the pace of a player who
            // never stops, with a tame that has just run itself out of breath.
            {
                var way=(from low in climbs.OrderByDescending(c=>c.Way.Count) from high in climbs.OrderByDescending(c=>c.Rim.DistanceTo(low.Foot))
                    select map.Route(low.Foot,high.Rim,500)).First(path=>path!=null && Length(path)>300);
                float length=Length(way),gap=0;
                Clean();MoveTo(way[0]);await Step(3);
                var start=Enumerable.Range(4,60).Select(i=>way[0]+Vector2.FromAngle(i*2.4f)*(1.6f+i*.09f))
                    .First(q=>map.Piece[map.Near(q)]==1 && Abs(Level(q)-Level(way[0]))<1.2f);
                var b=await Companion(start);
                b.State.Energy=.02f;
                led++;shortest=Min(shortest,length);
                var walk=WalkWay(map,Walker,way);
                while(!walk.IsCompleted){await Step();gap=Max(gap,b.Pos.DistanceTo(Flat(Walker.Position)));}
                string trouble=await walk;
                behind=Max(behind,gap);
                if(trouble==null && gap<20 && await Arrives(b,5))kept++;
                else GD.Print($"NOTE  a tame led over {length:0} m from {way[0]} to {way[^1]} fell {gap:0} m behind and is at {b.Pos}. {trouble??FollowProblem(b.State.Id)}   ·   {seed}");
            }
        }
        Clean();
        Check(walks>=8*worlds && walked==walks,$"A follower goes up and down {walked} of {walks} ways between levels with its leader");
        Check(gaps>=8*worlds && closed==gaps,$"A follower on the wrong side of a face finds the way round to its leader {closed} of {gaps} times");
        Check(near>=4*worlds && caught==near,$"A hunter runs round a face to its prey in {caught} of {near} chases where the way is short");
        Check(longest<1,$"No hunter stands against a face for more than {longest:0.0} s on the way");
        Check(far>=8*worlds/3 && left==far,$"A hunter with no reasonable way gives up and walks off in {left} of {far} chases");
        Check(pacing<1,$"It decides within {pacing:0.0} s");
        Check(offers>=worlds && refused==offers,$"A wild animal across a face turns down food it can't walk to, or walks there, in {refused} of {offers} offers");
        Check(meals>=8*worlds/3 && fed==meals,$"A wild animal on the same level comes and eats in {fed} of {meals} offers beside a face");
        Check(grazers>=8*worlds && stuck==0 && standing==0,$"{grazers-stuck} of {grazers} grazers left at the foot of faces keep moving, and are seen on one {standing} times");
        Check(asked>=6*worlds && busy==asked && late==0,$"A short way is found within {slowest} ticks in {asked-late} of {asked} searches, with up to 20 long ones running");
        Check(driven>=4*worlds/3 && cornered==0,$"{driven-cornered} of {driven} grazers hunted against a face get away along it");
        Check(led==worlds && shortest>300 && kept==led,$"A tame out of breath keeps up with a walking player over {shortest:0} m or more in {kept} of {led} worlds, and is never more than {behind:0} m behind");
        await CheckAscent(sample,Check);
        return checks;
    }
}
