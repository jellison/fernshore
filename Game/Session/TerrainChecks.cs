using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

public partial class Expedition
{
    // A map of where a body of this radius can stand, with every trunk and rock
    // in place, or on bare ground. Points are half a metre apart. It reads the
    // ground a seed produces, so no tile needs to be loaded.
    sealed class WalkMap
    {
        public const float Pitch=.5f;
        public readonly Vector2 Corner;
        public readonly int Side;
        public readonly bool[] Open;
        // The component of each point, or zero. Component 1 holds the start.
        public readonly int[] Piece;
        // The ground of every tile, and what stands on it, by row. Making these
        // takes most of the time, so maps of the same land share them.
        readonly Vector2I _low;
        readonly int _tiles;
        readonly (Coast.Survey Ground,List<Vector3> Solids)[] _land;
        public (Coast.Survey Ground,List<Vector3> Solids) Tile(int i,int j)=>_land[j*_tiles+i];
        public Vector2 At(int n)=>Corner+new Vector2(n%Side,n/Side)*Pitch;
        public int Near(Vector2 p)=>Mathf.RoundToInt((p.Y-Corner.Y)/Pitch)*Side+Mathf.RoundToInt((p.X-Corner.X)/Pitch);

        public WalkMap(Coast land,Flora trees,int seed,Vector2I low,int tiles,float radius,float shore=.1f)
            :this(low,tiles,Survey(land,trees,seed,low,tiles),radius,true,shore){}
        // The same land for a body of another size, with or without what stands on it.
        public WalkMap Again(float radius,bool solids)=>new(_low,_tiles,_land,radius,solids);

        static (Coast.Survey,List<Vector3>)[] Survey(Coast land,Flora trees,int seed,Vector2I low,int tiles)
        {
            var made=new (Coast.Survey,List<Vector3>)[tiles*tiles];
            // The square round a whole land may touch the ones beside it.
            land.Await(Enumerable.Range(0,made.Length).Select(n=>((Vector2)(low+new Vector2I(n%tiles,n/tiles))+Vector2.One*.5f)*Coast.Tile),Coast.Tile);
            Parallel.For(0,made.Length,n=>
            {
                var key=low+new Vector2I(n%tiles,n/tiles);
                var ground=new Coast.Survey(land,key);
                made[n]=(ground,trees.SolidsIn(key,seed,ground));
            });
            return made;
        }

