using Godot;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using static System.MathF;

// PROTOTYPE, only with --peaks=E1 or E2. The levels and ways of Relief.cs carried
// up a mountain. A corner may stand any height above another as long as the kept
// edges between them never climb faster than an animal can, so the cliffs beside
// a way can be two or three levels tall while the way itself stays gentle.
// E1 stops on shoulders about 300 m up, between crags nobody can climb.
// E2 carries on in the same cliffs and ledges to the summits.
public partial class Coast
{
    // The most a kept edge may climb, and any other edge, in metres.
    const float KeptClimb=33,OpenClimb=66,WallClimb=150,Pace=88;
    const float Rate=.50f,Shoulder=262;

    private static float ClimbMetric(float x,float z)=>Pace*Pace*Max(0,x*x+z*z+2*SkewCos*x*z);

    private sealed class Heights
    {
        const int Under=8,Count=48;
        readonly float[] _edge=new float[Count+1],_tread=new float[Count+1];
        public Heights(Coast land)
        {
            float Wood(int k)=>(k+Uneven*land.Hash(k+77,5531))*Step;
            for(int n=0;n<=Count;n++)
            {
                int k=n-Under;
                if(k<=2){_edge[n]=Wood(k);_tread[n]=.5f*(Wood(k)+Wood(k+1));continue;}
                // Low, middling and tall cliffs by turns. A way climbs the first two
                // or the last one between two corners, so it loses little to rounding.
                float roll=land.Hash(k/3+31,911),rise=k switch{3=>8,4=>11,5=>13,_=>(k%3) switch{0=>roll>.2f?21:11,1=>roll>.2f?11:21,_=>31+1.5f*roll}};
                _tread[n]=_tread[n-1]+rise;
                _edge[n]=_tread[n-1]+.5f*rise;
            }
        }
        public float Break(int k)=>_edge[Math.Clamp(k+Under,0,Count)];
        public float Tread(int k)=>_tread[Math.Clamp(k+Under,0,Count)];
        static int Last(float[] all,float y){int lo=0,hi=Count;while(hi-lo>1){int mid=(lo+hi)>>1;if(all[mid]<=y)lo=mid;else hi=mid;}return lo-Under;}
        // The band that a height lies in, and the highest ledge no higher than it.
        public int Band(float y)=>Last(_edge,y);
        public int Ledge(float y)=>Last(_tread,y+.02f);
        // The nearest face, counted as Relief does.
        public int Face(float y){int k=Band(y);return y>=Tread(k)?k+1:k;}
    }
    // Rises evenly between rounded ends, so that a way is never much steeper than on average.
    private static float Even(float s)
    {
        const float round=.2f,most=1/(1-round);
        return s<round?.5f*most*s*s/round:s>1-round?1-.5f*most*(1-s)*(1-s)/round:most*(s-.5f*round);
    }
    private Heights _levels;
    private sealed class ClimbMemo
    {
        public Coast Owner;public int Survey;
        public readonly Patch[] Patches=new Patch[256];
        public readonly (int I,int J,CornerInfo Info)[] Corners=new (int,int,CornerInfo)[4096];
        public readonly (int I,int J,int Level)[] Wishes=new (int,int,int)[4096];
        public readonly (int I,int J,Coastal At)[] Coasts=new (int,int,Coastal)[4096];
        public readonly (int I,int J,int On)[] Prows=new (int,int,int)[4096];
        public readonly float[] Cost=new float[Window*Window];
        public readonly PriorityQueue<int,float> Open=new();
        public Vector2I PieceKey;public ShelfPiece[] Pieces;
    }
    const int WindowHalf=15,Window=2*WindowHalf+1;
    [ThreadStatic] private static ClimbMemo _climbMemo;
    private static int ClimbSlot(int i,int j)=>((i&63)<<6)|(j&63);

    private ClimbMemo Climbing()
    {
        var memo=_climbMemo;
        if(memo?.Owner==this && memo.Survey==_survey)return memo;
        _climbMemo=memo=new ClimbMemo{Owner=this,Survey=_survey};
        for(int i=0;i<memo.Patches.Length;i++)memo.Patches[i]=new Patch();
        Array.Fill(memo.Corners,(int.MinValue,0,default));
        Array.Fill(memo.Wishes,(int.MinValue,0,0));
        Array.Fill(memo.Coasts,(int.MinValue,0,default));
        Array.Fill(memo.Prows,(int.MinValue,0,0));
        return memo;
    }

    // Gentler than the woodland's, because every bend here also steepens a way.
    private void Bend(float x,float z,out float wx,out float wz)
    {
        wx=x+12f*Noise(x/230+3,z/230+77)+3.6f*Noise(x/67-31,z/67+9);
        wz=z+12f*Noise(x/230-58,z/230+13)+3.6f*Noise(x/67+47,z/67-29);
    }
    // More land behind the home coast, so that there is room to climb. The beaches stay.
    private float Hinterland(int x,int z,float inland)
    {
        var middle=Core(0,0)-_origin;
        float dx=x-middle.X+Seaward.X*250-760,dz=z-middle.Y+Seaward.Y*250-230;
        float d=Sqrt(dx*dx+dz*dz);
        return Max(inland,1600+95*Noise(x/420f+3,z/420f)+45*Noise(x/150f,z/150f-7)+12*Noise(x/37f,z/37f)-d);
    }

    // A place where the mountain is meant to rise highest.
    private sealed record Summit(Vector2 At,Vector2 Along,float Top,float Long,int Id,float Room);
    private readonly ConcurrentDictionary<(int,int),Summit> _summits=new();
    private const float SummitGrid=580;
    private Summit SummitIn(int i,int j)=>_summits.GetOrAdd((i,j),k=>{
        var at=new Vector2((i+.43f+.2f*Hash(i+61,j-77))*SummitGrid,(j+.33f+.2f*Hash(i-41,j+13))*SummitGrid);
        float room=CoastalField((int)at.X,(int)at.Y);
        float top=Min(530+22*Hash(i+5,j-5),150+.47f*(room-150))-Upland;
        return new(at,Steady.FromAngle(PI*Hash(i-9,j+31)),top,250+110*Hash(i+3,j+8),Mathf.PosMod(i*31+j*57,997),room);
    });
    private void Around3(float x,float z,Action<Summit> visit)
    {
        int gi=(int)Floor(x/SummitGrid),gj=(int)Floor(z/SummitGrid);
        for(int j=gj-1;j<=gj+1;j++)for(int i=gi-1;i<=gi+1;i++)visit(SummitIn(i,j));
    }

