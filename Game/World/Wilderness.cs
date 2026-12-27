using Godot;
using System;
using static System.MathF;

public partial class Coast
{
    // The terrain is generated before selecting a landing. It has no fixed
    // coast, compass-facing gradient, clear trail, or regional spawn diagram.
    private void GenerateValleys()
    {
        float spin=Hash(731,9)*PI, c=Cos(spin), s=Sin(spin);
        float breadth=.015f+.004f*Hash(73,819), relief=11+2*Hash(90,181);
        for(int z=-Half;z<=Half;z++)
        for(int x=-Half;x<=Half;x++)
        {
            float u=x*c-z*s, v=x*s+z*c;
            float bend=Noise(x*.024f+55,z*.024f-13);
            float twist=Noise(x*.022f-76,z*.022f+4);
            float a=u+bend*10, b=v+twist*8;
            float broad=Noise(21+a*breadth,-7+b*breadth*.78f);
            float spur=Noise(5+b*.033f,a*.021f-11);
            float ridge=.4f-Abs(spur);
            float folds=Noise(a*.051f+17,b*.046f+37);
            float surface=Noise(x*.117f,z*.117f+30);
            float low=15+relief*broad+5.4f*ridge+1.8f*folds+.45f*surface;
            // Lift the far rim into foothills beyond the playable terrain.
            float edge=Max(Abs(x),Abs(z))+twist*6;
            float foot=Ease(95,131,edge)*(9+4*bend+3*folds);
            _surface[(z+Half)*Side+x+Half]=Max(2.5f,low)+foot;
        }

        // Find a gentle clearing with some distance to see. Keep candidate
        // selection independent of forest generation and resource placement.
        float best=float.NegativeInfinity;
        for(int i=0;i<42;i++)
        {
            float radius=Sqrt(.5f+.5f*Hash(i,818)) * 38+5;
            float angle=Hash(619,i)*PI;
            var p=new Vector2(Round(radius*Cos(angle)),Round(radius*Sin(angle)));
            float y=Height(p.X,p.Y);
            float uneven=0;
            for(int j=0;j<8;j++)
            {
                float h=Height(p.X+Cos(j*Tau/8)*10,p.Y+Sin(j*Tau/8)*10);
                uneven+=Abs(y-h);
            }
            float sight=Math.Clamp(y-Height(p.X,p.Y-33),-6,5);
            float score=-uneven*.28f+sight*.48f+Hash(i,271);
            if(score>best){Landing=p;best=score;}
        }
        float plateau=Height(Landing.X,Landing.Y);
        for(int z=-Half;z<=Half;z++)
        for(int x=-Half;x<=Half;x++)
        {
            float distance=Landing.DistanceTo(new(x,z));
            int index=(z+Half)*Side+x+Half;
            float ripple=.043f*Noise(x*.149f,z*.149f);
            float fade=Ease(10,25,distance+1.7f*Noise(x*.053f,z*.053f));
            float crown=Mix(plateau+ripple,_surface[index],fade);
            float limit=.05f+.39f*Max(distance-10,0);
            _surface[index]=Math.Clamp(crown,plateau-limit,plateau+limit);
        }

        // The terrain, collider, follower sweeps and building tools all sample
        // this grid. Two orthogonal distance passes limit every triangle's
        // grade to sqrt(2)*0.43 while leaving gentle areas entirely untouched.
        for(int row=0;row<Side;row++)LimitGrade(row*Side,1);
        for(int col=0;col<Side;col++)LimitGrade(col,Side);
    }

    private void LimitGrade(int first,int step)
    {
        int last=first+Span*step;
        for(int i=first+step;i<=last;i+=step)_surface[i]=Min(_surface[i],_surface[i-step]+.43f);
        for(int i=last-step;i>=first;i-=step)_surface[i]=Min(_surface[i],_surface[i+step]+.43f);
    }

    private bool Glade(float x,float z)
    {
        float d=Landing.DistanceSquaredTo(new(x,z));
        if(d<121 || d>361)return d<121;
        float radius=14.8f+3.8f*Noise(x*.11f,z*.11f);
        return d<radius*radius;
    }

    private static readonly Color LowGrass=new("485e42"), HighGrass=new("aa8d5d");

    private Color Heath(int x,int z,float h,float slope,Color meadow,float fleck,float mountain)
    {
        // Height dries the ground out in the lowland. Mountains stay green all the way up.
        h=Mix(h,8,mountain);
        // Subtle bands of cooler moss, dry grasses and gravel beds provide
        // landmarks in the same biome. None are painted from a mission route.
        float wash=Noise((x+55)*.028f,(z-17)*.028f);
        float dry=Ease(-.6f,.8f,wash+.45f*fleck+.05f*(h-16));
        Color earth=meadow.Lerp(LowGrass,.31f*(1-dry))
                           .Lerp(HighGrass,.32f*dry);
        float stone=Ease(.073f,.178f,slope+fleck*.052f+.022f*wash);
        earth=earth.Lerp(Shale,stone);
        float tint=1f+.058f*Hash(x,z)+.088f*fleck;
        return new(earth.R*tint,earth.G*tint,earth.B*tint);
    }
}
