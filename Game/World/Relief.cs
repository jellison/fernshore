using System;
using static System.MathF;

// Broken ground on the continents. A smooth lattice of hills is cut into levels
// about six metres apart. The steep side of each level is a face nobody can
// walk up. The way between levels follows the edges of the lattice, where the
// hill keeps its natural slope.
//
// Why nothing is ever cut off.
// 1. Every lattice corner stands on a level and has a path. The kept edges join
//    all corners into one network, so any level that reaches a corner or crosses
//    a kept edge is connected.
// 2. A saddle half way up a face becomes a pass instead of a stranded shelf.
// 3. The outline of a face wanders, but its offset changes by less than a metre
//    per metre. The ground therefore keeps rising all the way up a face, and no
//    shelf can form part way.
// 4. Where the coast itself climbs steeply, there are no faces.
// 5. No way is steeper than an animal can climb. Neighboring corners are at most
//    two levels apart, and the land rises more slowly where the coast climbs fast.
// Plants and rocks keep a pack animal's width from every face. See Rocks.cs.
public partial class Coast
{
    private const float Spacing=58, Amplitude=10.4f, Step=6.3f, Uneven=.28f, Upland=21,
        PathHalf=3.2f, PathCore=2.4f, PathSide=2.6f, Junction=6, Cliffs=-.5f, Smooth=.44f, Skew=1.2f, Usual=1.4f;
    // Steeper than this and a loaded animal is not expected to climb it.
    internal const float Climbable=.74f;
    private static readonly float SkewCos=Steady.Cos(Skew), SkewSin=Steady.Sin(Skew);

    private sealed class Patch
    {
        public int I=int.MinValue,J,Paths,Passes;
        public float A,B,C,D;                       // corners 00 10 01 11
        public float ClimbA,ClimbB,ClimbC,ClimbD;
        public float StretchA,StretchB,StretchC,StretchD;
        public readonly float[] PathX=new float[12],PathZ=new float[12],PassX=new float[9],PassZ=new float[9];
        public readonly bool[] Down=new bool[12];
        public Track[] Tracks;public readonly int[] PassFace=new int[9];public readonly float[] PassLevel=new float[9]; // Look E2.
    }
    // Where a corner lies, and what the coastal field does there.
    private readonly record struct Coastal(float X,float Z,float Inland,float Climb);
    private readonly record struct CornerInfo(float Height,float Climb,float Stretch);
    // Direct-mapped memo. It only saves work, so eviction order cannot matter.
    // Each thread has its own, because tiles are surveyed ahead in parallel.
    private sealed class Memo
    {
        public Coast Owner;
        public int Survey;
        public readonly Patch[] Patches=new Patch[256];
        public readonly (int I,int J,CornerInfo Info)[] Corners=new (int,int,CornerInfo)[1024];
        public readonly (int I,int J,int Level)[] Levels=new (int,int,int)[1024];
        public readonly (int I,int J,Coastal At)[] Coasts=new (int,int,Coastal)[1024];
    }
    [ThreadStatic] private static Memo _memo;
    private float _ax,_az,_bx,_bz,_inverse;
    private int _survey;

    private void PrepareRelief()
    {
        _survey++;
        float turn=PI*Hash(3301,-877);
        _ax=Steady.Cos(turn)*Spacing;_az=Steady.Sin(turn)*Spacing;
        _bx=Steady.Cos(turn+Skew)*Spacing;_bz=Steady.Sin(turn+Skew)*Spacing;
        _inverse=1/(_ax*_bz-_az*_bx);
        if(Stepped){_levels=new(this);_summits.Clear();_prows.Clear();_greens.Clear();_networks.Clear();_crags.Clear();}
    }
    private Memo Recall()
    {
        var memo=_memo;
        if(memo?.Owner==this && memo.Survey==_survey)return memo;
        _memo=memo=new Memo{Owner=this,Survey=_survey};
        for(int i=0;i<memo.Patches.Length;i++)memo.Patches[i]=new Patch();
        Array.Fill(memo.Corners,(int.MinValue,0,default));
        Array.Fill(memo.Levels,(int.MinValue,0,0));
        Array.Fill(memo.Coasts,(int.MinValue,0,default));
        return memo;
    }

