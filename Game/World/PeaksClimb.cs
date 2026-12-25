using Godot;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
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
    const float KeptClimb=33,OpenClimb=62,Pace=88;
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
        public readonly float[] Cost=new float[Window*Window];
        public readonly PriorityQueue<int,float> Open=new();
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

    // How high the ground should stand, in metres above the upland. Only corners
    // ask, and what they get is limited afterwards by the ways between them.
    private float ClimbMass(float x,float z,float inland)
    {
        if(inland<=150)return 0;
        float wx=x+70*Swell(x/420+4,z/420-9),wz=z+70*Swell(x/420-31,z/420+6);
        // Broad valleys run into the mountain between its shoulders.
        float valley=1-Ease(.06f,.38f,Abs(Swell(wx/700+3,wz/700-5)));
        float ramp=Rate*(inland-170+120*Swell(x/390+2,z/390)+45*Swell(x/170,z/170+5))*(1-.52f*valley*Ease(150,420,inland));
        if(ramp<=0)return 0;
        // Slopes ease off into benches and steepen between them.
        ramp+=17*Steady.Sin(ramp/92*Tau+2.2f*Swell(x/600,z/600+8))*Ease(20,70,ramp);
        float land=Shoulder+34*Swell(x/330+7,z/330)+16*Swell(x/140,z/140+3)-140*valley;
        Around3(x,z,s=>{
            float dx=wx-s.At.X,dz=wz-s.At.Y,a=dx*s.Along.X+dz*s.Along.Y,b=dz*s.Along.X-dx*s.Along.Y;
            a=Max(0,Abs(a)-s.Long*.42f);
            // One side falls away faster than the other.
            b*=b>0?1.75f:.95f;
            float d=Sqrt(a*a+b*b)*(1+.22f*Swell(x/150+s.Id,z/150));
            land=Max(land,s.Top-.50f*d);
        });
        if(Crags)
        {
            land=Min(land,Shoulder+13+18*Swell(x/250+19,z/250));
            // Level ground all the way round the foot of a crag.
            land=Mix(land,Shoulder+13,Ease(-190,-80,CragAt(x,z,20)-Upland-Shoulder));
        }
        return Min(ramp,land);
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
                bool kept=d switch{0=>PathFrom(i+a,j+b,false),1=>PathFrom(i+a-1,j+b,false),2=>PathFrom(i+a,j+b,true),_=>PathFrom(i+a,j+b-1,true)};
                int to=n+da+db*Window;
                float next=_levels.Tread(_levels.Ledge(h+(h<30?22:kept?KeptClimb:OpenClimb)));
                if(next>=most[to])continue;
                most[to]=next;open.Enqueue(to,next);
            }
        }
        level=_levels.Ledge(most[self]);
        var info=new CornerInfo(_levels.Tread(level),ClimbCoast(memo,i,j).Climb,ClimbStretch(memo,i,j));
        memo.Corners[ClimbSlot(i,j)]=(i,j,info);
        return info;
    }

    // Kept edges that climb more than they may. There should be none.
    internal string OverSteep(int reach)
    {
        var memo=Climbing();var text="";int all=0,bad=0;
        for(int j=-reach;j<=reach;j++)for(int i=-reach;i<=reach;i++)foreach(bool down in new[]{false,true})
        {
            if(!PathFrom(i,j,down))continue;
            float a=ClimbCorner(memo,i,j).Height,b=down?ClimbCorner(memo,i,j+1).Height:ClimbCorner(memo,i+1,j).Height;
            all++;if(Abs(a-b)<=(Min(a,b)<30?22:KeptClimb)+.1f)continue;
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
        foreach(var (x,z,down) in Around)
        {
            if(!PathFrom(i+x,j+z,down))continue;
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
            c.PassX[c.Passes]=p+.5f-Steady.Sin(Steady.Asin(1-2*u)/3);
            c.PassZ[c.Passes++]=q+.5f-Steady.Sin(Steady.Asin(1-2*v)/3);
        }
        return c;
    }

    // As Relief, with levels of any height. Aside is the distance to the middle of
    // a way, and flat is one on a ledge away from the cliffs above and below it.
    private float ClimbRelief(int x,int z,Patch c,float fx,float fz,float gate,float slope,float mw,out float aside,out float flat)
    {
        float u=fx*fx*(3-2*fx),v=fz*fz*(3-2*fz);
        float a=c.B-c.A,b=c.D-c.C,top=c.A+a*u,bottom=c.C+b*u,level=Mix(top,bottom,v);
        flat=1;
        float px=fx+.05f*Noise(x/33f+71,z/33f),pz=fz+.05f*Noise(x/33f,z/33f-37),near=0;
        // A way lies level from side to side, however steep the slope it crosses.
        float bed=0,share=0;
        void Lie(float height,float metric){float w=1/(metric*metric);bed+=w*height;share+=w;}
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
        for(int q=0;q<4;q++)
        {
            float metric=Max(ClimbMetric(px-(q&1),pz-(q>>1)),.01f);
            near+=junction/metric;
            Lie(q switch{0=>c.A,1=>c.B,2=>c.C,_=>c.D},metric);
        }
        aside=1/Sqrt(near);
        level=Mix(bed/share,level,Mix(1,Ease(3,10,aside),mw));
        if(gate<=0)return level;
        gate*=1-Ease(.22f,.38f,slope*Mix(Mix(c.ClimbA,c.ClimbB,fx),Mix(c.ClimbC,c.ClimbD,fx),fz));
        if(gate<=0)return level;
        float dx=Mix(a,b,v)*6*fx*(1-fx),dz=(bottom-top)*6*fz*(1-fz);
        float grade=Max(Sqrt(Max(0,dx*dx+dz*dz-2*SkewCos*dx*dz))/(Pace*SkewSin),.05f);
        float half=PathHalf+.6f*Noise(x/19f+8,z/19f-61);
        // A steep way needs a longer bank beside it, or no ledge could be stepped onto from it.
        float strength=gate*Ease(half,half+Mix(PathSide,6.5f,mw),aside);
        for(int n=0;n<c.Passes;n++)
            strength*=Ease(2.5f,15,Sqrt(ClimbMetric(fx-c.PassX[n],fz-c.PassZ[n])));
        if(strength<=0)return level;

        int k=_levels.Face(level);
        float low=_levels.Tread(k-1),high=_levels.Tread(k),rise=high-low;
        // A slope steeper than a way is always cut, or it would be one long slide.
        float cliffs=Cliffs-.30f*mw-1.1f*Ease(.36f,.56f,grade);
        strength*=Ease(cliffs-.19f,cliffs+.19f,.62f*Noise(x/43f+k*13.7f,z/43f-k*7.3f)
            +((k&1)!=0?-.5f:.5f)*Noise(x/88f-19,z/88f+52));
        if(strength<=0)return level;
        // Wander in proportion to the height of the face, or shelves would form in it.
        float size=Max(1,rise/6.3f),steep=2.7f+.8f*Noise(x/23f-k*5.1f,z/23f+40)+.5f*mw;
        float w=Min(.5f*rise/steep*grade,.15f*rise);
        float up=w*(1+.45f*Noise(x/(8f*size)+k*2.9f,z/(8f*size))),down=w*(1.1f+.5f*Noise(x/(10f*size)-k*6.1f,z/(10f*size)));
        float shift=size*(2.6f*Noise(x/(31f*size)-k*2.3f,z/(31f*size)+k*4.9f)
            +1.3f*(.9f-2f*Abs(Noise(x/(24f*size)+k*3.1f,z/(24f*size)))))
            +.9f*(.5f-Abs(Noise(x/11f-k*1.7f,z/11f)))+.25f*Noise(x/5.1f,z/5.1f+k*9.7f);
        float limit=.31f*rise-1.6f*w;
        float center=Math.Clamp(_levels.Break(k),low+.47f*rise,high-.47f*rise)+Math.Clamp(shift*grade,-limit,limit);
        float t=Math.Clamp((level-center+down)/(up+down),0,1);
        t=Mix(t,t*t*(3-2*t),.6f);
        // Metres to the nearer edge of the face.
        float away=Max(level-center-up,center-down-level)/grade;
        flat=Mix(1,Ease(4.5f,8.5f,away),strength);
        return level+strength*.93f*(low+rise*t-level);
    }

    private float ClimbLand(int x,int z,float inland,float distance,float finest,out bool path)
    {
        path=false;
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
        float lift=ClimbRelief(x,z,c,fx,fz,gate,slope,mw,out float aside,out float flat);
        path=gate>0 && aside<PathCore;
        height+=relief*lift;
        if(mw<=0)return height;
        // The same ledge lies higher in one place than in another.
        height+=mw*(15*Swell(x/540f+11,z/540f)+5*Swell(x/190f-3,z/190f));
        float crag=Crags?CragAt(x,z,finest):0;
        if(finest<9)height+=mw*Ground(x,z,aside,flat,1-Ease(-70,-40,crag-height),finest);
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

    // Sharp ridges of bare rock, each a chain of horns with notches between them.
    private float CragAt(float x,float z,float finest)
    {
        float most=-1e9f;
        int gi=(int)Floor(x/SummitGrid),gj=(int)Floor(z/SummitGrid);
        float bx=x+17*Swell(x/110+3,z/110)+6*Swell(x/43,z/43+9),bz=z+17*Swell(x/110-8,z/110+5)+6*Swell(x/43+7,z/43);
        for(int gn=0;gn<9;gn++)
        {
            var s=SummitIn(gi-1+gn%3,gj-1+gn/3);
            // Only where the shoulders beneath can reach their full height.
            if(s.Room<720)continue;
            for(int chain=0;chain<2;chain++)
            {
                // The first is the main ridge. Some have a smaller one off to a side.
                if(chain>0 && (s.Room<950 || Hash(s.Id+chain,71)<-.1f))continue;
                float side=Hash(s.Id,83)>0?1:-1;
                var turn=s.Along.Rotated(chain*.4f*Hash(s.Id,chain+5));
                var across=new Vector2(-turn.Y,turn.X);
                var middle=s.At+chain*(across*side*(265+25*Hash(s.Id+chain,9))+turn*70*Hash(s.Id-chain,19));
                float dx=bx-middle.X,dz=bz-middle.Y,a=dx*turn.X+dz*turn.Y,b=dx*across.X+dz*across.Y;
                float length=(chain==0?.95f:.42f)*s.Long;
                if(Abs(a)>length*.5f+290 || Abs(b)>310)continue;
                int horns=chain==0?4:2;
                float peak=chain==0?Mix(455,525,Ease(720,1350,s.Room)):390;
                for(int n=0;n<horns-1;n++)
                {
                    float a0=length*(n/(horns-1f)-.5f),a1=length*((n+1)/(horns-1f)-.5f);
                    float b0=26*Hash(s.Id+n,chain+41),b1=26*Hash(s.Id+n+1,chain+41);
                    float t0=peak-46*(.5f+.5f*Hash(s.Id+n*7,chain+3)),t1=peak-46*(.5f+.5f*Hash(s.Id+n*7+7,chain+3));
                    float lx=a1-a0,lz=b1-b0,t=Math.Clamp(((a-a0)*lx+(b-b0)*lz)/(lx*lx+lz*lz),0,1);
                    float ex=a-a0-lx*t,ez=b-b0-lz*t,d=Sqrt(ex*ex+ez*ez);
                    // A notch hangs between two horns.
                    float notch=4*t*(1-t)*(.17f+.07f*Hash(s.Id-n,chain))*lx;
                    float steep=(ez>0?1.85f:2.35f);
                    // Ribs and gullies run down from the crest.
                    float along=a0+lx*t+(Abs(ez)>Abs(ex)?0:ex),away=Ease(3,26,d);
                    float rib=.5f-Abs(Swell(along/21+s.Id+(ez>0?40:0),d/95));
                    float fine=finest<9?.5f-Abs(Noise(along/8.3f+s.Id+(ez>0?40:0),d/40)):0;
                    float h=Mix(t0,t1,t)-notch-steep*d+away*(17*rib+5*fine);
                    // Beds of harder rock stand out as short walls.
                    float bed=h/13+.5f*Swell(x/80,z/80),f=bed-Floor(bed);
                    h+=(finest<9?1:0)*3.2f*(Ease(.55f,.85f,f)-f);
                    most=Max(most,h);
                }
            }
        }
        return most;
    }
}