    // A long back that climbs to a head, with walls along both sides and in front.
    // The ways run up the back. None crosses the walls.
    private sealed record Prow(Vector2 Tail,Vector2 Along,float Long,float Half,float From,float Top,int Id);
    private readonly ConcurrentDictionary<(int,int,int),Prow> _prows=new();
    private Prow ProwIn(int i,int j,int kind)=>_prows.GetOrAdd((i,j,kind),_=>{
        if(kind==0)
        {
            var s=SummitIn(i,j);
            if(Crags || s.Room<760)return null;
            float low=Shoulder-8+80*Ease(720,1120,s.Room),top=Mix(400,505,Ease(780,1100,s.Room))+14*Hash(i+5,j-5)-Upland,rise=top-low;
            if(rise<60)return null;
            float length=rise/.40f+70;
            // The head looks away from the middle of the land more often than not.
            return new(s.At-s.Along*length*.55f,s.Along,length,92+16*Hash(i+3,j+8),low,top,s.Id*2+1);
        }
        const float grid=510;
        var at=new Vector2((i+.5f+.3f*Hash(i+161,j-177))*grid,(j+.5f+.3f*Hash(i-141,j+113))*grid);
        float room=CoastalField((int)at.X,(int)at.Y);
        if(room<300 || room>880)return null;
        // Toward the sea, or a good way to one side of it.
        float sx=CoastalField((int)at.X+60,(int)at.Y)-CoastalField((int)at.X-60,(int)at.Y),sz=CoastalField((int)at.X,(int)at.Y+60)-CoastalField((int)at.X,(int)at.Y-60);
        var sea=-new Vector2(sx,sz).Normalized();
        if(sea==Vector2.Zero)return null;
        var way=sea.Rotated(1.0f*Hash(i+7,j+301));
        float from=Min(.36f*(room-150),Shoulder-40),up=78+30*Hash(i+71,j+9),run=up/.33f+60;
        return new(at-way*run*.6f,way,run,88+12*Hash(i+13,j+18),from,Min(from+up,Shoulder+6),1000+Mathf.PosMod(i*31+j*57,997)*2);
    });
    private void Prows(float x,float z,Action<Prow> visit)
    {
        for(int kind=0;kind<2;kind++)
        {
            float grid=kind==0?SummitGrid:510;
            int gi=(int)Floor(x/grid),gj=(int)Floor(z/grid);
            for(int j=gj-1;j<=gj+1;j++)for(int i=gi-1;i<=gi+1;i++)if(ProwIn(i,j,kind) is {} p)visit(p);
        }
    }
    // The prow a corner stands on, or minus one beside it, or zero.
    private int ProwAt(ClimbMemo memo,int i,int j)
    {
        ref var slot=ref memo.Prows[ClimbSlot(i,j)];
        if(slot.I==i && slot.J==j)return slot.On;
        var at=ClimbCoast(memo,i,j);int on=0;
        Prows(at.X,at.Z,p=>{
            var d=new Vector2(at.X,at.Z)-p.Tail;float a=d.Dot(p.Along),b=Abs(d.Dot(p.Along.Orthogonal()));
            if(on<=0 && a>0 && a<p.Long && b<p.Half)on=p.Id;
            else if(on==0 && a>-120 && a<p.Long+140 && b<p.Half+140)on=-1;
        });
        memo.Prows[ClimbSlot(i,j)]=(i,j,on);
        return on;
    }
    // Which edges of the lattice carry a way. Those of the woodland, but all of them
    // on a prow and around it, and none up its walls.
    private bool Kept(ClimbMemo memo,int i,int j,bool down,out bool wall)
    {
        wall=false;
        int a=ProwAt(memo,i,j),b=down?ProwAt(memo,i,j+1):ProwAt(memo,i+1,j);
        if(a==0 && b==0)return PathFrom(i,j,down);
        if(a==b || a<=0 && b<=0)return a!=0 && b!=0 || PathFrom(i,j,down);
        var p=ClimbCoast(memo,i,j);var q=down?ClimbCoast(memo,i,j+1):ClimbCoast(memo,i+1,j);
        bool open=false;
        // The back is open at its tail.
        Prows(p.X,p.Z,w=>{
            if(w.Id!=a && w.Id!=b)return;
            var foot=a==w.Id?new Vector2(q.X,q.Z):new Vector2(p.X,p.Z);
            var d=foot-w.Tail;open|=d.Dot(w.Along)<30 && Abs(d.Dot(w.Along.Orthogonal()))<w.Half+45;
        });
        wall=!open;
        return open;
    }

    // How high the ground should stand, in metres above the upland. Only corners
    // ask, and what they get is limited afterwards by the ways between them.
    private float ClimbMass(float x,float z,float inland)
    {
        if(inland<=150)return 0;
        float wx=x+70*Swell(x/420+4,z/420-9),wz=z+70*Swell(x/420-31,z/420+6);
        // Broad valleys run into the mountain between its shoulders.
        float valley=1-Ease(.06f,.38f,Abs(Swell(wx/700+3,wz/700-5)));
        float ramp=(Crags?Rate:.60f)*(inland-170+120*Swell(x/390+2,z/390)+45*Swell(x/170,z/170+5))*(1-(Crags?.52f:.22f)*valley*Ease(150,420,inland));
        if(ramp<=0)return 0;
        // Slopes ease off into benches and steepen between them.
        ramp+=17*Steady.Sin(ramp/92*Tau+2.2f*Swell(x/600,z/600+8))*Ease(20,70,ramp);
        float land=Shoulder+34*Swell(x/330+7,z/330)+16*Swell(x/140,z/140+3)-(Crags?140:80)*valley;
        if(!Crags)land+=88*Ease(720,1120,inland);
        if(Crags)
        {
            land=Min(land,Shoulder+13+18*Swell(x/250+19,z/250));
            // Level ground all the way round the foot of a crag.
            land=Mix(land,Shoulder+13,Ease(-190,-80,CragAt(x,z,20)-Upland-Shoulder));
        }
        land=Min(ramp,land);
        float back=-1;
        Prows(x,z,p=>{
            var d=new Vector2(x,z)-p.Tail;float a=d.Dot(p.Along),b=Abs(d.Dot(p.Along.Orthogonal()));
            if(a<-60 || a>p.Long+90 || b>p.Half+90)return;
            // Lower ground along the foot of the walls, so that they stand clear.
            float up=Math.Clamp(a/(p.Long-70),0,1);
            // One head to a summit. The rest of its back stays clearly below it.
            float top=Grassy && (p.Id&1)==1?p.Top-95*(b/p.Half)*(b/p.Half):p.Top;
            if(a>0 && a<p.Long && b<p.Half)back=Max(back,Mix(p.From,top,up));
            else if(a>.25f*p.Long)land=Min(land,p.From+4);
        });
        land=Max(land,back);
        return Max(0,land);
    }

