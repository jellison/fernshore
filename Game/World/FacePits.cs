using Godot;
using System;
using System.Collections.Generic;
using static System.MathF;

/// <summary>
/// Finds the holes that rocks in a face make with the slope and with each other.
/// It works out how low a person can sink at every point of a fine grid, then
/// lets that ground run out to the edge. What cannot run out would hold somebody.
/// A pure function of the seed, like everything that decides a solid object.
/// </summary>
internal sealed class FacePits
{
    // A little wider than the player, so that a tight fit counts as closed.
    const float Girth=Expedition.PlayerRadius+.05f,Pitch=.2f,Sill=.12f,Leap=.75f;
    const int Margin=8,Side=(int)(Coast.Tile/Pitch)+2*Margin+1;
    // Level directions first. They bound a body from the side.
    const int Level=16,Rising=72;
    static readonly Vector3[] Ways=Spread();
    static Vector3[] Spread()
    {
        var ways=new Vector3[Level+Rising];
        for(int i=0;i<Level;i++)
        {
            var (s,c)=Steady.SinCos(i*Tau/Level);
            ways[i]=new(c,0,s);
        }
        for(int i=0;i<Rising;i++)
        {
            float y=(i+.5f)/Rising,r=Sqrt(1-y*y);
            var (s,c)=Steady.SinCos(i*2.399963f);
            ways[Level+i]=new(r*c,y,r*s);
        }
        return ways;
    }

    internal sealed class Solid
    {
        public Vector3 At;
        public Vector2 Low,High;
        readonly float[] _reach=new float[Level+Rising];
        public Solid(Vector3[] body,Vector3 at)
        {
            At=at;
            Low=High=new(at.X,at.Z);
            foreach(var p in body)
            {
                var q=new Vector2(at.X+p.X,at.Z+p.Z);
                Low=Low.Min(q);High=High.Max(q);
            }
            for(int i=0;i<Ways.Length;i++)
            {
                float far=float.NegativeInfinity;
                foreach(var p in body)far=Max(far,Ways[i].Dot(p));
                _reach[i]=far+Girth;
            }
        }
        // The lowest a person's feet can be here, given what else is under them.
        public float Over(float x,float z,float ground)
        {
            x-=At.X;z-=At.Z;
            for(int i=0;i<Level;i++)
                if(Ways[i].X*x+Ways[i].Z*z>=_reach[i])return ground;
            float top=float.PositiveInfinity,least=ground-At.Y+Girth;
            for(int i=Level;i<Ways.Length;i++)
            {
                top=Min(top,(_reach[i]-Ways[i].X*x-Ways[i].Z*z)/Ways[i].Y);
                if(top<=least)return ground;
            }
            return At.Y+top-Girth;
        }
    }

    readonly Coast.Survey _land;
    readonly Vector2 _corner;
    // One tile at a time on each thread, so every thread has a single pair of them. They are
    // large, and new ones for every tile would keep the garbage collector busy.
    [ThreadStatic] static float[] _grounds,_bares;
    readonly float[] _ground=_grounds??=new float[Side*Side],_bare=_bares??=new float[Side*Side];
    readonly List<Solid> _solids=new();
    public FacePits(Coast.Survey land,Vector2 corner)
    {
        _land=land;_corner=corner;
        Array.Fill(_ground,float.NaN);
        Array.Fill(_bare,float.NaN);
    }
    public void Add(Solid solid)=>_solids.Add(solid);

    float Ground(int i,int j)
    {
        ref float known=ref _ground[j*Side+i];
        if(!float.IsNaN(known))return known;
        // The round foot of the body rests on whatever is highest under it.
        float level=Max(Max(Bare(i-2,j),Bare(i+2,j)),Max(Bare(i,j-2),Bare(i,j+2)))-Girth,
            slant=Max(Max(Bare(i-1,j-1),Bare(i+1,j-1)),Max(Bare(i-1,j+1),Bare(i+1,j+1)))-Slant;
        return known=Max(Bare(i,j),Max(level,slant));
    }
    // How much higher the foot is at a cell's diagonal than at its middle.
    static readonly float Slant=Girth-Sqrt(Girth*Girth-2*Pitch*Pitch);
    float Bare(int i,int j)
    {
        i=Math.Clamp(i,0,Side-1);j=Math.Clamp(j,0,Side-1);
        ref float known=ref _bare[j*Side+i];
        if(float.IsNaN(known))known=_land.Height(_corner.X+(i-Margin)*Pitch,_corner.Y+(j-Margin)*Pitch);
        return known;
    }

    /// <summary>Whether this rock would leave a hole that a person cannot get out of.</summary>
    public bool Holds(Solid rock)
    {
        int left=Cell(rock.Low.X-_corner.X-1,false),right=Cell(rock.High.X-_corner.X+1,true),
            top=Cell(rock.Low.Y-_corner.Y-1,false),bottom=Cell(rock.High.Y-_corner.Y+1,true);
        int wide=right-left+1,deep=bottom-top+1;
        var floor=new float[wide*deep];
        for(int j=0,n=0;j<deep;j++)
        for(int i=0;i<wide;i++,n++)
        {
            float x=_corner.X+(left+i-Margin)*Pitch,z=_corner.Y+(top+j-Margin)*Pitch;
            float y=rock.Over(x,z,Ground(left+i,top+j));
            foreach(var other in _solids)
                if(x>other.Low.X-Girth && x<other.High.X+Girth && z>other.Low.Y-Girth && z<other.High.Y+Girth)
                    y=other.Over(x,z,y);
            floor[n]=y;
        }
        // Fill the holes to the brim, as water would.
        var brim=new float[floor.Length];
        for(int n=0;n<brim.Length;n++)
        {
            int i=n%wide,j=n/wide;
            brim[n]=i==0 || j==0 || i==wide-1 || j==deep-1?floor[n]:float.PositiveInfinity;
        }
        for(bool moved=true;moved;)
        {
            moved=false;
            for(int pass=0;pass<2;pass++)
            for(int k=0;k<brim.Length;k++)
            {
                int n=pass==0?k:brim.Length-1-k,i=n%wide,j=n/wide;
                if(i==0 || j==0 || i==wide-1 || j==deep-1 || brim[n]<=floor[n])continue;
                float low=Min(Min(Min(brim[n-1],brim[n+1]),Min(brim[n-wide],brim[n+wide])),
                    Min(Min(brim[n-wide-1],brim[n-wide+1]),Min(brim[n+wide-1],brim[n+wide+1])));
                low=Max(low,floor[n]);
                if(low<brim[n]){brim[n]=low;moved=true;}
            }
        }
        // Roomy hollows are ordinary ground while a jump clears them.
        var queue=new Stack<int>();
        for(int n=0;n<brim.Length;n++)
        {
            if(brim[n]-floor[n]<Sill)continue;
            float depth=0;int area=0;
            queue.Push(n);
            depth=brim[n]-floor[n];brim[n]=floor[n];
            while(queue.TryPop(out int at))
            {
                area++;
                foreach(int next in new[]{at-1,at+1,at-wide,at+wide})
                {
                    float d=brim[next]-floor[next];
                    if(d<.03f)continue;
                    depth=Max(depth,d);brim[next]=floor[next];queue.Push(next);
                }
            }
            if(depth>Leap || area*Pitch*Pitch<1)return true;
        }
        return false;
    }
    static int Cell(float metres,bool up)=>
        Math.Clamp((int)(up?Ceiling(metres/Pitch):Floor(metres/Pitch))+Margin,0,Side-1);
}