        WalkMap(Vector2I low,int tiles,(Coast.Survey Ground,List<Vector3> Solids)[] made,float radius,bool standing,float shore=.1f)
        {
            _low=low;_tiles=tiles;_land=made;
            int metres=tiles*Coast.Tile;
            Side=metres*2+1;
            Corner=(Vector2)low*Coast.Tile;
            Open=new bool[Side*Side];Piece=new int[Side*Side];
            Array.Fill(Open,true);
            void Close(Vector2 a,Vector2 b,Func<Vector2,bool> hit)
            {
                var from=((a-Corner)/Pitch).Ceil().Max(Vector2.Zero);
                var to=((b-Corner)/Pitch).Floor().Min(Vector2.One*(Side-1));
                for(int z=(int)from.Y;z<=(int)to.Y;z++)
                for(int x=(int)from.X;x<=(int)to.X;x++)
                    if(Open[z*Side+x] && hit(Corner+new Vector2(x,z)*Pitch))Open[z*Side+x]=false;
            }
            var reach=Vector2.One*radius;
            for(int j=0;j<tiles;j++)
            for(int i=0;i<tiles;i++)
            {
                var key=low+new Vector2I(i,j);
                var (ground,solids)=Tile(i,j);
                if(standing)foreach(var o in solids)
                {
                    var c=new Vector2(o.X,o.Y);
                    float r=o.Z+radius;
                    Close(c-Vector2.One*r,c+Vector2.One*r,p=>p.DistanceSquaredTo(c)<r*r);
                }
                for(int z=key.Y*Coast.Tile;z<(key.Y+1)*Coast.Tile;z++)
                for(int x=key.X*Coast.Tile;x<(key.X+1)*Coast.Tile;x++)
                {
                    var cell=new Vector2(x,z);
                    bool sea=Math.Min(Math.Min(ground[x,z],ground[x+1,z]),Math.Min(ground[x,z+1],ground[x+1,z+1]))<shore;
                    if(!sea && !ground.OnFace(x+.5f,z+.5f))continue;
                    float r=sea?.3f:radius;
                    Close(cell-Vector2.One*r,cell+Vector2.One*(1+r),p=>p.DistanceSquaredTo(p.Clamp(cell,cell+Vector2.One))<=r*r);
                }
            }
        }
        public int Flood(int start,int mark,Action<int> visit)
        {
            int count=0;
            var queue=new Queue<int>();
            void Enter(int n){if(Open[n] && Piece[n]==0){Piece[n]=mark;queue.Enqueue(n);count++;}}
            Enter(start);
            while(queue.TryDequeue(out int n))
            {
                visit?.Invoke(n);
                int x=n%Side,z=n/Side;
                if(x>0)Enter(n-1);
                if(x+1<Side)Enter(n+1);
                if(z>0)Enter(n-Side);
                if(z+1<Side)Enter(n+Side);
            }
            return count;
        }
        // Area of the largest piece nobody can reach from the start. A piece that
        // runs off the map may join the rest beyond it and does not count.
        public float LargestCutOff(Vector2 start,out Vector2 where,out float reached)
        {
            reached=Flood(Near(start),1,null)*Pitch*Pitch;
            int worst=0,mark=1;
            where=default;
            for(int n=0;n<Open.Length;n++)
            {
                if(!Open[n] || Piece[n]!=0)continue;
                bool edge=false;
                int size=Flood(n,++mark,q=>edge|=q%Side==0 || q%Side==Side-1 || q<Side || q>=Open.Length-Side);
                if(!edge && size>worst){worst=size;where=At(n);}
            }
            return worst*Pitch*Pitch;
        }
        // How far every point is from one, in steps of five along a side and seven across,
        // counted from one. Zero cannot be reached.
        public int[] Around(Vector2 from)
        {
            var far=new int[Open.Length];
            var rings=Enumerable.Range(0,8).Select(_=>new Stack<int>()).ToArray();
            int start=Near(from);
            far[start]=1;rings[1].Push(start);
            for(int at=1,idle=0;idle<rings.Length;at++,idle++)
                while(rings[at%8].TryPop(out int n))
                {
                    if(far[n]!=at)continue;
                    idle=0;
                    int x=n%Side,z=n/Side;
                    for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++)
                    {
                        if(i==0 && j==0 || x+i<0 || z+j<0 || x+i>=Side || z+j>=Side)continue;
                        int to=n+j*Side+i,cost=at+(i!=0 && j!=0?7:5);
                        if(!Open[to] || far[to]!=0 && far[to]<=cost)continue;
                        far[to]=cost;rings[cost%8].Push(to);
                    }
                }
            return far;
        }
        // The way back to where those were counted from, or null.
        public List<Vector2> Down(int[] far,Vector2 from)
        {
            int n=Near(from);
            if(far[n]==0)return null;
            var way=new List<Vector2>{At(n)};
            while(far[n]>1)
            {
                int next=n;
                for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++)
                {
                    int x=n%Side+i,z=n/Side+j;
                    if(x<0 || z<0 || x>=Side || z>=Side)continue;
                    int to=z*Side+x;
                    if(far[to]>0 && far[to]==far[n]-(i!=0 && j!=0?7:5))next=to;
                }
                n=next;way.Add(At(n));
            }
            return way;
        }
        // The shortest way between two points of one piece, or null.
        public List<Vector2> Route(Vector2 from,Vector2 to,float limit)
        {
            int start=Near(from),goal=Near(to);
            var best=new Dictionary<int,float>{[start]=0};
            var back=new Dictionary<int,int>();
            var queue=new PriorityQueue<int,float>();
            queue.Enqueue(start,0);
            while(queue.TryDequeue(out int n,out _))
            {
                if(n==goal)
                {
                    var way=new List<Vector2>();
                    for(;;n=back[n]){way.Add(At(n));if(n==start)break;}
                    way.Reverse();
                    return way;
                }
                float so=best[n];
                if(so>limit)return null;
                int x=n%Side,z=n/Side;
                for(int j=-1;j<=1;j++)
                for(int i=-1;i<=1;i++)
                {
                    if(i==0 && j==0 || x+i<0 || z+j<0 || x+i>=Side || z+j>=Side)continue;
                    int m=n+j*Side+i;
                    if(!Open[m])continue;
                    float cost=so+Pitch*(i!=0 && j!=0?1.4142f:1);
                    if(best.TryGetValue(m,out float known) && known<=cost+1e-4f)continue;
                    best[m]=cost;back[m]=n;
                    queue.Enqueue(m,cost+At(m).DistanceTo(to));
                }
            }
            return null;
        }
    }

    // The foot of a face, the rim above it, and the way round between them.
    sealed record Climb(Vector2 Foot,Vector2 Rim,Vector2 Up,List<Vector2> Way);

    List<Climb> FindClimbs(WalkMap map,int count,Random rng,float apart=45)
    {
        var climbs=new List<Climb>();
        for(int tries=0;tries<60000 && climbs.Count<count;tries++)
        {
            var p=map.Corner+new Vector2(rng.NextSingle(),rng.NextSingle())*(map.Side-1)*WalkMap.Pitch;
            if(p.DistanceTo(map.Corner+Vector2.One*(map.Side-1)*.25f)>250 || !Land.GroundAt(p.X,p.Y).OnFace(p.X,p.Y))continue;
            var up=Land.GroundAt(p.X,p.Y).Rise(p).Normalized();
            Vector2? Stand(Vector2 way){
                for(float d=1.5f;d<8;d+=.5f)if(map.Piece[map.Near(p+way*d)]==1)return map.At(map.Near(p+way*d));
                return null;
            }
            if(up==default || Stand(-up) is not {} foot || Stand(up) is not {} rim)continue;
            float rise=Land.Height(rim.X,rim.Y)-Land.Height(foot.X,foot.Y);
            if(rise<4 || climbs.Exists(c=>c.Foot.DistanceTo(foot)<apart))continue;
            if(map.Route(foot,rim,170) is {} way)climbs.Add(new(foot,rim,up,way));
        }
        return climbs;
    }

    // Steer the camera along the way with W held, as a player would.
    async Task<string> WalkWay(WalkMap map,CharacterBody3D body,List<Vector2> way)
    {
        Input.ActionPress("walk_w");
        int at=0,still=0;
        var last=Flat(body.Position);
        string stuck=null;
        for(int tick=0;tick<60*120;tick++)
        {
            var here=Flat(body.Position);
            while(at<way.Count-1 && here.DistanceTo(way[at])<.6f)at++;
            // Look ahead, but only where the straight line there is open. A long
            // line needs more samples, or it runs through a trunk between two.
            for(int k=Math.Min(at+4,way.Count-1);k>at;k--){
                int samples=Math.Max(12,Mathf.CeilToInt(here.DistanceTo(way[k])/.25f));
                if(Enumerable.Range(1,samples).All(i=>map.Open[map.Near(here.Lerp(way[k],i/(float)samples))])){at=k;break;}
            }
            if(here.DistanceTo(way[^1])<.8f)break;
            SetCamera(Face(way[at]-here),-.05f);
            await Step();
            if(tick%60!=59)continue;
            still=here.DistanceTo(last)<.25f?still+1:0;
            last=here;
            if(still>3){stuck=$"stuck at {body.Position} after {at} of {way.Count} toward {way[at]}";break;}
        }
        Input.ActionRelease("walk_w");await Step(8);
        return stuck??(Flat(body.Position).DistanceTo(way[^1])<1.6f?null:$"ran out of time at {body.Position}");
    }

    public async Task<int> CheckTerrain(bool sample=false)
    {
        if(!IsTesting)throw new InvalidOperationException();
        int checks=0;
        void Check(bool ok,string message){Expect(ok,message);checks++;}
        void MoveTo(CharacterBody3D body,Vector2 p){
            Walker.Position=Arriving(p);Walker.Velocity=Vector3.Zero;
            StreamWorld(true);
            body.Position=Surface(p,.04f);body.Velocity=Vector3.Zero;
        }

        const int tiles=18;
        WalkMap map=null;
        int ways=0;
        foreach(int seed in new[]{417,-72977,11209})
        {
            Rebuild(seed,true,"Ledger",weights:Mix(50,50));
            var center=Coast.TileAt(Land.Landing-Land.Seaward*(tiles*Coast.Tile*.5f-24));
            var low=center-Vector2I.One*(tiles/2);
            map=new WalkMap(Land,Trees,seed,low,tiles,DinoRadius);
            float cut=map.LargestCutOff(Land.Landing,out var where,out float reached);
            Check(cut<12 && reached>60000,
                $"All {reached/10000:0.0} hectares of ground around the landing can be reached with a dinosaur. The largest spot cut off is {cut:0} m²"+(cut>0?$" at {where}":"")+$"   ·   {seed}");
            // Between trunks only a dinosaur's own width is promised. The ways
            // themselves are wider, and nothing solid stands on them.
            var bare=map.Again(2,false);
            float shut=bare.LargestCutOff(Land.Landing,out where,out float open);
            int standing=0,solids=0,path=0,steep=0;
            for(int j=0;j<tiles;j++)for(int i=0;i<tiles;i++)
            {
                var key=low+new Vector2I(i,j);
                var (ground,standers)=map.Tile(i,j);
                foreach(var o in standers){solids++;if(ground.NearPath(o.X,o.Y,o.Z))standing++;}
                for(int z=key.Y*Coast.Tile;z<(key.Y+1)*Coast.Tile;z++)
                for(int x=key.X*Coast.Tile;x<(key.X+1)*Coast.Tile;x++)
                {
                    // The outermost cells of a way may lean into the face beside it.
                    if(!ground.IsPath(x,z) || !ground.IsPath(x+1,z) || !ground.IsPath(x,z+1) || !ground.IsPath(x+1,z+1))continue;
                    path++;if(ground.IsFace(x,z))steep++;
                }
            }
            Check(shut<12 && open>reached,$"The ground leaves a way at least 4 m wide to every level. The largest spot it closes off is {shut:0} m²   ·   {seed}");
            ways+=path;
            Check(path>100 && steep==0 && standing==0,
                $"{path} m² of ways between levels: {steep} m² too steep to climb, {standing} of {solids} trunks and rocks on them   ·   {seed}");

            // Rise within a short walk, over inland ground only.
            int inland=0,high=0,smooth=0,blocks=0,faces=0,cells=0;
            var area=new Rect2((Vector2)low*Coast.Tile,Vector2.One*tiles*Coast.Tile);
            for(float z=area.Position.Y+24;z<area.End.Y-24;z+=12)
            for(float x=area.Position.X+24;x<area.End.X-24;x+=12)
            {
                if(Land.WorldHeight(x,z,true)<6)continue;
                float least=99,most=-99;
                for(int i=-3;i<=3;i++)for(int j=-3;j<=3;j++){float h=Land.WorldHeight(x+i*8,z+j*8,true);least=Math.Min(least,h);most=Math.Max(most,h);}
                inland++;if(most-least>4.5f)high++;
            }
            for(int j=0;j<tiles;j++)for(int i=0;i<tiles;i++)
            {
                var ground=map.Tile(i,j).Ground;
                var middle=((Vector2)(low+new Vector2I(i,j))+Vector2.One*.5f)*Coast.Tile;
                if(ground.Height(middle.X,middle.Y)<6)continue;
                blocks++;cells+=Coast.Tile*Coast.Tile;
                int found=ground.FaceCells().Count;
                faces+=found;if(found==0)smooth++;
            }
            Check(high>inland*.5f && faces>cells*.03f,
                $"{100f*high/inland:0}% of inland spots have a rise of 4.5 m or more within 24 m, and faces cover {100f*faces/cells:0.0}% of the ground   ·   {seed}");
            Check(smooth>blocks*.12f,$"{100f*smooth/blocks:0}% of inland tiles have no face at all   ·   {seed}");
        }

        Check(ways>1200,$"The three windows have {ways} m² of ways between levels to look at");

        // The window above cannot see a ledge whose only way up starts outside it. Take
        // the whole land once with everything that stands on it, and wade where one can.
        // CheckRamps does the same without trunks and rocks, for more lands.
        if(!sample)
        {
            var all=Land.Bounds(Land.Home);
            var low=Coast.TileAt(all.Position);
            var whole=new WalkMap(Land,Trees,Seed,low,all.Size.X/Coast.Tile+1,DinoRadius,-.45f);
            float cut=whole.LargestCutOff(Land.Landing,out var where,out float reached);
            Check(cut<12 && reached>3e6f,$"With every trunk and rock in place a dinosaur gets to all {reached/10000:0} hectares of a whole land. The largest spot cut off is {cut:0} m²{(cut>0?$" at {where}":"")}   ·   {Seed}");
        }

        // Find real climbs: the foot of a face, the rim above it, and the way
        // round between the two. The player has to manage it with ordinary input.
        SetPause(false);
        ClearPopulation();
        foreach(var b in herd.ToArray())RemoveBeast(b);
        foreach(var s in hunters.ToArray())RemoveHunter(s);
        for(int z=-12;z<=12;z++)for(int x=-12;x<=12;x++)regions[new(x,z)]=new RegionState{At=new(x,z)};
        var climbs=FindClimbs(map,12,new Random(4021));
        var rng=new Random(77);
        Check(climbs.Count==12,$"{climbs.Count} faces of 4 m or more each have a way round within 170 m. The longest is {climbs.Max(c=>c.Way.Count)*.5f:0} m or more");

        // The chase camera, with a trunk at the player's back.
        shoulder=true;
        int close=0,trunks=0;
        foreach(var c in climbs.Take(sample?6:12))
        {
            MoveTo(Walker,c.Foot-c.Up*.6f);await Step(4);
            Trees.NearbyTrees(Walker.Position,24,nearbyTrees);
            foreach(long id in nearbyTrees.ToArray())
            {
                var trunk=Flat(Trees.TreePose(id).Origin);
                var look=Basis.FromEuler(new(0,1.3f*trunks,0));
                // Just behind the shoulder that the camera looks over.
                var p=trunk-Flat(look.X*.54f+look.Z*.95f);
                if(!Land.SolidGround(p.X,p.Y,2.5f) || Trees.Blocked(p.X,p.Y,.4f))continue;
                MoveTo(Walker,p);SetCamera(1.3f*trunks,-.1f);await Step(30);SetView(true);
                trunks++;if(Camera.Position.DistanceTo(Walker.Position+Vector3.Up*1.65f)<3 || !traveler.Visible)close++;
                break;
            }
        }
        Check(trunks>=(sample?3:6) && close==0,$"With a trunk behind the right shoulder the camera moves aside and shows the player. {trunks} trunks, {close} blocked views");
        shoulder=false;

        var tried=climbs.Take(sample?4:12).ToList();
        // Run straight at the face and keep jumping. Returns the height gained.
        int leaps=0;float fastest=0;
        async Task<float> Charge(CharacterBody3D body,Vector2 up,bool leap)
        {
            float from=body.Position.Y,top=from;
            var heading=up;
            Input.ActionPress("walk_w");Input.ActionPress("run");
            for(int tick=0;tick<240;tick++)
            {
                // Sweep a little to both sides, looking for a line that goes.
                SetCamera(Face(heading.Rotated(.5f*MathF.Sin(tick*.045f))),-.05f);
                if(leap && tick%20==10)Tap(Key.Space);
                bool grounded=body.IsOnFloor();
                await Step();
                if(grounded && body.Velocity.Y>4)leaps++;
                fastest=Math.Max(fastest,Flat(body.Velocity).Length());
                if(body.IsOnFloor())top=Math.Max(top,body.Position.Y);
            }
            Input.ActionRelease("walk_w");Input.ActionRelease("run");await Step(30);
            return top-from;
        }

        async Task Drive(CharacterBody3D body,string who,bool leap)
        {
            int up=0,down=0,held=0;
            leaps=0;fastest=0;
            float highest=0;
            var trouble=new List<string>();
            foreach(var c in tried)
            {
                Stamina=1;
                MoveTo(body,c.Foot);await Step(6);
                if(await WalkWay(map,body,c.Way) is {} problem)trouble.Add(problem);else up++;
                if(await WalkWay(map,body,Enumerable.Reverse(c.Way).ToList()) is {} other)trouble.Add("down: "+other);else down++;
                MoveTo(body,c.Foot);await Step(6);
                Stamina=1;
                float rise=Land.Height(c.Rim.X,c.Rim.Y)-Land.Height(c.Foot.X,c.Foot.Y);
                float gain=await Charge(body,c.Up,leap);
                highest=Math.Max(highest,gain/rise);
                if(gain<rise*.75f)held++;else trouble.Add($"climbed {gain:0.0} of {rise:0.0} m from {c.Foot} toward {c.Up}, now at {body.Position}");
            }
            foreach(var t in trouble)GD.Print("NOTE  "+who+" "+t);
            Check(up==tried.Count && down==tried.Count,$"{who} gets up {up} and down {down} of {tried.Count} ways between levels");
            Check(fastest>5 && (!leap || leaps>=tried.Count*3),$"{who} hits the faces at up to {fastest:0.0} m/s with {leaps} jumps");
            Check(held==tried.Count,$"{who} running{(leap?" and jumping":"")} at {tried.Count} faces never gets up one. {held} held, and the best try reached {highest*100:0}%");
        }
        await Drive(Walker,"A player on foot",true);

        MoveTo(Walker,climbs[0].Foot);
        AddBeast(NewGrazer(climbs[0].Foot+climbs[0].Up.Orthogonal()*.1f,0,0,rng));
        var mount=herd[^1];
        FinishTame(mount,"Contented");
        mount.State.Pack.Gear="saddle";
        Walker.Position=Surface(mount.Pos,.04f)+Vector3.Right*1.9f;
        Check(Execute(me,new Operation("mount",mount.State.Id),out _)==null && Mounted,"A saddled Parasaur carries the player at the foot of a face");
        await Drive(mount.Body,"A ridden Parasaur",false);
        return checks;
    }
}
