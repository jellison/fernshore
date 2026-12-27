using System;
using static System.MathF;

// Broken ground on the continents. A smooth lattice of hills is cut into levels
// about six metres apart, and in the mountains 8 to 33. The steep side of each level
// is a face nobody can walk up, and nothing here says how to get past one. Ramps.cs
// plans the ways up for a whole land at once and Shelves.cs cuts them into the faces.
// Highlands.cs says where the ground wants to be a mountain.
//
// What keeps the ground fit for that.
// 1. A saddle half way up a face joins the ledges above it or those below, so it
//    neither leaves a stranded shelf nor opens a way that nobody planned.
// 2. The outline of a face wanders, but its offset changes by less than a metre
//    per metre. The ground therefore keeps rising all the way up a face, and no
//    shelf can form part way.
// 3. Where the coast itself climbs steeply, low ground has no faces. High ground is
//    too steep to do without them and has them everywhere.
// 4. Where there are none, an animal can climb the slope. Neighboring corners are
//    a few levels apart at most, and the land rises more slowly where the coast
//    climbs fast.
// Plants and rocks keep a pack animal's width from every face. See Rocks.cs.
public partial class Coast
{
    private const float Spacing=88, Amplitude=10.4f, Step=6.3f, Uneven=.28f, Upland=21,
        Smooth=.44f, Skew=1.2f, Usual=1.4f;
    // Steeper than this and a loaded animal is not expected to climb it.
    internal const float Climbable=.74f;
    private static readonly float SkewCos=Steady.Cos(Skew), SkewSin=Steady.Sin(Skew);
    // No face strays farther from its middle than this part of its height.
    private const float Reach=.31f;
    // Up to here the shore is a plain slope that depends on nothing else.
    private const float Shore=12;

    // The sides of a cell of the lattice, and what turns metres into cells.
    private float _ax,_az,_bx,_bz,_inverse;
    private void PrepareRelief()
    {
        float turn=PI*Hash(3301,-877);
        _ax=Steady.Cos(turn)*Spacing;_az=Steady.Sin(turn)*Spacing;
        _bx=Steady.Cos(turn+Skew)*Spacing;_bz=Steady.Sin(turn+Skew)*Spacing;
        _inverse=1/(_ax*_bz-_az*_bx);
        PrepareLevels();
    }

    // One in broken ground, zero in the smooth regions.
    private float Broken(float x,float z) => 1-Ease(Smooth-.09f,Smooth+.09f,
        .8f*Noise(x/330+91,z/330-44)+.3f*Noise(x/104-15,z/104+6));

    // Both partial derivatives of each offset sum to under .4, so the map never folds.
    private void Warp(float x,float z,out float wx,out float wz)
    {
        wx=x+12f*Noise(x/230+3,z/230+77)+3.6f*Noise(x/67-31,z/67+9);
        wz=z+12f*Noise(x/230-58,z/230+13)+3.6f*Noise(x/67+47,z/67-29);
    }

    // The height of a ledge, and of the middle of the face below it. Heights here
    // are measured from the upland, which lies at Upland once the shore has risen.
    // Woodland uses levels up to HighestLow. Above that mountains have low, middling
    // and tall cliffs by turns.
    private const int Lowest=-8,HighestLow=2,Levels=56;
    private readonly float[] _breaks=new float[Levels],_treads=new float[Levels];
    private float Break(int k)=>_breaks[k-Lowest];
    private float Tread(int k)=>_treads[k-Lowest];
    private void PrepareLevels()
    {
        float Low(int k)=>(k+Uneven*Hash(k+77,5531))*Step;
        for(int k=Lowest;k<Lowest+Levels;k++)
        {
            int n=k-Lowest;
            if(k<=HighestLow){_breaks[n]=Low(k);_treads[n]=.5f*(Low(k)+Low(k+1));continue;}
            // Three levels in a row add up to about the same, in changing order, so that
            // a slope loses little height to rounding.
            float roll=Hash(k/3+31,911);
            float rise=k switch{3=>8,4=>11,5=>13,_=>(k%3) switch{0=>roll>.2f?21:11,1=>roll>.2f?11:21,_=>31+1.5f*roll}};
            _treads[n]=_treads[n-1]+rise;
            _breaks[n]=_treads[n-1]+.5f*rise;
        }
    }
    // The face nearest to a height, named after the ledge above it.
    private int FaceAt(float y)
    {
        int k=Math.Max(Lowest,Math.Min(HighestLow+1,(int)Floor(y/Step)));
        while(y>=Tread(k))k++;
        return k;
    }

