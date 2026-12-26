using Godot;
using System;
using System.Collections.Generic;
using static System.MathF;

// PROTOTYPE, look E2. Where trees stand on the mountain.
//
// One rule, asked by the detailed tiles and by the distant squares alike, so that every
// tree one sees from the beach is there when one arrives.
public partial class Flora
{
    internal readonly record struct Sapling(float X,float Z,float Y,int Kind,float Size,float Turn);
    // The ground at a point, and whether it has to stay clear.
    internal delegate float Footing(int x,int z,out bool shut);
    const int Woods=9001;
    // PEAKS_FEW_TREES=1 brings back the bare mountain, for comparison.
    internal static readonly bool Woody=Coast.Grassy && OS.GetEnvironment("PEAKS_FEW_TREES")=="";

    // How likely a tree is on level ground: groves with clearings between them. Higher up
    // the clearings grow and the groves shrink, but some are left on the highest ledges.
    internal float Stand(float x,float z,float y)
    {
        float grove=_grove.Density(x,z),high=Ease(34,75,y);
        float low=.56f+.53f*grove;
        if(high<=0)return low;
        // Whole stretches of a ledge are woods, others open ground.
        float wide=_grove.Density(x*.23f+211,z*.23f-87);
        float up=.68f+.66f*grove+.55f*wide-.22f*Ease(120,460,y);
        return Mathf.Lerp(low,Math.Clamp(up,.02f,.94f),high);
    }

    // One of the 25 spots of a tile. They are as far apart as in the woods below.
    internal bool Grows(int seed,Vector2I tile,int slot,Footing ground,Func<float,float,bool> clear,Func<Vector2,float,bool> green,out Sapling tree)
    {
        tree=default;
        const int cells=5;const float stride=Cell/cells;
        var roll=new Roll(seed,tile,Woods+slot);
        float x=tile.X*Cell+(slot/cells+.5f)*stride+roll.In(-1.1f,1.1f),z=tile.Y*Cell+(slot%cells+.5f)*stride+roll.In(-1.1f,1.1f);
        float luck=roll.Unit(),pick=roll.Unit(),lean=roll.In(-.62f,.62f),size=roll.In(.65f,1.35f),turn=roll.In(0,Tau);
        if(luck>.95f)return false;
        const float edge=.70f;
        int px=(int)Floor(x+.5f),pz=(int)Floor(z+.5f);
        float y=ground(px,pz,out bool shut);
        if(y<1.8f || shut || clear(x,z))return false;
        float chance=Stand(x,z,y);
        if(luck>=chance)
        {
            // Along the foot of a cliff, and here and there on its lip.
            if(y<16 || luck>=chance+edge)return false;
            float above=0,below=0;
            for(int d=0;d<4;d++)
            {
                int ox=d==0?9:d==1?-9:0,oz=d==2?9:d==3?-9:0;
                float step=ground(px+ox,pz+oz,out _)-y;
                above=Max(above,step);below=Max(below,-step);
            }
            chance+=edge*Ease(3.5f,7,above)+.45f*Ease(4,8,below)*Ease(-.2f,.5f,_grove.Density(x*1.3f-40,z*1.3f+9));
            if(luck>=chance)return false;
        }
        if(y>200 && green(new(x,z),GreenClear))return false;
        bool broad=_grove.Density(z,-x)+lean>.30f+.035f*(y-12);
        // Wind keeps them low near the top.
        size*=1-.26f*Ease(230,440,y);
        tree=new(x,z,y,broad?3+(int)(pick*2):(int)(pick*3),size,turn);
        return true;
    }
    const float GreenClear=27;

    private void MountainTrees(Vector2I key,int seed,Coast.Survey land)
    {
        for(int slot=0;slot<25;slot++)
        {
            if(!Grows(seed,key,slot,land.Footing,land.Clear,land.NearGreen,out var t))continue;
            bool broad=t.Kind>=3;float girth=broad?.31f:.23f;
            if(!Roomy(t,land.Footing,land))continue;
            Place((Form)((int)Form.Pine+t.Kind),t.X,t.Z,t.Size,girth,broad?4.1f:6.7f,t.Turn);
        }
    }