    private Coastal ClimbCoast(ClimbMemo memo,int i,int j)
    {
        ref var slot=ref memo.Coasts[ClimbSlot(i,j)];
        if(slot.I==i && slot.J==j)return slot.At;
        const float wider=Pace/Spacing;
        float px=(i*_ax+j*_bx)*wider,pz=(i*_az+j*_bz)*wider,x=px,z=pz;
        for(int n=0;n<4;n++){Bend(x,z,out var wx,out var wz);x+=px-wx;z+=pz-wz;}
        int X=(int)x,Z=(int)z;
        float sx=CoastalField(X+24,Z)-CoastalField(X-24,Z),sz=CoastalField(X,Z+24)-CoastalField(X,Z-24);
        slot=(i,j,new(x,z,CoastalField(X,Z),Sqrt(sx*sx+sz*sz)/48));
        return slot.At;
    }
    private float ClimbStretch(ClimbMemo memo,int i,int j)
    {
        Span<float> peak=stackalloc float[9];
        for(int q=-2;q<=2;q++)for(int p=-2;p<=2;p++)
        {
            float climb=ClimbCoast(memo,i+p,j+q).Climb;
            for(int n=0;n<9;n++)
                if(Math.Abs(n%3-1-p)<=1 && Math.Abs(n/3-1-q)<=1)peak[n]=Max(peak[n],climb);
        }
        float sum=0;
        foreach(float climb in peak)sum+=climb;
        return Max(1,sum/(9*Usual));
    }
    private int ClimbWish(ClimbMemo memo,int i,int j)
    {
        ref var slot=ref memo.Wishes[ClimbSlot(i,j)];
        if(slot.I==i && slot.J==j)return slot.Level;
        var (x,z,inland,climb)=ClimbCoast(memo,i,j);
        float h=Hash(i+4177,j-2953);
        h*=1.5f-.5f*h*h;
        float m=ClimbMass(x,z,inland),v=h*Amplitude*Mix(.35f,1,Broken(x,z));
        float dx=x-Landing.X,dz=z-Landing.Y;
        v*=Ease(30,130,inland/Max(1,climb))*Ease(20,70,Sqrt(dx*dx+dz*dz));
        float low=Min(0,4.5f-Upland*Ease(12,12+218*ClimbStretch(memo,i,j),inland))-.45f*Step;
        v=Max(v*(1-.3f*Ease(0,120,m))+m,low);
        float best=1e9f;
        int k=_levels.Band(v),level=k;
        for(int q=k-2;q<=k+2;q++)
        {
            float y=_levels.Tread(q);
            if((Abs(y)<=Amplitude || v>Amplitude) && y>=low && Abs(y-v)<Abs(best-v)){best=y;level=q;}
        }
        ref var again=ref memo.Wishes[ClimbSlot(i,j)];
        again=(i,j,level);
        return level;
    }
    // As high as it would like, but no higher than the ways can take it there.
    private CornerInfo ClimbCorner(ClimbMemo memo,int i,int j)
    {
        ref var slot=ref memo.Corners[ClimbSlot(i,j)];
        if(slot.I==i && slot.J==j)return slot.Info;
        // Settled together with the ramps, for a whole land at once.
        if(Sparse && ClimbCoast(memo,i,j) is var at && at.Inland>Network.Shore && NetworkOf(LandOf((int)at.X,(int)at.Z)).Knows(i,j,out float known))
        {
            var settled=new CornerInfo(known,at.Climb,ClimbStretch(memo,i,j));
            memo.Corners[ClimbSlot(i,j)]=(i,j,settled);
            return settled;
        }
        int level=ClimbWish(memo,i,j);
        // Start from every wish nearby and work upward from the lowest.
        var most=memo.Cost;var open=memo.Open;open.Clear();
        float mine=_levels.Tread(level);
        for(int n=0;n<Window*Window;n++)
        {
            most[n]=_levels.Tread(ClimbWish(memo,i+n%Window-WindowHalf,j+n/Window-WindowHalf));
            if(most[n]<mine)open.Enqueue(n,most[n]);
        }
        const int self=WindowHalf*Window+WindowHalf;
        most[self]=mine;
        while(open.TryDequeue(out int n,out float h))
        {
            if(h>most[n])continue;
            if(h>=most[self])break;
            int a=n%Window-WindowHalf,b=n/Window-WindowHalf;
            for(int d=0;d<4;d++)
            {
                int da=d==0?1:d==1?-1:0,db=d==2?1:d==3?-1:0;
                if(Math.Abs(a+da)>WindowHalf || Math.Abs(b+db)>WindowHalf)continue;
                bool kept=Kept(memo,i+a-(d==1?1:0),j+b-(d==3?1:0),d>1,out bool wall);
                int to=n+da+db*Window;
                float next=_levels.Tread(_levels.Ledge(h+(wall?WallClimb:h<30?22:kept?KeptRise(memo,h,i+a,j+b,i+a+da,j+b+db):OpenClimb)));
                if(next>=most[to])continue;
                most[to]=next;open.Enqueue(to,next);
            }
        }
        level=_levels.Ledge(most[self]);
        var info=new CornerInfo(_levels.Tread(level),ClimbCoast(memo,i,j).Climb,ClimbStretch(memo,i,j));
        memo.Corners[ClimbSlot(i,j)]=(i,j,info);
        return info;
    }

    // A way may climb this much between two corners. A short one climbs less.
    private float KeptRise(ClimbMemo memo,float h,int i,int j,int p,int q)
    {
        var a=ClimbCoast(memo,i,j);var b=ClimbCoast(memo,p,q);
        return Math.Clamp(.485f*Sqrt((a.X-b.X)*(a.X-b.X)+(a.Z-b.Z)*(a.Z-b.Z)),24,h>60?43:KeptClimb);
    }

