using Godot;
using System;
using static System.MathF;

public partial class Coast
{
    public bool Continental { get; private set; }
    internal bool ShoreStart { get; private set; }
    internal Vector2 Seaward { get; private set; }
    // Single-precision scene coordinates can still distinguish metre samples
    // throughout this range. Leave headroom for tile aprons and actor goals.
    internal const int CoordinateLimit = 1 << 23;
    internal const int Region = 4608;
    private Vector2I _origin;
    private float _landingHeight;

    // Stagger rows independently, then scatter their cores on both axes.
    // A core can be at most 1,040 m outside its nominal position.
    private int RowShift(int row) => (int)(Hash(875,row)*(Region/2));
    private Vector2I Core(int i,int j) => new(
        i*Region+RowShift(j)+(int)(Hash(i+785,j)*1040),
        j*Region+(int)(Hash(i,j-347)*1040));

    // Signed coastal field, positive inland. A 3x3 neighbourhood includes
    // every core able to reach this point, even across a staggered row.
    private float Inland(int x,int z)
    {
        int row=(int)Floor((z+Region/2)/(float)Region);
        float nearest=float.PositiveInfinity,next=float.PositiveInfinity;
        int i=0,j=0;
        for(int r=row-1;r<=row+1;r++)
        {
            int col=(int)Floor((x-RowShift(r)+Region/2)/(float)Region);
            for(int c=col-1;c<=col+1;c++)
            {
                var core=Core(c,r);
                float dx=x-core.X,dz=z-core.Y;
                float d=dx*dx+dz*dz;
                if(d<nearest){next=nearest;nearest=d;i=c;j=r;}
                else next=Min(next,d);
            }
        }
        float distance=Sqrt(nearest);
        if(distance>=1980)return -100;
        float radius=1380+230*Hash(i-51,j+71)
            +425*Noise(x/670f+8,z/670f-13)
            +165*Noise(x/261f-27,z/261f+63)
            +54*Noise(x/97f,z/97f)
            +13*Noise(x/31f-7,z/31f);
        // Where two large landforms approach, carve a channel along
        // their shared divide. Even at low tide there is no land bridge.
        float channel=(Sqrt(next)-distance)*.5f-190+63*Noise(x/224f,z/224f);
        return Min(Math.Clamp(radius,860,1880)-distance,channel);
    }

    // Format 9 keeps its inland origin so builds and saved positions stay put.
    // Walk a seeded bearing outward until the first coast approaches a ~300 m
    // disk. This is a handful of scalar probes, not a generated spawn region.
    private void StartContinent()
    {
        var core=Core(0,0);
        var bearing=Vector2.FromAngle(PI*Hash(782,618));
        _origin=core;
        for(int r=400;r<=Region/2;r+=24)
        {
            var candidate=core+(Vector2I)(bearing*r);
            bool safe=true;
            for(int k=0;k<40;k++)
            {
                var p=candidate+(Vector2I)(Vector2.FromAngle(k*Tau/40)*300);
                if(Inland(p.X,p.Y)<20){safe=false;break;}
            }
            if(!safe)break;
            _origin=candidate;
        }
        // Select a gentle landing before applying the clearing. Surveying
        // this small area only needs the woodland layer.
        float best=float.PositiveInfinity;
        for(int i=0;i<32;i++)
        {
            var p=(Vector2I)(Vector2.FromAngle(Hash(i,413)*PI)*(23+16*Hash(i,942)));
            float h=WoodlandHeight(p.X,p.Y), score=0;
            for(int j=0;j<8;j++)
            {
                var edge=p+(Vector2I)(Vector2.FromAngle(j*Tau/8)*14);
                score+=Abs(h-WoodlandHeight(edge.X,edge.Y));
            }
            if(score>=best)continue;
            best=score;
            Landing=p;
            _landingHeight=h;
        }
    }