    // Squared length of a lattice offset, in square metres.
    private static float Metric(float x,float z) => Spacing*Spacing*Max(0,x*x+z*z+2*SkewCos*x*z);

    // Where a point lies on the lattice. The ground is Rest+Share*Level before any
    // face is cut, and Gate says how deep the faces are here. Away is the distance to
    // the edge of the nearest face, negative below it and zero on it.
    private readonly record struct Spot(float Rest,float Share,float Level,float Gate,Cell Cell,float X,float Z)
    {
        public float Away { get; init; }
    }

    private Spot SpotAt(int x,int z,float inland,float distance,Heights land)
    {
        float swell=4.5f*Noise(x/270f-9,z/270f+21)+1.3f*Noise(x/46f+5,z/46f)
            +.38f*Noise(x/17f+31,z/17f)+.17f*Noise(x/7.5f,z/7.5f);
        Warp(x,z,out var wx,out var wz);
        float gx=(wx*_bz-wz*_bx)*_inverse,gz=(wz*_ax-wx*_az)*_inverse;
        int i=(int)Floor(gx),j=(int)Floor(gz);
        float fx=gx-i,fz=gz-j,u=fx*fx*(3-2*fx),v=fz*fz*(3-2*fz);
        var c=land.CellAt(i,j);
        float stretch=Mix(Mix(c.A.Stretch,c.B.Stretch,u),Mix(c.C.Stretch,c.D.Stretch,u),v);
        float rise=Math.Clamp((inland-Shore)/(218*stretch),0,1),upland=rise*rise*(3-2*rise);
        float gate=Ease(48,66,inland)*Ease(28,40,distance);
        float level=Mix(Mix(c.A.Height,c.B.Height,u),Mix(c.C.Height,c.D.Height,u),v),high=Ease(12,34,level);
        // High ground is too steep to go without faces anywhere, and so is the foot of a
        // small mountain.
        float cut=Max(high,Mix(Mix(c.A.Sheer,c.B.Sheer,u),Mix(c.C.Sheer,c.D.Sheer,u),v));
        if(gate>0)gate*=Max(Broken(x,z),cut);
        // A coast that already climbs on its own has no room for a face as well.
        float slope=.105f*(1-upland)+(Upland-inland*.105f)*6*rise*(1-rise)/(218*stretch);
        if(gate>0)gate*=Max(cut,1-Ease(.22f,.38f,slope*Mix(Mix(c.A.Climb,c.B.Climb,fx),Mix(c.C.Climb,c.D.Climb,fx),fz)));
        // One ledge lies higher in one place than in another, or mountains would be layer cakes.
        if(high>0)swell+=high*(15*Swell(x/540f+11,z/540f)+5*Swell(x/190f-3,z/190f));
        return new(Mix(inland*.105f,Upland+swell,upland),Ease(16,16+124*stretch,inland)*Ease(16,40,distance),
            level,gate,c,fx,fz);
    }

    // The ground without any ramp.
    private float BareLand(int x,int z,Heights land)=>BareLand(x,z,CoastalField(x,z),land,out _);
    private float BareLand(int x,int z,float inland,Heights land,out Spot spot)
    {
        spot=default;
        // The shore is a plain slope that meets sea level on either side.
        float height=Max(-9,inland*.105f),distance=Landing.DistanceTo(new(x,z));
        if(inland>Shore)
        {
            spot=SpotAt(x,z,inland,distance,land);
            height=spot.Rest+spot.Share*Faced(x,z,spot,out float away);
            foreach(ref readonly var top in land.Mountains.AsSpan())height=Level(top,x,z,height);
            spot=spot with {Away=away};
        }
        if(inland<=0 || distance>=24)return height;
        float pad=LandingHeight+.04f*Noise(x*.149f,z*.149f);
        return Mix(pad,height,Ease(10,24,distance));
    }

