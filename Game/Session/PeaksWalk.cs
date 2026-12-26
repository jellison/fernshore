using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

// PROTOTYPE. Whether the mountain can be climbed, measured on every metre of the
// home continent with the trunks and rocks that stand on it.
public partial class Expedition
{
    internal void PeaksWalk(string folder)
    {
        int seed=(int)Setting("PEAKS_SEED",11209);
        Rebuild(seed,true,"Peaks");
        var clock=System.Diagnostics.Stopwatch.StartNew();
        int left=(int)Setting("PEAKS_LEFT",-26)*32,top=(int)Setting("PEAKS_TOP",-10)*32,across=(int)Setting("PEAKS_WIDE",136),down=(int)Setting("PEAKS_DEEP",122);
        int wide=across*32,deep=down*32,total=wide*deep;
        float body=Setting("PEAKS_BODY",1.16f);
        // PEAKS_GRID is x,z,half,step. Heights in metres.
        if(OS.GetEnvironment("PEAKS_GRID") is {Length:>0} grid)
        {
            var g=grid.Split(',').Select(int.Parse).ToArray();
            for(int z=g[1]-g[2];z<=g[1]+g[2];z+=g[3])
                GD.Print("GRID "+z+": "+string.Join(" ",Enumerable.Range(0,2*g[2]/g[3]+1).Select(n=>{float h=Land.GroundAndWay(g[0]-g[2]+n*g[3],z,out bool way);return $"{h:0.0}"+(way?"*":"");})));
            return;
        }
        if(OS.GetEnvironment("PEAKS_RAMPS")!=""){foreach(var told in Land.RampReport().Split('\n'))GD.Print("RAMPS "+told);return;}
        // PEAKS_SAME: the same ground reached from different sides. Every round starts with
        // nothing worked out, so a different tile asks for the ramps first each time.
        if(OS.GetEnvironment("PEAKS_SAME")!="")
        {
            const int size=28;var middle=new Vector2I(24,36);
            var all=(from z in Enumerable.Range(0,size) from x in Enumerable.Range(0,size) select new Vector2I(middle.X-size/2+x,middle.Y-size/2+z)).ToArray();
            var rounds=new (string Name,Vector2I[] Order,bool Together)[]{
                ("from the west",all.OrderBy(k=>k.X).ThenBy(k=>k.Y).ToArray(),false),
                ("from the east",all.OrderByDescending(k=>k.X).ThenByDescending(k=>k.Y).ToArray(),false),
                ("from the north",all.OrderBy(k=>k.Y).ThenByDescending(k=>k.X).ToArray(),false),
                ("from the south",all.OrderByDescending(k=>k.Y).ThenBy(k=>k.X).ToArray(),false),
                ("dropped on the summit",all.OrderBy(k=>(k-middle).LengthSquared()).ThenBy(k=>k.X).ThenBy(k=>k.Y).ToArray(),false),
                ("in no order, on all cores",all.OrderBy(k=>k.X*7919%101+k.Y*104729%97).ToArray(),true),
                ("a far land first, then from the west",all.OrderBy(k=>k.X).ThenBy(k=>k.Y).ToArray(),false)};
            ulong[] known=null;string ramps=null;
            foreach(var (name,order,together) in rounds)
            {
                Rebuild(seed,true,"Peaks");
                if(name.StartsWith("a far"))for(int n=0;n<9;n++)_=new Coast.Survey(Land,new(150+n,20));
                var made=new Dictionary<Vector2I,ulong>();int solid=0;
                ulong Make(Vector2I key)
                {
                    ulong print=14695981039346656037;var land=new Coast.Survey(Land,key);
                    void Add(uint v)=>print=(print^v)*1099511628211;
                    for(int z=0;z<=32;z++)for(int x=0;x<=32;x++)
                    {
                        Add((uint)BitConverter.SingleToInt32Bits(land[key.X*32+x,key.Y*32+z]));
                        Add(land.IsPath(key.X*32+x,key.Y*32+z)?1u:0);
                    }
                    var stand=Trees.SolidsIn(key,seed,land);System.Threading.Interlocked.Add(ref solid,stand.Count);
                    foreach(var o in stand){Add((uint)BitConverter.SingleToInt32Bits(o.X));Add((uint)BitConverter.SingleToInt32Bits(o.Y));Add((uint)BitConverter.SingleToInt32Bits(o.Z));}
                    return print;
                }
                if(together)Parallel.ForEach(order,key=>{ulong print=Make(key);lock(made)made[key]=print;});
                else foreach(var key in order)made[key]=Make(key);
                var prints=all.Select(k=>made[k]).ToArray();known??=prints;ramps??=Land.RampPrint();
                GD.Print($"SAME {name}: {prints.Where((v,n)=>v==known[n]).Count()} of {prints.Length} tiles the same, {solid} trees and rocks, ramps {(ramps==Land.RampPrint()?"the same":"DIFFERENT")}");
            }
            return;
        }
        // PEAKS_MAP is x,z,wide,deep,metres a point. The ground from above with its ramps:
        // orange for the first to an area, blue for a second.
        if(OS.GetEnvironment("PEAKS_MAP") is {Length:>0} plan)
        {
            var g=plan.Split(',').Select(float.Parse).ToArray();int w=(int)(g[2]/g[4]),h=(int)(g[3]/g[4]);
            var high=new float[(w+1)*(h+1)];
            Parallel.For(0,h+1,j=>{for(int i=0;i<=w;i++)high[j*(w+1)+i]=Land.GroundAndWay((int)(g[0]+i*g[4]),(int)(g[1]+j*g[4]),out _);});
            using var sheet=Image.CreateEmpty(w,h,false,Image.Format.Rgb8);
            for(int j=0;j<h;j++)for(int i=0;i<w;i++)
            {
                int n=j*(w+1)+i;float tall=high[n],dx=(high[n+1]-tall)/g[4],dz=(high[n+w+1]-tall)/g[4],steep=MathF.Sqrt(dx*dx+dz*dz);
                var c=tall<0?new Color(.35f,.5f,.62f):new Color(.50f,.60f,.42f).Lerp(new Color(.86f,.86f,.76f),Math.Clamp(tall/450,0,1));
                if(tall>=0 && steep>Coast.Climbable)c=new Color(.23f,.22f,.23f);
                float lit=tall<0?1:Math.Clamp(1+.5f*(dx+dz),.6f,1.3f);
                sheet.SetPixel(i,j,new(c.R*lit,c.G*lit,c.B*lit));
            }
            int count=0;
            var pieces=Land.Ramps(!Coast.Sparse).SelectMany(r=>
                Land.ShelfLines.FirstOrDefault(l=>l[0]==r.Low && l[^1]==r.High) is {} line && Coast.Sparse?
                Enumerable.Range(1,line.Length-1).Select(n=>(line[n-1],line[n],r.Second,n==1)):new[]{(r.Low,r.High,r.Second,true)});
            foreach(var (from,to,second,begins) in pieces)
            {
                if(begins)count++;
                var c=second?new Color(.15f,.45f,1):new Color(1,.42f,.05f);
                float far=from.DistanceTo(to);int thick=Math.Max(1,(int)((g[4]<2?3.5f:6.5f)/g[4]));
                for(float d=0;d<=far;d+=g[4]*.5f)
                {
                    var q=from.Lerp(to,d/far);int x=(int)((q.X-g[0])/g[4]),z=(int)((q.Y-g[1])/g[4]);
                    for(int b=-thick;b<=thick;b++)for(int a=-thick;a<=thick;a++)if(a*a+b*b<=thick*thick+1 && x+a>=0 && z+b>=0 && x+a<w && z+b<h)sheet.SetPixel(x+a,z+b,c);
                }
            }
            sheet.SavePng(Path.Combine(folder,$"plan-{(Coast.Sparse?"after":"before")}.png"));GD.Print($"MAP {count} ramps");
            return;
        }
        // PEAKS_TREES: how many trees a hectare has at each height, and whether the distant
        // ones are the same.
        if(OS.GetEnvironment("PEAKS_TREES")!="")
        {
            var keys=Enumerable.Range(0,60).SelectMany(a=>Enumerable.Range(0,50).Select(b=>new Vector2I(a*2-20,b*2-6))).ToArray();
            var found=new (int Near,int Far,float High)[keys.Length];
            Parallel.For(0,keys.Length,n=>found[n]=Trees.Compare(keys[n],Seed,Land,OS.GetEnvironment("PEAKS_TREES")=="exact"));
            foreach(var (lo,hi) in new[]{(2f,35f),(35f,100f),(100f,200f),(200f,300f),(300f,400f),(400f,900f)})
            {
                var some=found.Where(f=>f.High>=lo && f.High<hi).ToArray();if(some.Length==0)continue;
                int near=some.Sum(f=>System.Numerics.BitOperations.PopCount((uint)f.Near)),far=some.Sum(f=>System.Numerics.BitOperations.PopCount((uint)f.Far)),both=some.Sum(f=>System.Numerics.BitOperations.PopCount((uint)(f.Near&f.Far)));
                GD.Print($"TREES {lo:0} to {hi:0} m: {some.Length} tiles, {near/(some.Length*.1024f):0} trees a hectare, {far} from afar, {near} near, {both} the same; tiles without {some.Count(f=>f.Near==0)}, with 12 or more {some.Count(f=>System.Numerics.BitOperations.PopCount((uint)f.Near)>=12)}");
            }
            return;
        }
        if(OS.GetEnvironment("PEAKS_AT") is {Length:>0} asked)
        {
            foreach(var q in asked.Split(';').Select(t=>t.Split(',').Select(float.Parse).ToArray()))GD.Print("AT "+Land.About(new(q[0],q[1])));
            return;
        }
        // PEAKS_COST: a fingerprint of the ground, and what a tile costs on one thread.
        if(OS.GetEnvironment("PEAKS_COST")!="")
        {
            var first=System.Diagnostics.Stopwatch.StartNew();
            _=new Coast.Survey(Land,new(30,30));
            GD.Print($"COST first tile {first.Elapsed.TotalMilliseconds:0} ms");
            foreach(var (name,ox,oz) in new[]{("lowland",2,2),("mid mountain",20,24),("summit",20,36),("far side",50,40)})
            {
                ulong print=14695981039346656037;first.Restart();
                for(int b=0;b<8;b++)for(int a=0;a<8;a++)
                {
                    var land=new Coast.Survey(Land,new(ox+a,oz+b));
                    for(int z=0;z<32;z++)for(int x=0;x<32;x++)
                    {
                        int wx=(ox+a)*32+x,wz=(oz+b)*32+z;
                        print=(print^(uint)BitConverter.SingleToInt32Bits(land[wx,wz]))*1099511628211;
                        if(land.IsPath(wx,wz))print=(print^77)*1099511628211;
                    }
                }
                GD.Print($"COST {name}: {first.Elapsed.TotalMilliseconds/64:0.00} ms a tile, fingerprint {print:x16}");
            }
            return;
        }
        // PEAKS_HIGHER is x,z,reach,least. Every height of that much or more within reach,
        // and whether an eye at x,z has a clear line to it.
        if(OS.GetEnvironment("PEAKS_HIGHER") is {Length:>0} higher)
        {
            var g=higher.Split(',').Select(int.Parse).ToArray();const int step=16;int side=2*g[2]/step+1;
            var high=new float[side*side];
            Parallel.For(0,side,j=>{for(int i=0;i<side;i++)high[j*side+i]=Land.GroundAndWay(g[0]-g[2]+i*step,g[1]-g[2]+j*step,out _);});
            float eye=Land.GroundAndWay(g[0],g[1],out _)+1.65f;var told=new List<Vector2>();
            foreach(int n in Enumerable.Range(0,high.Length).Where(n=>high[n]>=g[3]).OrderByDescending(n=>high[n]))
            {
                var at=new Vector2(g[0]-g[2]+n%side*step,g[1]-g[2]+n/side*step);
                if(told.Any(t=>t.DistanceTo(at)<260))continue;
                told.Add(at);var from=new Vector2(g[0],g[1]);float far=from.DistanceTo(at);bool clear=true;
                for(float d=30;d<far-40 && clear;d+=12)
                {
                    var q=from.Lerp(at,d/far);
                    clear=Land.GroundAndWay((int)q.X,(int)q.Y,out _)<Mathf.Lerp(eye,high[n]+1,d/far);
                }
                GD.Print($"HIGHER {high[n]:0.0} m at ({at.X},{at.Y}), {far:0} m away, {(clear?"in view":"hidden")}");
            }
            GD.Print($"HIGHER done, {told.Count} heights of {g[3]} m or more, eye at {eye:0.0} m, {clock.ElapsedMilliseconds} ms");
            return;
        }
        bool solids=OS.GetEnvironment("PEAKS_BARE")=="";
        var y=new float[total];var kind=new byte[total]; // 1 water, 2 face, 4 solid, 8 way, 16 too near
        // The ground, a tile at a time, exactly as it is built.
        Parallel.For(0,across*down,t=>{
            var key=new Vector2I(left/32+t%across,top/32+t/across);
            var land=new Coast.Survey(Land,key);
            int ox=t%across*32,oz=t/across*32;
            for(int j=0;j<32;j++)for(int i=0;i<32;i++)
            {
                int n=(oz+j)*wide+ox+i,x=left+ox+i,z=top+oz+j;
                y[n]=land[x,z];
                byte k=0;
                if(y[n]<.05f)k|=1;
                if(land.IsFace(x,z))k|=2;
                if(land.IsPath(x,z))k|=8;
                kind[n]|=k;
            }
        });
        GD.Print("WALK "+Land.OverSteep(45)+Land.Summits(45));
        if(OS.GetEnvironment("PEAKS_EDGES")!="")return;
        GD.Print($"WALK ground {clock.ElapsedMilliseconds} ms");
        var rocks=new List<Vector3>[across*down];int astride=0;
        if(solids)Parallel.For(0,across*down,t=>{
            var key=new Vector2I(left/32+t%across,top/32+t/across);
            var land=new Coast.Survey(Land,key);
            if(land[key.X*32+16,key.Y*32+16]<-3){rocks[t]=new();return;}
            rocks[t]=Trees.SolidsIn(key,seed,land);
            foreach(var o in rocks[t])if(land.NearPath(o.X,o.Y,o.Z))lock(rocks){astride++;if(astride<=8)GD.Print($"WALK solid on a way at ({o.X:0},{o.Y:0}) radius {o.Z:0.0}");}
        });
        GD.Print($"WALK solids {clock.ElapsedMilliseconds} ms, {astride} of {rocks.Sum(r=>r?.Count ?? 0)} on a way");
        // Nothing may lie within half a body of its middle.
        var tight=new byte[total];
        int r=(int)MathF.Ceiling(body);
        for(int n=0;n<total;n++)if((kind[n]&2)!=0)
        {
            int x=n%wide,z=n/wide;
            // A cell reaches from its corner to the next. Points are corners.
            for(int j=-r;j<=r+1;j++)for(int i=-r;i<=r+1;i++)
            {
                float dx=i-Math.Clamp(i,0,1),dz=j-Math.Clamp(j,0,1);
                if(dx*dx+dz*dz>=body*body || x+i<0 || z+j<0 || x+i>=wide || z+j>=deep)continue;
                tight[(z+j)*wide+x+i]|=1;
            }
        }
        foreach(var list in rocks)if(list!=null)foreach(var o in list)
        {
            float reach=o.Z+body;
            for(int j=(int)MathF.Ceiling(o.Y-top-reach);j<=o.Y-top+reach;j++)for(int i=(int)MathF.Ceiling(o.X-left-reach);i<=o.X-left+reach;i++)
            {
                float dx=i+left-o.X,dz=j+top-o.Y;
                if(i<0 || j<0 || i>=wide || j>=deep || dx*dx+dz*dz>=reach*reach)continue;
                tight[j*wide+i]|=2;
            }
        }
        // Only the home continent. Others lie across the water.
        var home=new bool[total];
        {
            var dry=new Stack<int>();int at=((int)Land.Landing.Y-top)*wide+(int)Land.Landing.X-left;home[at]=true;dry.Push(at);
            while(dry.TryPop(out int m))foreach(int d in new[]{1,-1,wide,-wide})
            {
                int q=m+d;if(q<0 || q>=total || home[q] || (kind[q]&1)!=0)continue;
                home[q]=true;dry.Push(q);
            }
        }
        bool Open(int n)=>home[n] && tight[n]==0;
        // Slope along the ground at a point, over the cells around it.
        float Slope(int n)
        {
            int x=n%wide,z=n/wide;if(x<1 || z<1 || x>=wide-1 || z>=deep-1)return 0;
            float a=(y[n+1]-y[n-1])*.5f,b=(y[n+wide]-y[n-wide])*.5f;return MathF.Sqrt(a*a+b*b);
        }
        if(OS.GetEnvironment("PEAKS_PROBE")!="")
        {
            // Whether each ramp and each ledge between two ramps can be walked by itself.
            int sound=0;var lost=new List<string>();
            foreach(var (from,to,name) in Land.Stretches)
            {
                int Near(Vector2 p)
                {
                    int best=-1;float near=1e9f;
                    for(int j=-6;j<=6;j++)for(int i=-6;i<=6;i++)
                    {
                        int n=((int)MathF.Round(p.Y)-top+j)*wide+(int)MathF.Round(p.X)-left+i;
                        if(n>=0 && n<total && Open(n) && i*i+j*j<near){near=i*i+j*j;best=n;}
                    }
                    return best;
                }
                int a=Near(from),b=Near(to);var mid=(from+to)*.5f;float room=from.DistanceTo(to)*.5f+40;
                var visited=new HashSet<int>{a};var queue=new Queue<int>();queue.Enqueue(a);bool joined=a>=0 && a==b;
                while(!joined && a>=0 && b>=0 && queue.TryDequeue(out int m))
                    foreach(int d in new[]{1,-1,wide,-wide})
                    {
                        int q=m+d;if(q==b){joined=true;break;}
                        if(!Open(q) || new Vector2(left+q%wide,top+q/wide).DistanceTo(mid)>room || !visited.Add(q))continue;
                        queue.Enqueue(q);
                    }
                if(joined)sound++;else lost.Add((name[0]=='r'?"[slope "+string.Join(" ",Enumerable.Range(0,25).Select(q=>{var p=from.Lerp(to,q/24f);int n=((int)p.Y-top)*wide+(int)p.X-left;return $"{y[n]:0.0}{(Open(n)?"":"x")}";}))+"] ":"")+$"{name} from ({from.X:0},{from.Y:0}) {(a<0?-1:y[a]):0} m to ({to.X:0},{to.Y:0}) {(b<0?-1:y[b]):0} m");
            }
            GD.Print($"WALK probe: {sound} sound, {lost.Count} broken");foreach(var bad in lost)GD.Print("WALK probe "+bad);
        }
        // PEAKS_LEAK closes every ramp, to see what else leads up.
        if(OS.GetEnvironment("PEAKS_LEAK")!="")
            foreach(var (from,to,_,_,_) in Land.Ramps(false))
            {
                var mid=(from+to)*.5f;float half=from.DistanceTo(to)*.5f-1;
                for(int n=0,z=(int)(mid.Y-half-15);z<=mid.Y+half+15;z++)for(int x=(int)(mid.X-half-15);x<=mid.X+half+15;x++)
                {
                    n=(z-top)*wide+x-left;var q=new Vector2(x,z);float along=Math.Clamp((q-from).Dot((to-from).Normalized()),0,2*half+2);
                    if(n>=0 && n<total && q.DistanceTo(from+(to-from).Normalized()*along)<13)tight[n]|=4;
                }
            }
        int start=((int)Land.Landing.Y-top)*wide+(int)Land.Landing.X-left;
        for(int d=1;!Open(start) && d<40;d++)start+=d%2==0?d:-d;
        var part=new int[total];
        var parts=new List<(int Size,float High,int At,float Sum)>{default};
        var stack=new Stack<int>();
        for(int n=-1;n<total;n++)
        {
            int from=n<0?start:n;
            if(!Open(from) || part[from]!=0)continue;
            int id=parts.Count,size=0,at=from;float high=-99;
            part[from]=id;stack.Push(from);
            while(stack.TryPop(out int m))
            {
                size++;if(y[m]>high){high=y[m];at=m;}
                int x=m%wide,z=m/wide;
                if(x>0 && part[m-1]==0 && Open(m-1)){part[m-1]=id;stack.Push(m-1);}
                if(x<wide-1 && part[m+1]==0 && Open(m+1)){part[m+1]=id;stack.Push(m+1);}
                if(z>0 && part[m-wide]==0 && Open(m-wide)){part[m-wide]=id;stack.Push(m-wide);}
                if(z<deep-1 && part[m+wide]==0 && Open(m+wide)){part[m+wide]=id;stack.Push(m+wide);}
            }
            parts.Add((size,high,at,0));
        }
        string Spot(int n)=>$"({left+n%wide},{top+n/wide}) {y[n]:0} m";
        GD.Print($"WALK from {Spot(start)}: reached {parts[1].Size} m2, highest reachable {Spot(parts[1].At)}");
        int peak=0;for(int n=0;n<total;n++)if(home[n] && y[n]>y[peak])peak=n;
        if(OS.GetEnvironment("PEAKS_LEAK")!="")
            foreach(var told in Land.Leaks(at=>{int n=((int)at.Y-top)*wide+(int)at.X-left;return Open(n)?part[n]:0;}).Split('\n'))GD.Print("WALK leak "+told);
        if(OS.GetEnvironment("PEAKS_PROBE")!="")
            foreach(var told in Land.Missed(at=>{
                for(int j=-8;j<=8;j++)for(int i=-8;i<=8;i++)
                {
                    int n=((int)at.Y-top+j)*wide+(int)at.X-left+i;
                    if(n>=0 && n<total && part[n]==1)return true;
                }
                return false;
            }).Split('\n'))GD.Print("WALK probe missed "+told);
        GD.Print($"WALK highest ground {Spot(peak)}, {(part[peak]==1?"reachable":"not reachable")}");
        foreach(var (lo,hi) in new[]{(-9f,35f),(35f,100f),(100f,200f),(200f,300f),(300f,400f),(400f,900f)})
        {
            long room=0,got=0,trod=0;for(int n=0;n<total;n++)if(y[n]>=lo && y[n]<hi && Open(n)){room++;if((kind[n]&8)!=0)trod++;if(part[n]==1)got++;}
            var cut=parts.Skip(2).Where(p=>p.Size>=60 && p.High>=lo && p.High<hi).ToList();
            GD.Print($"WALK {lo:0} to {hi:0} m: {room} m2 of standing room, {100.0*got/Math.Max(1,room):0.00} % reached, {100.0*trod/Math.Max(1,room):0.0} % on a way, {cut.Count} ledges of 60 m2 or more cut off, {cut.Sum(p=>p.Size)} m2");
        }
        // Ledges: separate only where the ways between levels are taken out.
        var band=new int[total];int ledges=0,met=0,large=0,largeMet=0;
        for(int n=0;n<total;n++)
        {
            if(!Open(n) || band[n]!=0 || y[n]<35 || Slope(n)>.30f)continue;
            int size=0;bool reached=false;ledges++;band[n]=ledges;stack.Push(n);
            while(stack.TryPop(out int m))
            {
                size++;reached|=part[m]==1;
                foreach(int d in new[]{1,-1,wide,-wide})
                {
                    int q=m+d;if(q<0 || q>=total || band[q]!=0 || !Open(q) || y[q]<35 || Slope(q)>.30f)continue;
                    band[q]=ledges;stack.Push(q);
                }
            }
            if(size<60){ledges--;continue;}
            if(reached)met++;
            if(size>=400){large++;if(reached)largeMet++;}
        }
        GD.Print($"WALK ledges above 35 m of 60 m2 or more: {met} of {ledges} reachable, of 400 m2 or more: {largeMet} of {large}");
        foreach(var p in parts.Skip(2).Where(p=>p.Size>=60 && p.High>=35).OrderByDescending(p=>p.Size).Take(12))GD.Print($"WALK   cut off {p.Size} m2 up to {Spot(p.At)}");
        long ways=0,steepWays=0;float most=0;int worst=0;
        for(int n=0;n<total;n++)if((kind[n]&8)!=0 && home[n] && y[n]>35)
        {
            float g=Slope(n);ways++;if(g>.74f)steepWays++;if(g>most){most=g;worst=n;}
        }
        GD.Print($"WALK ways above 35 m: steepest {most:0.00} at {Spot(worst)}, {100.0*steepWays/Math.Max(1,ways):0.000} % over the limit");
        // A player on foot: where the ground alone could be scrambled up, outside the network.
        {
            const float foot=1.07f;var seen=new bool[total];stack.Push(start);seen[start]=true;long more=0;float up=0;int upAt=start;
            while(stack.TryPop(out int m))
            {
                if(y[m]>up){up=y[m];upAt=m;}
                if(part[m]!=1)more++;
                foreach(int d in new[]{1,-1,wide,-wide})
                {
                    int q=m+d;if(q<wide || q>=total-wide || seen[q] || (kind[q]&1)!=0)continue;
                    if(Slope(q)>foot || y[q]-y[m]>1.05f)continue;
                    seen[q]=true;stack.Push(q);
                }
            }
            GD.Print($"WALK a player scrambling up to {foot} gets to {Spot(upAt)}");
        }
        // The way up, gentle ground preferred.
        var goals=OS.GetEnvironment("PEAKS_GOAL") is {Length:>0} t?t.Split(';').Select(s=>{var q=s.Split(',');return (int.Parse(q[1])-top)*wide+int.Parse(q[0])-left;}).ToArray():new[]{parts[1].At};
        int begin=start;
        if(OS.GetEnvironment("PEAKS_START") is {Length:>0} st){var q=st.Split(',');begin=(int.Parse(q[1])-top)*wide+int.Parse(q[0])-left;}
        var cost=new float[total];Array.Fill(cost,1e9f);var back=new int[total];var line=new PriorityQueue<int,float>();
        cost[begin]=0;back[begin]=-1;line.Enqueue(begin,0);
        while(line.TryDequeue(out int m,out float c))
        {
            if(c>cost[m])continue;
            for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++)
            {
                int q=m+j*wide+i;if(q==m || q<0 || q>=total || part[q]!=1)continue;
                float d=i!=0 && j!=0?1.4142f:1,g=Math.Abs(y[q]-y[m])/d;
                float next=c+d*(1+2.5f*g*g);if(next>=cost[q])continue;
                cost[q]=next;back[q]=m;line.Enqueue(q,next);
            }
        }
        var onWay=new bool[total];
        foreach(int goal in goals)
        {
            if(back[goal]==0){GD.Print($"WALK no way to {Spot(goal)}");continue;}
            var way=new List<int>();for(int n=goal;n>=0;n=back[n]){way.Add(n);onWay[n]=true;}
            way.Reverse();
            float length=0,climb=0,steepest=0;int at=0;
            for(int i=1;i<way.Count;i++)
            {
                float d=Math.Abs(way[i]-way[i-1]) is 1||Math.Abs(way[i]-way[i-1])==wide?1:1.4142f;
                float g=(y[way[i]]-y[way[i-1]])/d;length+=MathF.Sqrt(1+g*g)*d;climb+=Math.Max(0,y[way[i]]-y[way[i-1]]);
                if(Slope(way[i])>steepest){steepest=Slope(way[i]);at=way[i];}
            }
            GD.Print($"WALK route from {Spot(begin)} to {Spot(goal)}: {length:0} m long, {climb:0} m of climbing, steepest ground under it {steepest:0.00} at {Spot(at)}");
            GD.Print("WALK path "+string.Join(";",way.Where((_,i)=>i%6==0 || i==way.Count-1).Select(n=>$"{left+n%wide},{top+n/wide}")));
            File.WriteAllText(Path.Combine(folder,$"way-{Coast.Look}.txt"),string.Join(";",way.Where((_,i)=>i%4==0 || i==way.Count-1).Select(n=>$"{left+n%wide},{top+n/wide}")));
        }
        // Tinted by whether it can be reached.
        int scale=(int)Setting("PEAKS_SCALE",3);
        using var map=Image.CreateEmpty(wide/scale,deep/scale,false,Image.Format.Rgb8);
        for(int j=1;j<deep/scale-1;j++)for(int i=1;i<wide/scale-1;i++)
        {
            int n=j*scale*wide+i*scale;float lit=Math.Clamp(.72f+.42f*(y[n+1]-y[n-1]+y[n+wide]-y[n-wide])*-.5f*-1,.25f,1.35f);
            float h=y[n];
            var c=h<=0?new Color(.12f,.3f,.42f):part[n]==1?new Color(.34f,.55f,.32f).Lerp(new Color(.86f,.84f,.62f),Math.Clamp(h/420,0,1)):(tight[n]&1)!=0?new Color(.50f,.47f,.44f):(tight[n]&2)!=0?new Color(.42f,.50f,.40f):new Color(.9f,.2f,.2f);
            if(h>0)c=new(c.R*lit,c.G*lit,c.B*lit);
            for(int b=0;b<scale;b++)for(int a=0;a<scale;a++)if(onWay[n+b*wide+a])c=Colors.Magenta;
            if(new Vector2(left+i*scale,top+j*scale).DistanceTo(Land.Landing)<16)c=Colors.Red;
            int gx=left+i*scale,gz=top+j*scale;if(gx%500>=0 && gx%500<scale || gz%500>=0 && gz%500<scale)c=c.Lerp(Colors.Black,.25f);
            map.SetPixel(i,j,c);
        }
        map.SavePng(Path.Combine(folder,$"walk-{Coast.Look}.png"));
        if(OS.GetEnvironment("PEAKS_ZOOM") is {Length:>0} zoom)
        {
            const int span=110,px=6;int count=0;
            foreach(var text in zoom.Split(';'))
            {
                var q=text.Split(',');int cx=int.Parse(q[0])-left,cz=int.Parse(q[1])-top;
                using var close=Image.CreateEmpty(span*px,span*px,false,Image.Format.Rgb8);
                for(int j=0;j<span*px;j++)for(int i=0;i<span*px;i++)
                {
                    int n=(cz+j/px-span/2)*wide+cx+i/px-span/2;if(n<wide || n>=total-wide)continue;
                    float lit=Math.Clamp(.8f+.3f*(y[n+1]-y[n-1]+y[n+wide]-y[n-wide])*.5f,.3f,1.4f);
                    var c=part[n]==1?new Color(.35f,.6f,.35f):Open(n)?new Color(.95f,.3f,.3f):(kind[n]&2)!=0?new Color(.35f,.33f,.32f):(tight[n]&2)!=0?new Color(.45f,.55f,.75f):new Color(.65f,.60f,.52f);
                    c=new(c.R*lit,c.G*lit,c.B*lit);
                    if((kind[n]&8)!=0 && (i/3+j/3)%2==0)c=Colors.Yellow;
                    if((int)MathF.Floor(y[n]/2)!=(int)MathF.Floor(y[n+1]/2) || (int)MathF.Floor(y[n]/2)!=(int)MathF.Floor(y[n+wide]/2))c=c.Darkened(.25f);
                    close.SetPixel(i,j,c);
                }
                close.SavePng(Path.Combine(folder,$"zoom{count++}.png"));
            }
        }
        GD.Print($"WALK done after {clock.ElapsedMilliseconds} ms");
    }
}