    // Survey the coast without loading any tiles. Prefer a stretch with
    // room inland for camp and open water beyond both ends of the beach.
    private const int BeachDistance=30;
    private void StartBySea()
    {
        var core=Core(0,0);
        Landing=(Vector2I)(Vector2.FromAngle(PI*Hash(619,413))*(18+10*Hash(731,942)));
        float best=float.PositiveInfinity;
        for(int i=0;i<16;i++)
        {
            var dir=Vector2.FromAngle(PI*Hash(782,618)+i*Tau/16);
            int r=800;
            for(;r<1980;r+=8)
            {
                var p=core+(Vector2I)(dir*r);
                if(Inland(p.X,p.Y)<=0)break;
            }
            var shore=core+(Vector2I)(dir*(r-4));
            float error=0;
            for(int side=-32;side<=32;side+=32)
            for(int depth=-64;depth<=64;depth+=32)
            {
                var p=shore+(Vector2I)(dir.Orthogonal()*side-dir*depth);
                error+=Abs(Inland(p.X,p.Y)-depth);
            }
            if(error>=best)continue;
            best=error;
            Seaward=dir;
            _origin=shore-(Vector2I)(dir*BeachDistance)-(Vector2I)Landing;
        }
        _landingHeight=2.65f;
    }

    private bool BeachApproach(float x,float z)
    {
        var offset=new Vector2(x,z)-Landing;
        float ahead=offset.Dot(Seaward);
        return ahead>0 && ahead<BeachDistance+5 && Abs(offset.Cross(Seaward))<6+.22f*ahead;
    }

    private float CoastalField(int x,int z)
    {
        float inland=Inland(x+_origin.X,z+_origin.Y);
        if(!ShoreStart)return inland;
        // The noisy radial field isn't a distance in metres. Blend in a
        // local beach profile along the walk from camp to the shallows.
        // Even a deeply indented coast leaves the entire clearing dry.
        var offset=new Vector2(x,z)-Landing;
        float ahead=offset.Dot(Seaward);
        float gap=offset.DistanceTo(Seaward*Math.Clamp(ahead,0,BeachDistance+20));
        if(gap>=40)return inland;
        float beach=BeachDistance-ahead+3*Noise(offset.Cross(Seaward)/17,17);
        return Mix(beach,inland,Ease(14,40,gap));
    }

    internal enum Biome { Ocean, Woodland }
    private static Biome SelectBiome(float inland) => inland<=0 ? Biome.Ocean : Biome.Woodland;
    internal Biome BiomeAt(int x,int z) => SelectBiome(CoastalField(x,z));

    private float WoodlandHeight(int x,int z)
    {
        float ridge=.42f-Abs(Noise(x*.014f+51,z*.014f-23));
        return 15+8.5f*Noise(x*.009f-9,z*.009f+21)+4*ridge+
            1.35f*Noise(x*.029f+5,z*.029f)+.22f*Noise(x*.087f,z*.087f);
    }

    private float NaturalVertex(int x,int z)
    {
        float inland=CoastalField(x,z);
        if(SelectBiome(inland)==Biome.Ocean)return Max(-9,inland*.105f);
        float land=WoodlandHeight(x,z);
        float distance=Landing.DistanceTo(new(x,z));
        if(!ShoreStart && distance<48)
        {
            float pad=_landingHeight+.04f*Noise(x*.149f,z*.149f);
            float limit=.05f+.33f*Max(0,distance-10);
            land=Math.Clamp(Mix(pad,land,Ease(10,36,distance)),pad-limit,pad+limit);
        }
        // A shallow apron meets sea level continuously on either side.
        float height=Mix(inland*.105f,land,Ease(12,144,inland));
        if(ShoreStart && distance<24)
        {
            float pad=_landingHeight+.04f*Noise(x*.149f,z*.149f);
            return Mix(pad,height,Ease(10,24,distance));
        }
        return height;
    }
}