    // How fast the uncut level rises at a spot, in metres per metre.
    private static float GradeOf(in Spot spot)
    {
        var c=spot.Cell;
        float fx=spot.X,fz=spot.Z,u=fx*fx*(3-2*fx),v=fz*fz*(3-2*fz);
        float dx=Mix(c.B.Height-c.A.Height,c.D.Height-c.C.Height,v)*6*fx*(1-fx);
        float dz=Mix(c.C.Height-c.A.Height,c.D.Height-c.B.Height,u)*6*fz*(1-fz);
        return Max(Sqrt(Max(0,dx*dx+dz*dz-2*SkewCos*dx*dz))/(Spacing*SkewSin),.05f);
    }
    // At least how far a face is from a spot that is on none, as far as the levels can
    // tell. The outline of a face strays from its middle by Reach at most.
    private float RoomAt(in Spot spot)
    {
        if(spot.Gate<=0)return 1000;
        if(Abs(spot.Away)<1000)return Abs(spot.Away);
        int k=FaceAt(spot.Level);
        return (Abs(spot.Level-Break(k))-Reach*(Tread(k)-Tread(k-1)))/GradeOf(spot);
    }

    // The level at a spot, cut into ledges where faces may stand.
    private float Faced(int x,int z,in Spot spot,out float away)
    {
        away=1000;
        var c=spot.Cell;
        float level=spot.Level,gate=spot.Gate,fx=spot.X,fz=spot.Z;
        if(gate<=0)return level;
        int k=FaceAt(level);
        float low=Tread(k-1),high=Tread(k),rise=high-low;
        float center=Math.Clamp(Break(k),low+.47f*rise,high-.47f*rise);
        bool saddle=false;
        foreach(var pass in c.Passes)saddle|=pass.Face==k;
        // No face wanders this far, so there is no need to find out where it is.
        if(!saddle && Abs(level-center)>=Reach*rise)
        {
            if(level<center)away=-1000;
            return level+gate*.93f*((level>center?high:low)-level);
        }

        float grade=GradeOf(spot);
        // On a steep side the ledges need all the room they can get.
        float tight=Ease(.35f,.8f,grade);
        float steep=2.7f+.8f*Noise(x/23f-k*5.1f,z/23f+40)+2.5f*tight;
        float w=Min(.5f*rise/steep*grade,.15f*rise);
        // How far the face stands from its plain contour, in metres. It wanders in
        // proportion to its height. Noise climbs by at most three per cell, so these
        // add up to less than one metre per metre. Keep it so when changing them. A
        // larger sum lets the ground turn level part way up the face.
        float size=Max(1,rise/Step);
        float up=w*(1+.45f*Noise(x/(8f*size)+k*2.9f,z/(8f*size))),down=w*(1.1f+.5f*Noise(x/(10f*size)-k*6.1f,z/(10f*size)));
        float shift=size*(2.6f*Noise(x/(31f*size)-k*2.3f,z/(31f*size)+k*4.9f)
            +1.3f*(.9f-2f*Abs(Noise(x/(24f*size)+k*3.1f,z/(24f*size)))))
            +.9f*(.5f-Abs(Noise(x/11f-k*1.7f,z/11f)))+.25f*Noise(x/5.1f,z/5.1f+k*9.7f);
        float limit=(Reach*rise-1.6f*w)*(1-.75f*tight);
        center+=Math.Clamp(shift*grade,-limit,limit);
        foreach(var pass in c.Passes)
        {
            if(pass.Face!=k)continue;
            float beside=1-Ease(0,44,Sqrt(Metric(fx-pass.X,fz-pass.Z)));
            if(beside<=0)continue;
            float freed=pass.Level>=Break(k)?Min(center,Max(pass.Level-.42f*rise,low+.05f*rise))
                :Max(center,Min(pass.Level+.42f*rise,high-.05f*rise));
            center=Mix(center,freed,beside);
        }
        up=Min(up,high-center);down=Min(down,center-low);
        away=level>center?Max(0,level-center-up)/grade:Min(0,level-center+down)/grade;
        float t=Math.Clamp((level-center+down)/(up+down),0,1);
        t=Mix(t,t*t*(3-2*t),.6f);
        return level+gate*.93f*(low+rise*t-level);
    }
}
