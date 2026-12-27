using Godot;
using System;
using System.Linq;
using static System.MathF;

public partial class Coast
{
    public bool Continental { get; private set; }
    internal Vector2 Seaward { get; private set; }
    // Single-precision scene coordinates can still distinguish metre samples
    // throughout this range. Leave headroom for tile aprons and actor goals.
    internal const int CoordinateLimit = 1 << 23;
    internal const int Region = 4608;
    // No land reaches this far from its core.
    private const int Farthest=1980;
    private Vector2I _origin;
    private const float LandingHeight=2.65f;

    // Stagger rows independently, then scatter their cores on both axes.
    // A core can be at most 1,040 m outside its nominal position.
    private int RowShift(int row) => (int)(Hash(875,row)*(Region/2));
    private Vector2I Core(int i,int j) => new(
        i*Region+RowShift(j)+(int)(Hash(i+785,j)*1040),
        j*Region+(int)(Hash(i,j-347)*1040));

    // Signed coastal field, positive inland. A 3x3 neighbourhood includes
    // every core able to reach this point, even across a staggered row.
    private float Inland(int x,int z)=>Inland(x,z,out _);
    // Land is the core it belongs to, by column and row, also out at sea.
    private float Inland(int x,int z,out Vector2I land)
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
        land=new(i,j);
        float distance=Sqrt(nearest);
        if(distance>=Farthest)return -100;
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

    // The continent the start lies on, by row and column. Usually the first.
    internal Vector2I Home { get; private set; }
    // The middle of a continent in world coordinates.
    internal Vector2I Middle(int i,int j)=>Core(i,j)-_origin;

    // Look outward ring by ring for a beach in the woods. If woodland is so rare
    // that there is none within 100 continents, or there is none at all, take
    // the best beach of the first continent.
    private const int FarthestStart=100;
    private void StartBySea()
    {
        Landing=(Vector2I)(Steady.FromAngle(PI*Hash(619,413))*(18+10*Hash(731,942)));
        if(!FindWoods())FindBeach(0,0,false);
        PrepareRelief();
    }
    private bool FindWoods()
    {
        if(!_ladder.Any(b=>b.Kind==Biome.Woodland))return false;
        for(int ring=0;ring<=FarthestStart;ring++)
        for(int j=-ring;j<=ring;j++)
        for(int i=-ring;i<=ring;i+=Math.Abs(j)==ring?1:2*ring)
            if(WoodsNear(Core(i,j)) && FindBeach(i,j,true))return true;
        return false;
    }

    // Survey the coast without loading any tiles. Prefer a stretch with
    // room inland for camp and open water beyond both ends of the beach.
    private const int BeachDistance=30;
    private bool FindBeach(int column,int row,bool wooded)
    {
        var core=Core(column,row);
        float best=float.PositiveInfinity;
        for(int i=0;i<16;i++)
        {
            var dir=Steady.FromAngle(PI*Hash(782,618)+i*Tau/16);
            int r=800;
            for(;r<Farthest;r+=8)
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
            var camp=shore-(Vector2I)(dir*BeachDistance);
            if(wooded && !DeepInWoods(camp))continue;
            best=error;
            Seaward=dir;
            Home=new(column,row);
            _origin=camp-(Vector2I)Landing;
        }
        return best<float.PositiveInfinity;
    }

    private bool BeachApproach(float x,float z)
    {
        var offset=new Vector2(x,z)-Landing;
        float ahead=offset.Dot(Seaward);
        return ahead>0 && ahead<BeachDistance+5 && Abs(offset.Cross(Seaward))<6+.22f*ahead;
    }

    private float CoastalField(int x,int z)=>CoastalField(x,z,out _);
    private float CoastalField(int x,int z,out Vector2I land)
    {
        float inland=Inland(x+_origin.X,z+_origin.Y,out land);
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

    private float NaturalVertex(int x,int z)=>NaturalVertex(x,z,out _);
    private float NaturalVertex(int x,int z,out bool path)
    {
        path=false;
        float inland=CoastalField(x,z,out var land);
        // Up to here the coast looks the same whatever the land behind it is.
        if(inland<=Shore)return BareLand(x,z,inland,null,out _);
        var form=LandformOf(land);
        float height=BareLand(x,z,inland,form.Heights,out _);
        var shelves=form.ShelvesAt(x,z);
        if(shelves.Length==0)return height;
        height=Shelve(x,z,height,shelves,out float aside);
        path=aside<ShelfCore;
        return height;
    }
}