    // Solid ground leaves room to pass on one side. On a ledge a tree may have a cliff on both,
    // and then it shuts the ledge, so none stands in a neck.
    static bool Roomy(in Sapling t,Footing ground,Coast.Survey land)=>
        land.SolidGround(t.X,t.Z,(t.Kind>=3?.31f:.23f)*t.Size) && (t.Y<=34 || !Neck(t,ground));
    static bool Neck(in Sapling t,Footing ground)
    {
        int x=(int)Floor(t.X+.5f),z=(int)Floor(t.Z+.5f),shut=0;
        for(int d=0;d<8;d++)
        {
            int ox=d is 0 or 1 or 7?1:d is 3 or 4 or 5?-1:0,oz=d is 1 or 2 or 3?1:d is 5 or 6 or 7?-1:0;
            float was=t.Y,step=(ox!=0 && oz!=0?1.41f:1)*.72f;
            for(int n=0;n<=(ox!=0 && oz!=0?4:5);n++)
            {
                float y=ground(x+ox*n,z+oz*n,out _);
                if(n>0 && Abs(y-was)>step){shut|=1<<d;break;}
                was=y;
            }
        }
        for(int d=0;d<8;d++)if((shut>>d&1)!=0)for(int o=3;o<=5;o++)if((shut>>((d+o)%8)&1)!=0)return true;
        return false;
    }

    // Whether the ground beside a distant tree is fit for it. Close to the detailed tiles
    // the answer is theirs. Farther off a few samples find most cliffs and knolls.
    static bool Stands(in Sapling t,Footing ground,Coast.Survey exact)
    {
        if(exact!=null)return Roomy(t,ground,exact);
        int x=(int)Floor(t.X+.5f),z=(int)Floor(t.Z+.5f);
        for(int d=0;d<8;d++)
        {
            int ox=d switch{0=>1,1=>-1,2 or 3=>0,4 or 6=>1,_=>-1},oz=d switch{0 or 1=>0,2=>1,3=>-1,4 or 5=>1,_=>-1};
            float near=ground(x+2*ox,z+2*oz,out _);
            if(Abs(near-t.Y)>1.1f || Abs(ground(x+3*ox,z+3*oz,out _)-near)>.8f)return false;
        }
        return true;
    }

    // Which spots of a tile have a tree near by and from afar, one bit for each.
    internal (int Near,int Far,float High) Compare(Vector2I key,int seed,Coast land,bool exact)
    {
        var ground=new Coast.Survey(land,key);var afar=exact?new Coast.Survey(land):null;int near=0,far=0;
        for(int slot=0;slot<25;slot++)
        {
            if(Grows(seed,key,slot,ground.Footing,ground.Clear,ground.NearGreen,out var t) && Roomy(t,ground.Footing,ground))near|=1<<slot;
            if(Grows(seed,key,slot,land.FootingAt,land.Clear,land.NearGreen,out t) && Stands(t,land.FootingAt,afar))far|=1<<slot;
        }
        return (near,far,ground.Height(key.X*Cell+16,key.Y*Cell+16));
    }

    // Tree trunks standing in the detailed tiles.
    internal int Trunks{get{int n=0;foreach(var s in _sections.Values)n+=s.trunks.Count;return n;}}
}

public partial class Coast
{
    internal float FootingAt(int x,int z,out bool shut)
    {
        float y=NaturalVertex(x,z,out shut);shut|=_keptClear;return y;
    }
    internal sealed partial class Survey
    {
        public float Footing(int x,int z,out bool shut)
        {
            if(!Holds(x,z))return _land.FootingAt(x,z,out shut);
            shut=(_marks[At(x,z)]&(Path|Open))!=0;
            return _heights[At(x,z)];
        }
    }
}
