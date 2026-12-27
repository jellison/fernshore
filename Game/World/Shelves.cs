using Godot;
using System;
using System.Collections.Generic;
using static System.MathF;

// A ramp is a shelf cut into the face it climbs. Rock rises on its inner side, the drop
// is on the outer one, and it comes out on the ledge above through a notch in the lip.
public partial class Coast
{
    // Half the level width of a shelf, the soft shoulder on either side of it, and how
    // much of it is kept free of rocks and trees, in metres.
    private const float ShelfHalf=2.9f,ShelfShoulder=1.2f,ShelfCore=2.4f;
    // How steep the rock beside it is, and how far away that still changes the ground.
    private const float ShelfWall=3.1f,ShelfReach=20;

    // A straight piece of a shelf, how high it lies at either end and which side the rock is on.
    internal readonly record struct ShelfPiece(Vector2 A,Vector2 B,float HA,float HB,int Shelf,float Rock)
    {
        // The place on its middle line that is nearest to a point.
        public Vector2 Middle(Vector2 p)
        {
            var d=B-A;
            return A+d*Math.Clamp((p-A).Dot(d)/Max(d.LengthSquared(),1e-4f),0,1);
        }
        // The square tiles of 32 m this piece can change.
        public IEnumerable<Vector2I> Tiles()
        {
            var low=TileAt(A.Min(B)-Vector2.One*ShelfReach);
            var high=TileAt(A.Max(B)+Vector2.One*ShelfReach);
            for(int z=low.Y;z<=high.Y;z++)for(int x=low.X;x<=high.X;x++)yield return new(x,z);
        }
    }

    // Cuts the shelves here into the ground. Aside is the distance to the middle of the
    // nearest. The pieces of one shelf follow each other.
    private float Shelve(int x,int z,float height,ReadOnlySpan<ShelfPiece> pieces,out float aside)
    {
        var p=new Vector2(x,z);
        aside=1000;
        for(int n=0;n<pieces.Length;)
        {
            int shelf=pieces[n].Shelf;
            float near=1e9f,bed=0,past=0;
            bool outer=false;
            for(;n<pieces.Length && pieces[n].Shelf==shelf;n++)
            {
                ref readonly var c=ref pieces[n];
                var d=c.B-c.A;
                float along=(p-c.A).Dot(d)/Max(d.LengthSquared(),1e-4f),s=Math.Clamp(along,0,1);
                float far=p.DistanceSquaredTo(c.A+d*s);
                if(far>=near)continue;
                near=far;bed=Mix(c.HA,c.HB,s);
                outer=d.Cross(p-c.A)*c.Rock<0;
                past=Abs(along-s)*d.Length();
            }
            near=Sqrt(near);
            aside=Min(aside,near);
            if(near>ShelfReach)continue;
            // The edge wanders like the face does.
            float over=near-ShelfHalf-.45f*Noise(x/6.3f+17,z/6.3f)-.2f*Noise(x/2.9f,z/2.9f-8);
            float give=over<=0?0:.45f*Min(over,ShelfShoulder)+ShelfWall*(1+.3f*Noise(x/9f-5,z/9f))*Max(0,over-ShelfShoulder);
            // On the outer side no rim of the old cliff is left standing. Past the ends the
            // two sides become the same again.
            float end=Min(1,past/4),rim=Mix(9,ShelfShoulder,end);
            float spare=outer && over>0?Mix(.2f,.45f,end)*Min(over,ShelfShoulder)+ShelfWall*Max(0,over-rim):give;
            height=Math.Clamp(height,bed-give,bed+spare);
        }
        return height;
    }

    // A point on the middle line of a shelf, and how high the shelf lies there.
    private readonly record struct Rung(Vector2 At,float Bed);

