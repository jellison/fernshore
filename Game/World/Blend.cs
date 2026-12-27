using Godot;
using System;
using static System.MathF;

// How woodland and mountains run into each other. The height of the ground needs none
// of this. Trees, plants, stones and colors do, and they all ask here, so that
// everything changes in the same place and over the same distance.
public partial class Coast
{
    // The corners of a net, in metres. Depth changes slowly enough to blend between them.
    private const int BlendNet=16;
    // From here on nothing of the other biome is left. Half way there is the border.
    private const float BlendDepth=70;
    // Nobody looks this far out at sea. Asking there could mean working out the heights
    // of a land that nobody needs.
    private const float Offshore=-60;

    private float MountainCorner(int i,int j)
    {
        int x=i*BlendNet,z=j*BlendNet;
        if(!HasMountains || CoastalField(x,z,out var land)<Offshore)return 0;
        float side=Min(1,BiomeOn(land,x,z,out float depth)==Biome.Mountains?depth/BlendDepth:-depth/BlendDepth);
        return Ease(-1,1,side);
    }

    // The biome at a place that is known to belong to this land.
    private Biome BiomeOn(Vector2I land,int x,int z,out float depth)
    {
        // Only the heights of a land say which of its mountains are worth the name.
        var extent=HasMountains?HeightsOf(land).Extent:null;
        return LandBiome(x+_origin.X,z+_origin.Y,extent,extent?.PieceAt(x,z)??0,out depth,out _);
    }

    /// <summary>
    /// Patches of bare ground on the ledges of a mountain, zero where plants grow and one
    /// in the middle of a patch. They are a few metres wide and most ledges have some.
    /// </summary>
    private float Bare(float x,float z,float mountain)
    {
        if(mountain<=0)return 0;
        float field=.62f*Noise(x/7.3f+41,z/7.3f)+.38f*Noise(x/2.7f,z/2.7f-63);
        float from=.44f-.22f*Noise(x/61+7,z/61);
        return mountain*Ease(from,from+.14f,field);
    }

    internal sealed partial class Survey
    {
        // Which tile this is about, if it is about one.
        readonly Vector2I? _key;
        float[] _net;
        Mountain[] _tops;

        /// <summary>
        /// One tile without a map of its ground, for whoever only needs a few points on
        /// it. It works out every height when asked, and it takes the word of the relief
        /// for it that no face is near.
        /// </summary>
        internal static Survey Glance(Coast land,Vector2I key)=>new(land,key,false);
        private Survey(Coast land,Vector2I key,bool _)
        {
            _land=land;_key=key;
            _left=key.X*Tile-Margin;_top=key.Y*Tile-Margin;
        }

        /// <summary>How much a place is mountain, from zero in the woods to one. It is a
        /// half on the border.</summary>
        public float Mountainous(float x,float z)
        {
            if(!_land.HasMountains)return 0;
            x/=BlendNet;z/=BlendNet;
            int i=(int)Floor(x),j=(int)Floor(z);
            return Mix(Mix(Corner(i,j),Corner(i+1,j),x-i),Mix(Corner(i,j+1),Corner(i+1,j+1),x-i),z-j);
        }
        float Corner(int i,int j)
        {
            const int side=Tile/BlendNet+1;
            if(_key is not {} key)return _land.MountainCorner(i,j);
            int a=i-key.X*(side-1),b=j-key.Y*(side-1);
            if(a<0 || b<0 || a>=side || b>=side)return _land.MountainCorner(i,j);
            if(_net==null)
            {
                var net=new float[side*side];
                for(int n=0;n<net.Length;n++)net[n]=_land.MountainCorner(i-a+n%side,j-b+n/side);
                _net=net;
            }
            return _net[b*side+a];
        }

        // The tops of the land around a place.
        Mountain[] TopsBy(float x,float z)
        {
            if(_tops!=null)return _tops;
            if(!_land.HasMountains)return _tops=Array.Empty<Mountain>();
            if(_key is {} key){x=(key.X+.5f)*Tile;z=(key.Y+.5f)*Tile;}
            var found=_land.CoastalField((int)x,(int)z,out var land)<Offshore?Array.Empty<Mountain>():_land.HeightsOf(land).Mountains;
            // Without a tile the next question may be about another land.
            if(_key!=null)_tops=found;
            return found;
        }

        /// <summary>How close a place is to the top of a mountain, from zero in its lower
        /// half to one.</summary>
        public float Summit(float x,float z,float height)
        {
            float most=0;
            if(height>.5f*LowestTop)
                foreach(var top in TopsBy(x,z))
                    most=Max(most,Ease(.5f,1,height/top.Height)*(1-Ease(250,700,top.Green.DistanceTo(new(x,z)))));
            return most;
        }

        // The green on a top is for whoever wants to build there.
        bool OnGreen(float x,float z)
        {
            if(_land.HasMountains && Height(x,z)>LowestTop-GreenShift)
                foreach(var top in TopsBy(x,z))if(top.Green.DistanceSquaredTo(new(x,z))<GreenHalf*GreenHalf)return true;
            return false;
        }
        /// <summary>Ground that stays open: the landing, the walk to the sea and the greens.</summary>
        public bool Clear(float x,float z)=>_land.Clear(x,z) || OnGreen(x,z);

        // Most trees stand well away from any face, and the relief knows that from a single
        // point. Where a ramp cuts into the ground it does not.
        bool FarFromFaces(float x,float z,float reach)
        {
            int i=Mathf.FloorToInt(x+.5f),j=Mathf.FloorToInt(z+.5f);
            float inland=_land.CoastalField(i,j,out var land);
            if(inland<=Shore)return false;
            var form=_land.LandformOf(land);
            if(form.ShelvesAt(i,j).Length>0)return false;
            _land.BareLand(i,j,inland,form.Heights,out var spot);
            return _land.RoomAt(spot)>1.5f*reach+1;
        }

        public float Bare(float x,float z)=>_land.Bare(x,z,Mountainous(x,z));

        // What the ground of a drawn tile needs to know about the mountain it lies on.
        void Roughen(int left,int top)
        {
            for(int j=0,n=0;j<=Tile;j++)
            for(int i=0;i<=Tile;i++,n++)
            {
                int x=left+i,z=top+j;
                float mountain=Mountainous(x,z);
                if(mountain<=0)continue;
                Turf[n].Y=mountain;
                // Rubble lies below whatever rises close by.
                float h=this[x,z],over=0;
                for(int b=-1;b<=1;b++)for(int a=-1;a<=1;a++)
                    over=Max(over,Max(Ease(1.5f,4,this[x+2*a,z+2*b]-h),.7f*Ease(3,8,this[x+4*a,z+4*b]-h)));
                (Rough??=new Vector2[Turf.Length])[n]=new(Bare(x,z),mountain*over);
            }
        }
    }
}