    // One in broken ground, zero in the smooth regions.
    private float Broken(float x,float z) => 1-Ease(Smooth-.09f,Smooth+.09f,
        .8f*Noise(x/330+91,z/330-44)+.3f*Noise(x/104-15,z/104+6));

    // Both partial derivatives of each offset sum to under .5, so the map never folds.
    private void Warp(float x,float z,out float wx,out float wz)
    {
        wx=x+16.5f*Noise(x/230+3,z/230+77)+6.2f*Noise(x/67-31,z/67+9);
        wz=z+16.5f*Noise(x/230-58,z/230+13)+6.2f*Noise(x/67+47,z/67-29);
    }

    private float Break(int k) => (k+Uneven*Hash(k+77,5531))*Step;
    private float Tread(int k) => .5f*(Break(k)+Break(k+1));

    private static int Slot(int i,int j) => ((i&31)<<5)|(j&31);
    private CornerInfo Corner(Memo memo,int i,int j)
    {
        ref var slot=ref memo.Corners[Slot(i,j)];
        if(slot.I==i && slot.J==j)return slot.Info;
        // A way between corners three levels apart would be too steep to climb.
        int level=Wish(memo,i,j),lowest=level;
        for(int q=-1;q<=1;q++)for(int p=-1;p<=1;p++)lowest=Math.Min(lowest,Wish(memo,i+p,j+q));
        slot=(i,j,new(Tread(Math.Min(level,lowest+2)),CoastAt(memo,i,j).Climb,Stretch(memo,i,j)));
        return slot.Info;
    }
    private int Wish(Memo memo,int i,int j)
    {
        ref var slot=ref memo.Levels[Slot(i,j)];
        if(slot.I!=i || slot.J!=j)slot=(i,j,CornerLevel(memo,i,j));
        return slot.Level;
    }
    private Coastal CoastAt(Memo memo,int i,int j)
    {
        ref var slot=ref memo.Coasts[Slot(i,j)];
        if(slot.I==i && slot.J==j)return slot.At;
        float px=i*_ax+j*_bx,pz=i*_az+j*_bz,x=px,z=pz;
        for(int n=0;n<4;n++){Warp(x,z,out var wx,out var wz);x+=px-wx;z+=pz-wz;}
        int X=(int)x,Z=(int)z;
        float sx=CoastalField(X+24,Z)-CoastalField(X-24,Z),sz=CoastalField(X,Z+24)-CoastalField(X,Z-24);
        slot=(i,j,new(x,z,CoastalField(X,Z),Sqrt(sx*sx+sz*sz)/48));
        return slot.At;
    }
    // The coastal field is no distance in metres and climbs up to four times as
    // fast in places. Stretch whatever follows it by about this much there, so
    // that the ground needs the same room to rise as on any other coast. It
    // follows the fastest climb nearby, but changes slowly, or it would tilt the
    // ground by itself.
    private float Stretch(Memo memo,int i,int j)
    {
        Span<float> peak=stackalloc float[9];
        for(int q=-2;q<=2;q++)for(int p=-2;p<=2;p++)
        {
            float climb=CoastAt(memo,i+p,j+q).Climb;
            for(int n=0;n<9;n++)
                if(Math.Abs(n%3-1-p)<=1 && Math.Abs(n/3-1-q)<=1)peak[n]=Max(peak[n],climb);
        }
        float sum=0;
        foreach(float climb in peak)sum+=climb;
        return Max(1,sum/(9*Usual));
    }
    // The level a corner would stand on by itself.
    private int CornerLevel(Memo memo,int i,int j)
    {
        var (x,z,inland,climb)=CoastAt(memo,i,j);
        float h=Hash(i+4177,j-2953);
        h*=1.5f-.5f*h*h;
        float v=h*Amplitude*Mix(.35f,1,Broken(x,z));
        float dx=x-Landing.X,dz=z-Landing.Y;
        v*=Ease(30,130,inland/Max(1,climb))*Ease(20,70,Sqrt(dx*dx+dz*dz));
        float low=Min(0,4.5f-Upland*Ease(12,12+218*Stretch(memo,i,j),inland))-.45f*Step;
        v=Max(v,low);
        float best=1e9f;
        int k=(int)Floor(v/Step),level=k;
        for(int q=k-2;q<=k+2;q++)
        {
            float y=Tread(q);
            if((Abs(y)<=Amplitude || v>Amplitude) && y>=low && Abs(y-v)<Abs(best-v)){best=y;level=q;}
        }
        return level;
    }