    /// <summary>A stretch of a cliff that a shelf fits into.</summary>
    // Its rungs run up the middle of it with a little of the ledge at either end. They lie
    // in a pile, because a land has room for tens of thousands of shelves. A low score is better.
    private readonly record struct Shelf(int Rungs,float Rock,float Length,float Score)
    {
        internal void Pieces(ReadOnlySpan<Rung> line,int id,List<ShelfPiece> found)
        {
            for(int n=1;n<line.Length;n++)found.Add(new(line[n-1].At,line[n].At,line[n-1].Bed,line[n].Bed,id,Rock));
        }

        // How many stations it runs on over the ledges, and how sharply it may turn.
        const int Lead=2;
        const float SharpTurn=.42f,MostTurn=.55f;
        // Hardly any has more rungs than this.
        const int Longest=256;

        // The shelf that starts at one station and climbs one way along the cliff, or null.
        // Its rungs are the next on the pile, for the caller to keep.
        internal static Shelf? Fit(ReadOnlySpan<Station> all,int first,int way,float slope,Func<Vector2,float> height,Pile<Rung> pile)
        {
            if(first-Lead*way<0 || first-Lead*way>=all.Length)return null;
            var start=all[first];
            int last=first;
            // It comes out as high as the ledge is there, which may lie higher than the lip.
            float Top(in Station s)=>height(s.P+s.N*(s.Lip+ShelfHalf+1));
            for(float length=0;length<(Top(all[last])-start.Low)/slope || length<12;)
            {
                int next=last+way;
                if(next<0 || next>=all.Length)return null;
                length+=all[last].P.DistanceTo(all[next].P);last=next;
            }
            if(last+Lead*way<0 || last+Lead*way>=all.Length)return null;
            float goal=Top(all[last]);
            float whole=0;
            for(int n=first;n!=last;n+=way)whole+=all[n].P.DistanceTo(all[n+way].P);

            int count=Math.Abs(last-first)+1+2*Lead;
            Span<Vector2> line=count<=Longest?stackalloc Vector2[count]:new Vector2[count];
            float gone=0,cost=0;
            for(int m=0;m<count;m++)
            {
                int n=first+(m-Lead)*way;
                var s=all[n];
                float across;
                if(m<Lead)
                {
                    if(s.Below<6)return null;
                    across=s.Foot-(Lead-1-m)*4;
                }
                else if(m>=count-Lead)
                {
                    if(s.Above<2*ShelfHalf+2.5f)return null;
                    across=s.Lip+ShelfHalf+1+(m-count+Lead+1)*1.2f;
                }
                else
                {
                    if(m>Lead)gone+=s.P.DistanceTo(all[n-way].P);
                    float bed=Mix(start.Low,goal,Even(gone/whole));
                    // The outer edge lies where the face is this high anyway, so that it is all cut.
                    float share=Math.Clamp((bed-s.Low)/(s.High-s.Low),0,1);
                    across=Mix(s.Foot,s.Lip,share)+ShelfHalf+.4f;
                    // Whoever walks the ledge above still gets past.
                    float top=across+ShelfHalf+ShelfShoulder+Max(0,s.High-bed)/ShelfWall;
                    float above=s.Lip+s.Above-Max(s.Lip,top);
                    if(above<4 || s.Below<4)return null;
                    cost+=4*Max(0,8-above)+4*Max(0,8-s.Below);
                }
                line[m]=s.P+s.N*across;
            }
            // Round a sharp corner it takes more, and cuts deeper into the rock.
            Span<Vector2> was=count<=Longest?stackalloc Vector2[count]:new Vector2[count];
            for(int turn=0;turn<3 || turn<10 && Sharpest(line)>SharpTurn;turn++)
            {
                line.CopyTo(was);
                for(int n=1;n+1<count;n++)line[n]=.25f*was[n-1]+.5f*was[n]+.25f*was[n+1];
            }
            if(Sharpest(line)>MostTurn)return null;
            // Its length after all that, and how much it winds.
            Span<float> far=count<=Longest?stackalloc float[count]:new float[count];
            whole=0;
            for(int n=1;n<count;n++)
            {
                float step=line[n].DistanceTo(line[n-1]);
                if(step<.7f)return null;
                if(n>Lead && n<count-Lead)whole+=step;
                far[n]=whole;
                if(n>1)cost+=9*Max(0,Turn(line,n)-.12f);
            }
            if((goal-start.Low)/whole>slope+.07f)return null;
            var rungs=pile.Next(count);
            for(int n=0;n<count;n++)
                rungs[n]=new(line[n],n<Lead-1 || n>count-Lead?height(line[n]):Mix(start.Low,goal,Even(far[n]/whole)));
            float rock=Math.Sign((all[first+way].P-start.P).Cross(start.N));
            return new Shelf(count,rock,whole,cost);
        }
        static float Turn(ReadOnlySpan<Vector2> line,int n)
        {
            var a=line[n-1]-line[n-2];var b=line[n]-line[n-1];
            return Abs(Steady.Atan2(a.Cross(b),a.Dot(b)));
        }
        static float Sharpest(ReadOnlySpan<Vector2> line)
        {
            float most=0;
            for(int n=2;n<line.Length;n++)most=Max(most,Turn(line,n));
            return most;
        }
    }

    // Rises evenly between rounded ends, so that a way is never much steeper than on average.
    private static float Even(float s)
    {
        const float round=.2f,most=1/(1-round);
        s=Math.Clamp(s,0,1);
        return s<round?.5f*most*s*s/round:s>1-round?1-.5f*most*(1-s)*(1-s)/round:most*(s-.5f*round);
    }
}