    internal float GroundAndWay(int x,int z,out bool way)=>NaturalVertex(x,z,out way);
    internal string Summits(int reach)
    {
        var memo=Climbing();var text="";
        for(int j=-5;j<=5;j++)for(int i=-5;i<=5;i++)
        {
            if(ProwIn(i,j,0) is not {} p)continue;
            var s=SummitIn(i,j);float most=-1;Vector2 at=default;
            for(int b=-reach;b<=reach;b++)for(int a=-reach;a<=reach;a++)
            {
                var c=ClimbCoast(memo,a,b);var d=new Vector2(c.X,c.Z)-p.Tail;
                if(d.Dot(p.Along)<0 || d.Dot(p.Along)>p.Long || Abs(d.Dot(p.Along.Orthogonal()))>p.Half)continue;
                float h=ClimbCorner(memo,a,b).Height;if(h>most){most=h;at=new(c.X,c.Z);}
            }
            if(Grassy){var g=GreenOf(p);text+=g.Y<0?"\n   no green":$"\n   green at ({g.X:0},{g.Z:0}) {g.Y:0} m";}
            text+=$"\n   summit ({s.At.X:0},{s.At.Y:0}) room {s.Room:0} along ({p.Along.X:0.0},{p.Along.Y:0.0}) from {p.From:0} meant {p.Top:0} got {most:0} at ({at.X:0},{at.Y:0})";
        }
        return text;
    }

    // Kept edges that climb more than they may. There should be none.
    internal string OverSteep(int reach)
    {
        var memo=Climbing();var text="";int all=0,bad=0;
        for(int j=-reach;j<=reach;j++)for(int i=-reach;i<=reach;i++)foreach(bool down in new[]{false,true})
        {
            if(!Kept(memo,i,j,down,out _))continue;
            float a=ClimbCorner(memo,i,j).Height,b=down?ClimbCorner(memo,i,j+1).Height:ClimbCorner(memo,i+1,j).Height;
            all++;if(Abs(a-b)<=(Min(a,b)<30?22:KeptRise(memo,Min(a,b),i,j,down?i:i+1,down?j+1:j))+.1f)continue;
            var at=ClimbCoast(memo,i,j);if(bad++<9)text+=$" ({at.X:0},{at.Z:0}) {a:0} to {b:0};";
        }
        return $"{bad} of {all} kept edges over the limit{text}";
    }

    private Patch ClimbPatch(int i,int j)
    {
        var memo=Climbing();
        var c=memo.Patches[((i&15)<<4)|(j&15)];
        if(c.I==i && c.J==j)return c;
        c.I=i;c.J=j;c.Paths=c.Passes=0;
        (c.A,c.ClimbA,c.StretchA)=ClimbCorner(memo,i,j);(c.B,c.ClimbB,c.StretchB)=ClimbCorner(memo,i+1,j);
        (c.C,c.ClimbC,c.StretchC)=ClimbCorner(memo,i,j+1);(c.D,c.ClimbD,c.StretchD)=ClimbCorner(memo,i+1,j+1);
        c.Tracks=Sparse?TracksAt(memo,i,j):NoTracks;
        if(!Sparse)foreach(var (x,z,down) in Around)
        {
            if(!Kept(memo,i+x,j+z,down,out _))continue;
            c.PathX[c.Paths]=x;c.PathZ[c.Paths]=z;c.Down[c.Paths++]=down;
        }
        for(int q=-1;q<=1;q++)
        for(int p=-1;p<=1;p++)
        {
            float a=ClimbCorner(memo,i+p,j+q).Height,b=ClimbCorner(memo,i+p+1,j+q).Height,e=ClimbCorner(memo,i+p,j+q+1).Height,d=ClimbCorner(memo,i+p+1,j+q+1).Height;
            float twist=a+d-b-e;
            if(Abs(twist)<.5f)continue;
            float u=(a-e)/twist,v=(a-b)/twist;
            if(u<=0 || u>=1 || v<=0 || v>=1)continue;
            float level=a+(b-a)*u;
            int k=_levels.Face(level);
            if(Abs(level-_levels.Break(k))>.42f*(_levels.Tread(k)-_levels.Tread(k-1)))continue;
            c.PassFace[c.Passes]=k;c.PassLevel[c.Passes]=level;
            c.PassX[c.Passes]=p+.5f-Steady.Sin(Steady.Asin(1-2*u)/3);
            c.PassZ[c.Passes++]=q+.5f-Steady.Sin(Steady.Asin(1-2*v)/3);
        }
        return c;
    }

