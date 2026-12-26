using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

// PROTOTYPE. Leads a tame up the mountain in a real saved world, leaves it below a
// cliff, and sees what a hunter does there. --peaks-lead=go, then --peaks-lead=check
// in the same world. PEAKS_ROUTE is the way to walk. The tame is given, not tamed.
public partial class Expedition
{
    internal async void PeaksLead(string stage)
    {
        try
        {
            string note=Path.Combine(OS.GetEnvironment("FERNSHORE_SHOTS"),"lead.txt");
            var way=File.ReadAllText(OS.GetEnvironment("PEAKS_ROUTE")).Split(';').Select(t=>{var q=t.Split(',').Select(v=>float.Parse(v,CultureInfo.InvariantCulture)).ToArray();return new Vector2(q[0],q[1]);}).ToArray();
            await Step(60);SetPause(false);
            // Wild hunters come by and pull the tame down, which would hide what is asked here.
            bool calm=OS.GetEnvironment("PEAKS_WILD")=="";
            async Task Tick(int n=1){for(int i=0;i<n;i++){await Step();me.Hp=100;if(calm)foreach(var s in hunters.ToArray())RemoveHunter(s);}}
            string At(Vector3 p)=>$"({p.X:0.0},{p.Z:0.0}) {p.Y:0.0} m";
            async Task Watch(string name,Func<CharacterBody3D> body,Func<string> state,int seconds)
            {
                // Path against distance shows pacing, the turns show jitter.
                var from=body().Position;var last=from;float path=0,jump=0,low=from.Y,high=from.Y;int turns=0,pushing=0,changes=0;string was=null;
                var heading=Vector2.Zero;var spot=new List<Vector3>();
                for(int t=0;t<60*seconds;t++)
                {
                    await Tick();
                    if(body() is not {} b || !IsInstanceValid(b)){GD.Print($"LEAD {name}: GONE after {t/60f:0.0} s");return;}
                    var p=b.Position;float d=p.DistanceTo(last);path+=d;jump=Mathf.Max(jump,d);low=Mathf.Min(low,p.Y);high=Mathf.Max(high,p.Y);last=p;
                    var v=Flat(b.Velocity);var real=Flat(b.GetRealVelocity());
                    if(v.Length()>1){if(real.Length()<.25f*v.Length())pushing++;if(heading.Dot(v.Normalized())<-.3f)turns++;heading=v.Normalized();}
                    string now=state();string said=now?.Split("says")[0];
                    if(now!=was)changes++;
                    if(said!=was?.Split("says")[0] || now!=was && changes<5){GD.Print($"LEAD   {name} {t/60f:0.0} s: {now} at {At(p)}, {p.DistanceTo(Walker.Position):0.0} m from the player");}
                    was=now;if(t%60==0)spot.Add(p);
                }
                var end=spot.TakeLast(20).ToArray();
                GD.Print($"LEAD {name}: over {seconds} s from {At(from)} to {At(last)}, path {path:0.0} m, between {low:0.0} and {high:0.0} m, largest step {jump:0.00} m a tick, {turns} sharp turns, pushing without moving {pushing/60f:0.0} s, in the last {end.Length} s it kept within {end.Max(a=>a.DistanceTo(end[^1])):0.0} m, its state or message changed {changes-1} times, on a face {Land.GroundAt(last.X,last.Z).OnFace(last.X,last.Z)}");
            }
            // Up with F3 and Space, over with W, down with F3.
            async Task FlyTo(Vector2 to)
            {
                Tap(FlightKey);await Step(2);
                if(!Flying)GD.Print("LEAD could not take off: "+Notice);
                float top=Mathf.Max(Walker.Position.Y,Land.GroundAndWay((int)to.X,(int)to.Y,out _))+14;
                Input.ActionPress("flight_up");for(int t=0;t<900 && Walker.Position.Y<top;t++)await Tick();Input.ActionRelease("flight_up");
                Input.ActionPress("walk_w");
                for(int t=0;t<1800 && Flat(Walker.Position).DistanceTo(to)>.6f;t++){SetCamera(Face(to-Flat(Walker.Position)),0);await Tick();}
                Input.ActionRelease("walk_w");await Step(2);Tap(FlightKey);await Step(30);
                GD.Print($"LEAD flew to {At(Walker.Position)}{(Flying?", STILL FLYING "+Notice:"")}");
            }
            // On foot along points, telling how far behind the tame falls.
            async Task Along(Vector2[] points,string name,Func<CharacterBody3D> body,Func<string> trouble,bool run)
            {
                int next=0,since=0,ticks=0,far=0,troubled=0,waits=0,waited=0,longest=0;float most=0,walked=0;var last=Flat(Walker.Position);string was=null;double began=Seconds;var worst=Vector3.Zero;
                Input.ActionPress("walk_w");if(run)Input.ActionPress("run");
                while(next<points.Length)
                {
                    await Tick();ticks++;
                    var at=Flat(Walker.Position);walked+=at.DistanceTo(last);last=at;
                    while(next<points.Length && at.DistanceTo(points[next])<2.2f){next++;since=ticks;}
                    if(next<points.Length)SetCamera(Face(points[next]-at),-.05f);
                    // PEAKS_WAIT=1 stops for a tame that falls behind, as somebody leading it would.
                    if(OS.GetEnvironment("PEAKS_WAIT")!="" && body().Position.DistanceTo(Walker.Position)>9)
                    {
                        Input.ActionRelease("walk_w");Input.ActionRelease("run");int t=0;var from=body().Position;waits++;
                        while(t<60*90 && body().Position.DistanceTo(Walker.Position)>4.5f){await Tick();t++;}
                        waited+=t;ticks+=t;since+=t;longest=Math.Max(longest,t);
                        if(t>=60*90){GD.Print($"LEAD {name}: waited in vain at {At(Walker.Position)}, the tame at {At(body().Position)}, says {trouble()}");break;}
                        if(t>600)GD.Print($"LEAD   {name}: waited {t/60} s at {At(Walker.Position)} for the tame from {At(from)}");
                        Input.ActionPress("walk_w");if(run)Input.ActionPress("run");
                    }
                    if(ticks-since==600)jump=true;
                    if(ticks-since>1200){GD.Print($"LEAD {name}: the PLAYER is stuck at {At(Walker.Position)}");break;}
                    float gap=body().Position.DistanceTo(Walker.Position);
                    if(gap>most){most=gap;worst=body().Position;}
                    if(gap>10)far++;
                    if(gap>10 && ticks%600==0)GD.Print($"LEAD   {name}: {gap:0} m behind at {At(body().Position)}, moving {body().GetRealVelocity().Length():0.0} m/s, the player at {At(Walker.Position)} moving {Walker.GetRealVelocity().Length():0.0} m/s");
                    string now=trouble();if(now!=null)troubled++;
                    if(now!=was){if(now!=null)GD.Print($"LEAD   {name}: \"{now}\" with the tame at {At(body().Position)}, {gap:0.0} m behind");was=now;}
                }
                Input.ActionRelease("walk_w");Input.ActionRelease("run");
                await Tick(300);
                GD.Print($"LEAD {name}: {walked:0} m in {Seconds-began-5:0} s, the tame at most {most:0.0} m away (at {At(worst)}), over 10 m for {100f*far/ticks:0.0} % of the time, in trouble {troubled/60f:0.0} s, waited {waits} times, {waited/60} s in all, {longest/60} s at most. Five seconds after stopping: player {At(Walker.Position)}, tame {At(body().Position)}, {body().Position.DistanceTo(Walker.Position):0.0} m apart");
            }
            async Task Set(Vector2 at){Walker.Position=Surface(at,.05f);Walker.Velocity=Vector3.Zero;StreamWorld(true);me.Hp=100;await Step(20);}
            Beast Tame(string id)=>herd.Find(b=>b.State.Id==id);
            string Mood(string id)=>Tame(id) is {} b?$"{b.State.Mood}, leader {(b.State.Leader==PlayerId?"the player":b.State.Leader??"none")}, says \"{FollowProblem(id)}\"{(InjuryOf(id) is {} w?", "+w.Stage+(w.Down?" and down":""):"")}":"not there";
            // Some 60 m on the same level, straight on where that is open.
            Vector2[] Ledge(Vector2 at)
            {
                var best=new List<Vector2>();
                for(int k=0;k<24;k++)
                {
                    var here=at;float aim=k*Mathf.Tau/24;var steps=new List<Vector2>();
                    while(steps.Count<20)
                    {
                        bool on=false;
                        foreach(float turn in new[]{0,.3f,-.3f,.6f,-.6f,.9f,-.9f})
                        {
                            var q=here+Vector2.FromAngle(aim+turn)*3;
                            if(Trees.Blocked(q.X,q.Y,1.4f) || Mathf.Abs(Land.Height(q.X,q.Y)-Land.Height(here.X,here.Y))>1 || Land.Steep(q,1.6f,.7f))continue;
                            here=q;aim+=turn;on=true;break;
                        }
                        if(!on)break;
                        steps.Add(here);
                    }
                    if(steps.Count>best.Count)best=steps;
                }
                return best.ToArray();
            }
            // From near the tame along its own ledge and back.
            async Task Rejoin(string id,Vector2 ledge,string name)
            {
                await FlyTo(ledge);
                await Watch(name+", the player back beside it",()=>Tame(id)?.Body,()=>Mood(id),12);
                await Along(Ledge(ledge),name+", led on",()=>Tame(id).Body,()=>FollowProblem(id),false);
            }

            float Rise(Vector2 p)=>Land.GroundAndWay((int)p.X,(int)p.Y,out _);
            // Cliffs far from any ramp: one low, one in the middle, one high.
            List<(Vector2 Low,Vector2 High,float Far)> Places()
            {
                var ramps=Land.Ramps(false).ToArray();
                float ToRamp(Vector2 p)=>ramps.Min(r=>Mathf.Min(r.Low.DistanceTo(p),r.High.DistanceTo(p)));
                bool Flat5(Vector2 p)=>Enumerable.Range(0,8).All(k=>Mathf.Abs(Rise(p+Vector2.FromAngle(k*.785f)*3)-Rise(p))<1.2f);
                var spots=new List<(Vector2 Low,Vector2 High,float Far)>();
                for(int z=-100;z<2900;z+=20)for(int x=-600;x<3100;x+=20)
                {
                    var foot=new Vector2(x,z);float base_=Rise(foot);
                    if(base_<20 || ToRamp(foot) is <200 or >600 || !Flat5(foot))continue;
                    for(int k=0;k<8;k++)foreach(int d in new[]{14,18,22})
                    {
                        var up=foot+Vector2.FromAngle(k*Mathf.Pi/4)*d;
                        if(Rise(up)-base_ is >8 and <18 && Flat5(up))spots.Add((foot,up,ToRamp((foot+up)*.5f)));
                    }
                }
                var chosen=new List<(Vector2 Low,Vector2 High,float Far)>();
                foreach(float level in new[]{60f,180f,320f})
                    if(spots.Where(s=>Mathf.Abs(Rise(s.Low)-level)<40).OrderByDescending(s=>s.Far).ThenBy(s=>s.Low.X).Take(1).ToArray() is {Length:1} one)chosen.Add(one[0]);
                return chosen;
            }
            if(stage=="check")
            {
                var was=File.ReadAllText(note).Split('|');string id=was[0];
                GD.Print($"LEAD reopened with the player at {At(Walker.Position)}. Before the save the tame was at {was[1]}; now {(Tame(id) is {} b?$"at {At(b.Body.Position)}, {Mood(id)}":"MISSING")}, {herd.Count(x=>x.State.Id==id)} of it");
                if(Tame(id)==null){RequestExit(1);return;}
                await Watch("after reopening",()=>Tame(id)?.Body,()=>Mood(id),40);
                var l=was[2].Split(',').Select(float.Parse).ToArray();
                await Rejoin(id,new(l[0],l[1]),"after reopening");
                // One hunter in the same spots, the tame is not kept away from it.
                foreach(var (low,high,_) in Places())
                {
                    string name=$"hunter below {Rise(high):0} m at ({low.X:0},{low.Y:0})";
                    foreach(var s in hunters.ToArray())RemoveHunter(s);
                    await Set(high);
                    var h=AddHunter(new HunterState{Pos=new Point(Surface(low,.05f)),Angle=Face(high-low)});
                    h.State.Target=PlayerId;State(h,"chase");h.Remember(Walker.Position);
                    calm=false;await Watch(name,()=>hunters.Contains(h)?h.Body:null,()=>h.State.Mode,60);
                    RemoveHunter(h);calm=OS.GetEnvironment("PEAKS_WILD")=="";
                }
                RequestExit(0);return;
            }

            // Leading, along ledges and up every ramp to the summit.
            int begin=(int)(Setting("PEAKS_FROM",1320)/4.6f);
            await Set(way[begin]);
            var beside=Enumerable.Range(3,60).Select(i=>way[begin]+Vector2.FromAngle(i*2.4f)*(1.8f+i*.09f)).First(q=>!Trees.Blocked(q.X,q.Y,1.3f) && Mathf.Abs(Land.Height(q.X,q.Y)-Walker.Position.Y)<1);
            var given=AddBeast(NewGrazer(beside,0,0,new Random(5)));
            string mine=given.State.Id;FinishTame(given,"Contented");given.State.Leader=PlayerId;given.State.Mood="follow";
            await Step(60);
            CharacterBody3D Body()=>Tame(mine)?.Body;
            int run=(int)(Setting("PEAKS_RUN",2400)/4.6f);
            await Along(way[begin..run],"walking from "+At(Walker.Position),Body,()=>FollowProblem(mine),false);
            await Along(way[run..],"walking from "+At(Walker.Position),Body,()=>FollowProblem(mine),false);
            await Set(way[run]);Body().Position=Surface(way[run-1],.05f);Tame(mine).State.Pos=new(Body().Position);await Tick(60);
            await Along(way[run..],"running from "+At(Walker.Position),Body,()=>FollowProblem(mine),true);
            {
                int t=0;while(t<60*180 && Body().Position.DistanceTo(Walker.Position)>5){await Tick();t++;}
                GD.Print($"LEAD the player waits on the summit: the tame is {Body().Position.DistanceTo(Walker.Position):0.0} m away after {t/60} s more");
            }

            var chosen=Places();
            foreach(var (low,high,far) in chosen)
            {
                string name=$"below {Rise(high):0} m at ({low.X:0},{low.Y:0})";
                GD.Print($"LEAD place {name}: the cliff is {Rise(high)-Rise(low):0.0} m high, the nearest ramp {far:0} m away in a straight line");
                await Set(low);
                var b=Tame(mine);
                if(b==null){GD.Print("LEAD the tame is not there any more");break;}
                b.Body.Position=Surface(low+(low-high).Normalized()*3.4f,.05f);b.State.Pos=new(b.Body.Position);await Step(60);
                await FlyTo(high);
                await Watch(name+", left below",Body,()=>Mood(mine),90);
                // Walk about up there as well, which asks for the way again.
                foreach(var way2 in new[]{high-low,low-high}){SetCamera(Face(way2),0);Input.ActionPress("walk_w");await Tick(75);Input.ActionRelease("walk_w");await Tick(20);}
                await Watch(name+", the player walked about above",Body,()=>Mood(mine),40);
                await Rejoin(mine,low,name);
            }
            // Leave it below a cliff once more, and save there.
            var (lo,hi,_)=chosen[^1];
            await Set(lo);var left=Tame(mine);
            left.Body.Position=Surface(lo+(lo-hi).Normalized()*3.4f,.05f);left.State.Pos=new(left.Body.Position);await Step(60);
            await FlyTo(hi);await Tick(60*40);
            Tap(Key.F5);await Step(5);
            File.WriteAllText(note,$"{mine}|{At(Tame(mine).Body.Position)}, {Mood(mine)}|{lo.X},{lo.Y}");
            GD.Print($"LEAD save: {SaveStatus}, the tame at {At(Tame(mine).Body.Position)}, {Mood(mine)}");
            RequestExit(0);
        }
        catch(Exception e){GD.PrintErr("LEAD failed: "+e);RequestExit(1);}
    }
}