    private bool PathFrom(int i,int j,bool down)
    {
        int bi=i>>1,bj=j>>1;
        if(down && (j&1)!=0)return Hash(bi-631,bj+1289)>0==((i&1)!=0);
        if(!down && (i&1)!=0)return Hash(bi+2203,bj+331)>0==((j&1)!=0);
        int q=(int)((Hash(bi+911,bj-407)*.5f+.5f)*4);
        return q!=(down?i&1:2+(j&1));
    }

    private static readonly (int X,int Z,bool Down)[] Around={
        (0,0,true),(1,0,true),(0,0,false),(0,1,false),(0,-1,true),(1,-1,true),(0,1,true),(1,1,true),
        (-1,0,false),(-1,1,false),(1,0,false),(1,1,false)};

    private Patch PatchAt(int i,int j)
    {
        var memo=Recall();
        var c=memo.Patches[((i&15)<<4)|(j&15)];
        if(c.I==i && c.J==j)return c;
        c.I=i;c.J=j;c.Paths=c.Passes=0;
        (c.A,c.ClimbA,c.StretchA)=Corner(memo,i,j);(c.B,c.ClimbB,c.StretchB)=Corner(memo,i+1,j);
        (c.C,c.ClimbC,c.StretchC)=Corner(memo,i,j+1);(c.D,c.ClimbD,c.StretchD)=Corner(memo,i+1,j+1);
        foreach(var (x,z,down) in Around)
        {
            if(!PathFrom(i+x,j+z,down))continue;
            c.PathX[c.Paths]=x;c.PathZ[c.Paths]=z;c.Down[c.Paths++]=down;
        }
        for(int q=-1;q<=1;q++)
        for(int p=-1;p<=1;p++)
        {
            float a=Corner(memo,i+p,j+q).Height,b=Corner(memo,i+p+1,j+q).Height,e=Corner(memo,i+p,j+q+1).Height,d=Corner(memo,i+p+1,j+q+1).Height;
            float twist=a+d-b-e;
            if(Abs(twist)<.5f)continue;
            float u=(a-e)/twist,v=(a-b)/twist;
            if(u<=0 || u>=1 || v<=0 || v>=1)continue;
            float level=a+(b-a)*u;
            int k=(int)Floor(level/Step);
            if(level>=Tread(k))k++;
            if(Abs(level-Break(k))>.42f*(Tread(k)-Tread(k-1)))continue;
            c.PassX[c.Passes]=p+.5f-Steady.Sin(Steady.Asin(1-2*u)/3);
            c.PassZ[c.Passes++]=q+.5f-Steady.Sin(Steady.Asin(1-2*v)/3);
        }
        return c;
    }

    // Squared length of a lattice offset, in square metres.
    private static float Metric(float x,float z) => Spacing*Spacing*Max(0,x*x+z*z+2*SkewCos*x*z);