    // As Relief, with levels of any height. Aside is the distance to the middle of
    // a way, and flat is one on a ledge away from the cliffs above and below it.
    private float ClimbRelief(int x,int z,Patch c,float fx,float fz,float gate,float slope,float mw,out float aside,out float clear,out float flat)
    {
        clear=1000;
        float u=fx*fx*(3-2*fx),v=fz*fz*(3-2*fz);
        float a=c.B-c.A,b=c.D-c.C,top=c.A+a*u,bottom=c.C+b*u,level=Mix(top,bottom,v);
        _smooth=level;
        flat=1;
        // With one ramp to a ledge, every one of them has to be good.
        float wander=Sparse?Wander:.05f;
        float px=fx+wander*Noise(x/33f+71,z/33f),pz=fz+wander*Noise(x/33f,z/33f-37),near=0;
        // A way lies level from side to side, however steep the slope it crosses.
        float bed=0,share=0;
        void Lie(float height,float metric,float part=1){float w=part/(metric*metric);bed+=w*height;share+=w;}
        for(int n=0;n<c.Paths;n++)
        {
            float ex=px-c.PathX[n],ez=pz-c.PathZ[n],s;
            if(c.Down[n]){s=Math.Clamp(ez+SkewCos*ex,0,1);ez-=s;}
            else {s=Math.Clamp(ex+SkewCos*ez,0,1);ex-=s;}
            float metric=Max(ClimbMetric(ex,ez),.01f);
            near+=1/metric;
            int ox=(int)c.PathX[n],oz=(int)c.PathZ[n];
            if(ox<0 || oz<0 || (c.Down[n]?oz!=0:ox!=0))continue;
            s=Even(s);
            Lie(c.Down[n]?ox==0?Mix(c.A,c.C,s):Mix(c.B,c.D,s):oz==0?Mix(c.A,c.B,s):Mix(c.C,c.D,s),metric);
        }
        const float junction=Junction*Junction/(PathHalf*PathHalf);
        float along=1000;
        Span<float> to=stackalloc float[c.Tracks.Length];
        for(int n=0;n<c.Tracks.Length;n++)
        {
            ref readonly var way=ref c.Tracks[n];
            float ex=c.I+px-way.X,ez=c.J+pz-way.Z;
            float s=Math.Clamp((ex*way.DX+ez*way.DZ+SkewCos*(ex*way.DZ+ez*way.DX))/Max(way.DX*way.DX+way.DZ*way.DZ+2*SkewCos*way.DX*way.DZ,1e-6f),way.T0,way.T1);
            float metric=Max(ClimbMetric(ex-s*way.DX,ez-s*way.DZ),.01f);
            to[n]=metric;
            // The ledge is level as it is. Moving it here would press it into the faces beside it.
            if(way.Face<=OpenTrack)
            {
                if(way.Face==OpenTrack){clear=Min(clear,Sqrt(metric));continue;}
                float on=1-Ease(.15f,.45f,Abs(level-way.H0)/(_levels.Tread(_levels.Band(way.H0)+1)-way.H0));
                if(way.Face==ClearTrack)clear=Min(clear,Sqrt(metric));
                else if(on>.5f)along=Min(along,Sqrt(metric));
                // Only where a ramp cuts past does it need holding up. The ramps come first
                // in the list, and on the ramp itself this has no say.
                on*=near>0?Ease(.5f,5,1/Sqrt(near)):0;
                if(on>0)Lie(way.H0,metric,on);
                continue;
            }
            near+=1/metric;
            Lie(Mix(way.H0,way.H1,Even((s-way.T0)/(way.T1-way.T0))),metric);
            // A level spot at either end, to turn on.
            // Short steep ones have no room for it.
            float turn=RampPad*(1-Ease(.36f,.42f,Abs(way.H1-way.H0)/((way.T1-way.T0)*Pace)));
            if(turn>0)
            for(int end=0;end<2;end++)
            {
                float stop=end==0?way.T0:way.T1,pad=Max(ClimbMetric(ex-stop*way.DX,ez-stop*way.DZ),.01f);
                near+=turn/pad;Lie(end==0?way.H0:way.H1,pad,turn);
            }
        }
        if(!Sparse)for(int q=0;q<4;q++)
        {
            float metric=Max(ClimbMetric(px-(q&1),pz-(q>>1)),.01f);
            near+=junction/metric;
            Lie(q switch{0=>c.A,1=>c.B,2=>c.C,_=>c.D},metric);
        }
        aside=near>0?1/Sqrt(near):1000;
        // The only ramp for a long way round is a little wider than one of many.
        float broad=Sparse?BroadRamp:0;
        if(aside<10+broad)level=Mix(bed/share,level,Mix(1,Ease(3+broad,10+broad,aside),Sparse?1:mw));
        float nearest=aside;aside=Min(aside,along);
        if(gate<=0)return level;
        gate*=1-Ease(.22f,.38f,slope*Mix(Mix(c.ClimbA,c.ClimbB,fx),Mix(c.ClimbC,c.ClimbD,fx),fz));
        if(gate<=0)return level;
        float dx=Mix(a,b,v)*6*fx*(1-fx),dz=(bottom-top)*6*fz*(1-fz);
        float grade=Max(Sqrt(Max(0,dx*dx+dz*dz-2*SkewCos*dx*dz))/(Pace*SkewSin),.05f);
        float half=PathHalf+broad+.6f*Noise(x/19f+8,z/19f-61);
        // A steep way needs a longer bank beside it, or no ledge could be stepped onto from it.
        int k=_levels.Face(level);
        float open=nearest;
        if(Sparse)
        {
            // Only a ramp opens a face, and only the one it climbs.
            float ramps=0;
            for(int n=0;n<to.Length;n++)if(c.Tracks[n].Face==k)ramps+=1/to[n];
            open=ramps>0?1/Sqrt(ramps):1000;
        }
        float strength=gate*Ease(half,half+Mix(PathSide,6.5f,Sparse?1:mw),open);
        if(!Sparse)for(int n=0;n<c.Passes;n++)
            strength*=Ease(2.5f,15,Sqrt(ClimbMetric(fx-c.PassX[n],fz-c.PassZ[n])));
        if(strength<=0)return level;

        float low=_levels.Tread(k-1),high=_levels.Tread(k),rise=high-low;
        // A slope steeper than a way is always cut, or it would be one long slide.
        float cliffs=Cliffs-.30f*mw-1.1f*Ease(.36f,.56f,grade);
        // And there are no gaps where a ramp is not meant to be.
        if(!Sparse)strength*=Ease(cliffs-.19f,cliffs+.19f,.62f*Noise(x/43f+k*13.7f,z/43f-k*7.3f)
            +((k&1)!=0?-.5f:.5f)*Noise(x/88f-19,z/88f+52));
        if(strength<=0)return level;
        // Wander in proportion to the height of the face, or shelves would form in it.
        float size=Max(1,rise/6.3f),steep=2.7f+.8f*Noise(x/23f-k*5.1f,z/23f+40)+.5f*mw;
        // On a steep side the ledges need all the room they can get.
        float tight=Sparse?Ease(.35f,.8f,grade):0;
        steep+=2.5f*tight;
        float w=Min(.5f*rise/steep*grade,.15f*rise);
        float up=w*(1+.45f*Noise(x/(8f*size)+k*2.9f,z/(8f*size))),down=w*(1.1f+.5f*Noise(x/(10f*size)-k*6.1f,z/(10f*size)));
        float shift=size*(2.6f*Noise(x/(31f*size)-k*2.3f,z/(31f*size)+k*4.9f)
            +1.3f*(.9f-2f*Abs(Noise(x/(24f*size)+k*3.1f,z/(24f*size)))))
            +.9f*(.5f-Abs(Noise(x/11f-k*1.7f,z/11f)))+.25f*Noise(x/5.1f,z/5.1f+k*9.7f);
        float limit=(.31f*rise-1.6f*w)*(1-.75f*tight);
        float center=Math.Clamp(_levels.Break(k),low+.47f*rise,high-.47f*rise)+Math.Clamp(shift*grade,-limit,limit);
        // A saddle half way up a face joins the ledges above it or those below, never both.
        if(Sparse)for(int n=0;n<c.Passes;n++)
        {
            if(c.PassFace[n]!=k)continue;
            float beside=1-Ease(0,44,Sqrt(ClimbMetric(fx-c.PassX[n],fz-c.PassZ[n])));
            if(beside<=0)continue;
            float saddle=c.PassLevel[n],freed=saddle>=_levels.Break(k)?Min(center,Max(saddle-.42f*rise,low+.05f*rise)):Max(center,Min(saddle+.42f*rise,high-.05f*rise));
            center=Mix(center,freed,beside);
        }
        if(Sparse){up=Min(up,high-center);down=Min(down,center-low);}
        float t=Math.Clamp((level-center+down)/(up+down),0,1);
        t=Mix(t,t*t*(3-2*t),.6f);
        // Metres to the nearer edge of the face.
        float away=Max(level-center-up,center-down-level)/grade;
        flat=Mix(1,Ease(4.5f,8.5f,away),strength);
        return level+strength*.93f*(low+rise*t-level);
    }

    // The top of a summit is a green a camp fits on: nearly level, with a ragged edge.
    // The way comes up its back, so it lies a little toward the head.
    private readonly ConcurrentDictionary<int,Vector3> _greens=new();
    [ThreadStatic] private static bool _surveying;
    private const float GreenHalf=22;
    // The highest corner of the lattice at the head of a summit.
    private (Vector2 At,float Height) HeadOf(Prow p)
    {
        var memo=Climbing();
        var head=p.Tail+p.Along*(p.Long-70);
        Bend(head.X,head.Y,out var wx,out var wz);
        const float wider=Spacing/Pace;
        int i=(int)Floor((wx*_bz-wz*_bx)*_inverse*wider),j=(int)Floor((wz*_ax-wx*_az)*_inverse*wider);
        float most=-1e9f;Vector2 at=default;
        for(int b=-6;b<=7;b++)for(int a=-6;a<=7;a++)
        {
            var c=ClimbCoast(memo,i+a,j+b);var d=new Vector2(c.X,c.Z)-p.Tail;
            float along=d.Dot(p.Along);
            if(along<0 || along>p.Long || Abs(d.Dot(p.Along.Orthogonal()))>p.Half)continue;
            float h=ClimbCorner(memo,i+a,j+b).Height+.01f*along;
            if(h>most){most=h;at=new(c.X,c.Z);}
        }
        return (at,most);
    }
    // Where the greens of the summits near a point are likely to be.
    private List<Vector2> LikelyGreens(Vector2 near)
    {
        var all=new List<Vector2>();
        int gi=(int)Floor(near.X/SummitGrid),gj=(int)Floor(near.Y/SummitGrid);
        for(int b=gj-1;b<=gj+1;b++)for(int a=gi-1;a<=gi+1;a++)
            if(ProwIn(a,b,0) is {} p && HeadOf(p) is {Height:>-1e8f} h && h.At.DistanceTo(near)<200)all.Add(h.At+p.Along*13);
        return all;
    }
    private Vector3 GreenOf(Prow p)
    {
        if(_greens.TryGetValue(p.Id,out var made))return made;
        var (at,most)=HeadOf(p);
        made=new(0,-1e9f,0);
        if(most>-1e8f)
        {
            var known=_climbMemo;
            _surveying=true;
            if(AlongCliff)_climbMemo=null; // The ways come later.
            try
            {
                float level=NaturalVertex((int)at.X,(int)at.Y,out _,9)+.6f;
                // Not every head has room beside its ways. Then it stays as it is.
                // Where a ledge goes farthest round it, for the ramp needs a long stretch of cliff.
                int least=int.MaxValue;
                if(AlongCliff && Sparse)
                {
                    var side=p.Along.Orthogonal();
                    var places=(from ahead in Enumerable.Range(0,12) from across in Enumerable.Range(0,7)
                        select at+p.Along*(8-8*ahead)+side*(8*across-24)).Select((q,n)=>(At:q,Away:(int)q.DistanceTo(at),Order:n));
                    // Nearest first, so that most need no look round.
                    int order=0;
                    foreach(var q in places.OrderBy(q=>q.Away).ThenBy(q=>q.Order))
                    {
                        if(q.Away>least)break;
                        var g=new Vector3(q.At.X,level,q.At.Y);
                        int score=12*Under(g,(least-q.Away)/12)+q.Away;
                        if(score<least || score==least && q.Order<order){least=score;order=q.Order;made=g;}
                    }
                    // A small top has no room for a green and a ledge round it.
                    if(Under(made,10)>10 || Tilted(made))made=new(0,-1e9f,0);
                    else if(Alone(made))_alone[p.Id]=true;
                }
                else foreach(int ahead in new[]{13,20,6,28,-2})
                {
                    var g=new Vector3(at.X+p.Along.X*ahead,level,at.Y+p.Along.Y*ahead);
                    if(!Fits(g))continue;
                    made=g;break;
                }
            }
            finally{_surveying=false;_climbMemo=known;}
        }
        return _greens.GetOrAdd(p.Id,made); // Alone is known before this is.
    }
    private float ShareOf(Vector3 g,float x,float z)
    {
        float away=Sqrt((x-g.X)*(x-g.X)+(z-g.Z)*(z-g.Z))+3.2f*Noise(x/15f+7,z/15f);
        return 1-Ease(GreenHalf,GreenHalf+12,away);
    }
    // Whether nothing much round it is as high. Then the corners of the old top go, and the
    // cliff round the green has no sharp turns for a ramp to get round.
    private readonly ConcurrentDictionary<int,bool> _alone=new();
    private bool Alone(Vector3 g)
    {
        int high=0,all=0;
        for(int j=-60;j<=60;j+=5)for(int i=-60;i<=60;i+=5)
        {
            if(i*i+j*j is <42*42 or >60*60)continue;
            all++;if(NaturalVertex((int)g.X+i,(int)g.Z+j,out _,9)>g.Y-7)high++;
        }
        // The cut ends 80 m out, so nothing there may be high enough to be cut.
        for(int j=-92;j<=92;j+=4)for(int i=-92;i<=92;i+=4)
            if(i*i+j*j is >=70*70 and <=92*92 && NaturalVertex((int)g.X+i,(int)g.Z+j,out _,9)>g.Y-12)return false;
        return high<=.10f*all;
    }
    // Whether the ground it would join on to rises or falls too much to be levelled there.
    private bool Tilted(Vector3 g)
    {
        int off=0;
        for(int d=0;d<40;d++)for(int r=28;r<=36;r+=4)
        {
            var way=Vector2.FromAngle(d*Tau/40)*r;
            if(Abs(NaturalVertex((int)(g.X+way.X),(int)(g.Z+way.Y),out _,9)-g.Y) is >2.2f and <13)off++;
        }
        return off>18;
    }
    // How much of its surroundings lies deeper than the next ledge. Counts no further than
    // one more than is of interest.
    private int Under(Vector3 g,int most)
    {
        int under=0;
        for(int j=-44;j<=44;j+=8)for(int i=-44;i<=44;i+=8)
            if(i*i+j*j<=2000 && NaturalVertex((int)g.X+i,(int)g.Z+j,out _,9)<g.Y-30 && ++under>most)return under;
        return under;
    }
    // Whether every way that meets the green can still be walked.
    private bool Fits(Vector3 g)
    {
        const int step=2,half=40,side=half/step*2+1;
        var h=new float[side,side];var way=new bool[side,side];
        for(int j=0;j<side;j++)for(int i=0;i<side;i++)
        {
            int x=(int)g.X-half+i*step,z=(int)g.Z-half+j*step;
            float was=NaturalVertex(x,z,out way[i,j]);
            h[i,j]=Mix(was,g.Y,ShareOf(g,x,z));
        }
        int bad=0;
        for(int j=1;j<side-1;j++)for(int i=1;i<side-1;i++)
        {
            if(!way[i,j])continue;
            float a=(h[i+1,j]-h[i-1,j])/(2*step),b=(h[i,j+1]-h[i,j-1])/(2*step);
            if(a*a+b*b>(Sparse?.62f*.62f:.72f*.72f))bad++;
        }
        return bad<=(Sparse?0:2);
    }
    // How much of the ground here belongs to a green, and how high that lies.
    private float Green(float x,float z,out float height,out bool trim)
    {
        float share=0,level=0;height=0;trim=false;
        if(!Grassy || _surveying)return 0;
        int gi=(int)Floor(x/SummitGrid),gj=(int)Floor(z/SummitGrid);
        for(int b=gj-1;b<=gj+1;b++)for(int a=gi-1;a<=gi+1;a++)
        {
            if(ProwIn(a,b,0) is not {} p)continue;
            var d=new Vector2(x,z)-p.Tail;
            if(d.Dot(p.Along)<-60 || d.Dot(p.Along)>p.Long+60 || Abs(d.Dot(p.Along.Orthogonal()))>p.Half+60)continue;
            var g=GreenOf(p);
            float s=ShareOf(g,x,z);
            if(s>share && g.Y>0){share=s;level=g.Y;}
            if(AlongCliff && _alone.ContainsKey(p.Id) && new Vector2(x-g.X,z-g.Z).LengthSquared()<80*80){trim=true;if(share<=0)level=g.Y;}
        }
        height=level+.45f*Noise(x/17f+3,z/17f)+.16f*Noise(x/5.3f,z/5.3f+9);
        return share;
    }
    internal bool NearGreen(Vector2 at,float reach)
    {
        if(!Grassy)return false;
        int gi=(int)Floor(at.X/SummitGrid),gj=(int)Floor(at.Y/SummitGrid);
        for(int b=gj-1;b<=gj+1;b++)for(int a=gi-1;a<=gi+1;a++)
            if(ProwIn(a,b,0) is {} p && Abs((at-p.Tail).Dot(p.Along.Orthogonal()))<p.Half+60 && GreenOf(p) is var g && at.DistanceTo(new(g.X,g.Z))<reach)return true;
        return false;
    }