    // Height above the upland, cut into levels where the gate is open. The path
    // is the middle of a way up, as wide as a loaded animal needs.
    private float Relief(int x,int z,Patch c,float fx,float fz,float gate,float slope,out bool path)
    {
        path=false;
        float u=fx*fx*(3-2*fx),v=fz*fz*(3-2*fz);
        float a=c.B-c.A,b=c.D-c.C,top=c.A+a*u,bottom=c.C+b*u,level=Mix(top,bottom,v);
        if(gate<=0)return level;
        // A coast that already climbs on its own has no room for a face as well.
        gate*=1-Ease(.22f,.38f,slope*Mix(Mix(c.ClimbA,c.ClimbB,fx),Mix(c.ClimbC,c.ClimbD,fx),fz));
        if(gate<=0)return level;
        float dx=Mix(a,b,v)*6*fx*(1-fx),dz=(bottom-top)*6*fz*(1-fz);
        float grade=Max(Sqrt(Max(0,dx*dx+dz*dz-2*SkewCos*dx*dz))/(Spacing*SkewSin),.05f);

        float px=fx+.07f*Noise(x/26f+71,z/26f),pz=fz+.07f*Noise(x/26f,z/26f-37),near=0;
        for(int n=0;n<c.Paths;n++)
        {
            float ex=px-c.PathX[n],ez=pz-c.PathZ[n];
            if(c.Down[n])ez-=Math.Clamp(ez+SkewCos*ex,0,1);
            else ex-=Math.Clamp(ex+SkewCos*ez,0,1);
            near+=1/Max(Metric(ex,ez),.01f);
        }
        const float junction=Junction*Junction/(PathHalf*PathHalf);
        for(int q=0;q<4;q++)near+=junction/Max(Metric(px-(q&1),pz-(q>>1)),.01f);
        float half=PathHalf+.6f*Noise(x/19f+8,z/19f-61);
        float aside=1/Sqrt(near);
        path=aside<PathCore;
        float strength=gate*Ease(half,half+PathSide,aside);
        for(int n=0;n<c.Passes;n++)
            strength*=Ease(2.5f,15,Sqrt(Metric(fx-c.PassX[n],fz-c.PassZ[n])));
        if(strength<=0)return level;

        int k=(int)Floor(level/Step);
        if(level>=Tread(k))k++;
        float low=Tread(k-1),high=Tread(k),rise=high-low;
        strength*=Ease(Cliffs-.19f,Cliffs+.19f,.62f*Noise(x/43f+k*13.7f,z/43f-k*7.3f)
            +((k&1)!=0?-.5f:.5f)*Noise(x/88f-19,z/88f+52));
        if(strength<=0)return level;
        float steep=2.5f+.7f*Noise(x/23f-k*5.1f,z/23f+40);
        float w=Min(.5f*rise/steep*grade,.15f*rise);
        float up=w*(1+.45f*Noise(x/8f+k*2.9f,z/8f)),down=w*(1.1f+.5f*Noise(x/10f-k*6.1f,z/10f));
        // How far the face stands from its plain contour, in metres. Noise climbs
        // by at most three per cell, so these add up to less than one metre per
        // metre, with the widths above included. Keep it so when changing them.
        // A larger sum lets the ground turn level part way up the face.
        float shift=2.6f*Noise(x/31f-k*2.3f,z/31f+k*4.9f)
            +1.3f*(.9f-2f*Abs(Noise(x/24f+k*3.1f,z/24f)))+.25f*Noise(x/5.1f,z/5.1f+k*9.7f);
        float limit=.31f*rise-1.6f*w;
        float center=Math.Clamp(Break(k),low+.47f*rise,high-.47f*rise)+Math.Clamp(shift*grade,-limit,limit);
        float t=Math.Clamp((level-center+down)/(up+down),0,1);
        t=Mix(t,t*t*(3-2*t),.6f);
        return level+strength*.93f*(low+rise*t-level);
    }

    private float BrokenLand(int x,int z,float inland,float distance,out bool path)
    {
        path=false;
        float swell=4.5f*Noise(x/270f-9,z/270f+21)+1.3f*Noise(x/46f+5,z/46f)
            +.38f*Noise(x/17f+31,z/17f)+.17f*Noise(x/7.5f,z/7.5f);
        if(inland<=12)return inland*.105f;
        Warp(x,z,out var wx,out var wz);
        float gx=(wx*_bz-wz*_bx)*_inverse,gz=(wz*_ax-wx*_az)*_inverse;
        int i=(int)Floor(gx),j=(int)Floor(gz);
        float fx=gx-i,fz=gz-j,u=fx*fx*(3-2*fx),v=fz*fz*(3-2*fz);
        var c=PatchAt(i,j);
        float stretch=Mix(Mix(c.StretchA,c.StretchB,u),Mix(c.StretchC,c.StretchD,u),v);
        float rise=Math.Clamp((inland-12)/(218*stretch),0,1),upland=rise*rise*(3-2*rise);
        float height=Mix(inland*.105f,Upland+swell,upland);
        float relief=Ease(16,16+124*stretch,inland)*Ease(16,40,distance);
        if(relief<=0)return height;
        float gate=Ease(48,66,inland)*Ease(28,40,distance);
        if(gate>0)gate*=Broken(x,z);
        float slope=.105f*(1-upland)+(Upland-inland*.105f)*6*rise*(1-rise)/(218*stretch);
        return height+relief*Relief(x,z,c,fx,fz,gate,slope,out path);
    }
}