    private float ClimbLand(int x,int z,float inland,float distance,float finest,out bool path)
    {
        path=false;_keptClear=false;
        float swell=4.5f*Noise(x/270f-9,z/270f+21)+1.3f*Noise(x/46f+5,z/46f)
            +.38f*Noise(x/17f+31,z/17f)+.17f*Noise(x/7.5f,z/7.5f);
        if(inland<=12)return inland*.105f;
        Bend(x,z,out var wx,out var wz);
        const float wider=Spacing/Pace;
        float gx=(wx*_bz-wz*_bx)*_inverse*wider,gz=(wz*_ax-wx*_az)*_inverse*wider;
        int i=(int)Floor(gx),j=(int)Floor(gz);
        float fx=gx-i,fz=gz-j,u=fx*fx*(3-2*fx),v=fz*fz*(3-2*fz);
        var c=ClimbPatch(i,j);
        float stretch=Mix(Mix(c.StretchA,c.StretchB,u),Mix(c.StretchC,c.StretchD,u),v);
        float rise=Math.Clamp((inland-12)/(218*stretch),0,1),upland=rise*rise*(3-2*rise);
        float height=Mix(inland*.105f,Upland+swell,upland);
        float relief=Ease(16,16+124*stretch,inland)*Ease(16,40,distance);
        if(relief<=0)return height;
        float mean=Mix(Mix(c.A,c.B,u),Mix(c.C,c.D,u),v),mw=Ease(12,34,mean);
        float gate=Ease(48,66,inland)*Ease(28,40,distance);
        if(gate>0)gate*=Max(Broken(x,z),mw);
        float slope=.105f*(1-upland)+(Upland-inland*.105f)*6*rise*(1-rise)/(218*stretch);
        float lift=ClimbRelief(x,z,c,fx,fz,gate,slope,mw,out float aside,out float clear,out float flat);
        path=gate>0 && aside<PathCore;
        // The level top of a summit is part of the cliffs the shelves are cut into.
        float shared=0;
        if(AlongCliff && Sparse && gate>0 && !_surveying)
        {
            shared=Green(x,z,out float top,out bool trim);
            if(shared>0 || trim)
            {
                top=(top-height-mw*Swelling(new(x,z)))/relief;
                if(trim)lift=Min(lift,_levels.Tread(_levels.Band(top)-1)+.5f);
                lift=Mix(lift,top,shared);
            }
        }
        if(Sparse && gate>0 && !_surveying)
        {
            float shelf=Shelve(x,z,ref lift);
            aside=Min(aside,shelf);path|=shelf<PathCore;clear=Min(clear,Max(0,shelf-1.2f));
        }
        _keptClear=clear<OpenStrip;
        height+=relief*lift;
        if(mw<=0)return height;
        // The same ledge lies higher in one place than in another.
        height+=mw*(15*Swell(x/540f+11,z/540f)+5*Swell(x/190f-3,z/190f));
        float crag=Crags?CragAt(x,z,finest):0;
        if(finest<9)height+=(1-shared)*mw*Ground(x,z,Min(aside,clear),flat,1-Ease(-70,-40,crag-height),finest);
        float level=0;
        float green=AlongCliff && Sparse?0:Green(x,z,out level,out _);
        if(green>0)height=Mix(height,level,green);
        if(crag>height)
        {
            // Straight up from the foot, so that nobody mistakes it for a slope.
            float over=crag-height;
            height+=over+7*Ease(0,4.5f,over);
            path=false;
        }
        return height;
    }

    // What lies on a ledge: hummocks, hollows and knolls of bedrock, off the ways.
    private float Ground(float x,float z,float aside,float flat,float open,float finest)
    {
        float calm=Ease(2.4f,9,aside);
        float h=(.25f+.75f*calm)*(.95f*Noise(x/19f,z/19f+5)+.42f*Noise(x/7.7f-3,z/7.7f)+(finest<2?.13f*Noise(x/2.9f,z/2.9f):0));
        float room=Ease(6,10,aside)*flat*open;
        if(room<=0)return h;
        // Knolls break off along beds and stand in groups.
        float p=.72f*Noise(x/13f+61,z/13f)+.28f*Noise(x/5.3f,z/5.3f-19)+.30f*Swell(x/75+5,z/75);
        float tall=1.7f*Ease(.40f,.46f,p)+1.3f*Ease(.52f,.57f,p)+.9f*Ease(.64f,.68f,p);
        return h+room*tall;
    }

    // Sharp ridges of bare rock. A crest runs from horn to horn with notches in
    // between, and ribs run down from every horn with a gully beside each. All of
    // it is steeper than anybody can stand on.
    private readonly record struct Spine(float X,float Z,float Top,float DX,float DZ,float Drop,float Sag,float Steep);
    private readonly ConcurrentDictionary<int,Spine[]> _crags=new();
    private Spine[] CragOf(Summit s)=>_crags.GetOrAdd(s.Id,_=>{
        var all=new List<Spine>();
        float Roll(int n)=>Hash(s.Id*7+n,n*13-5);
        // Broadside to the home coast, where they are first seen.
        var ridge=(s.Along*(s.Along.Y<0?-1:1)+new Vector2(-.35f,1.1f)).Normalized();
        void Chain(Vector2 middle,Vector2 along,float length,int horns,float peak,int salt)
        {
            var across=along.Orthogonal();
            var at=new Vector2[horns];var top=new float[horns];
            for(int n=0;n<horns;n++)
            {
                float t=horns==1?0:n/(horns-1f)-.5f;
                at[n]=middle+along*(t*length+13*Roll(salt+n))+across*22*Roll(salt+n+20);
                top[n]=peak-(n==(Roll(salt)>0?1:2)%horns?0:38+62*(.5f+.5f*Roll(salt+n+40)));
            }
            void Add(Vector2 a,Vector2 b,float t0,float t1,float sag,float steep)=>all.Add(new(a.X,a.Y,t0,b.X-a.X,b.Y-a.Y,t1-t0,sag,steep));
            for(int n=0;n+1<horns;n++)Add(at[n],at[n+1],top[n],top[n+1],at[n].DistanceTo(at[n+1])*(.55f+.18f*Roll(salt+n+60)),2.5f);
            for(int n=0;n<horns;n++)
            for(int k=0;k<4;k++)
            {
                // Two ribs down either side, spread like fingers.
                float side=k<2?1:-1,turn=(k%2==0?-1:1)*(.42f+.22f*Roll(salt+n*4+k+80)),fall=1.72f+.24f*Roll(salt+n*4+k+120);
                var way=(across*side).Rotated(turn);
                float far=(top[n]-255)/fall;
                Add(at[n],at[n]+way*far,top[n],255,0,2.9f);
            }
        }
        float height=Mix(462,528,Ease(930,1400,s.Room));
        Chain(s.At,ridge,.80f*s.Long,s.Long>250?4:3,height,0);
        if(s.Room>1000 && Roll(301)>-.3f)
            Chain(s.At+ridge.Orthogonal()*(Roll(302)>0?1:-1)*(292+20*Roll(303))+ridge*60*Roll(304),ridge.Rotated(.5f*Roll(305)),56,2,372+18*Roll(306),400);
        return all.ToArray();
    });
    private bool HasCrag(Summit s)=>s.Room>=930;
    private float CragAt(float x,float z,float finest)
    {
        float most=-1e9f;
        int gi=(int)Floor(x/SummitGrid),gj=(int)Floor(z/SummitGrid);
        bool near=false;
        for(int n=0;n<9 && !near;n++){var s=SummitIn(gi-1+n%3,gj-1+n/3);near=HasCrag(s) && s.At.DistanceTo(new(x,z))<460;}
        if(!near)return most;
        float bx=x+13*Swell(x/97+3,z/97)+6*Swell(x/39,z/39+9)+(finest<9?2.4f*Noise(x/13f,z/13f+31):0);
        float bz=z+13*Swell(x/97-8,z/97+5)+6*Swell(x/39+7,z/39)+(finest<9?2.4f*Noise(x/13f-17,z/13f):0);
        for(int n=0;n<9;n++)
        {
            var s=SummitIn(gi-1+n%3,gj-1+n/3);
            if(!HasCrag(s) || s.At.DistanceTo(new(x,z))>=460)continue;
            foreach(var e in CragOf(s))
            {
                float ax=bx-e.X,az=bz-e.Z,run=e.DX*e.DX+e.DZ*e.DZ;
                float t=Math.Clamp((ax*e.DX+az*e.DZ)/run,0,1);
                float ox=ax-t*e.DX,oz=az-t*e.DZ;
                float h=e.Top+e.Drop*t-e.Sag*4*t*(1-t)*(1-t*(1-t))-e.Steep*Sqrt(ox*ox+oz*oz);
                most=Max(most,h);
            }
        }
        if(most<120)return most;
        // Beds of harder rock stand out as walls, with narrow sloping sills between them.
        float bed=most/17+.8f*Swell(x/120,z/120)+(finest<9?.18f*Noise(x/23f,z/23f):0),f=bed-Floor(bed);
        most+=8.5f*(Ease(.25f,.8f,f)-f)*(finest<20?1:0);
        return most+3.5f*Swell(x/27+5,z/27)*(finest<9?1:0);
    }
}
