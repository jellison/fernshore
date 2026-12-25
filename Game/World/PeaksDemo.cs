using Godot;
using System;
using System.Linq;
using static System.MathF;

// PROTOTYPE. Three looks for a mountain biome, only with --peaks=A, B, C or D.
// Nothing here runs in ordinary play. The ground it makes is not a save format.
public partial class Coast
{
    internal static readonly string Look=OS.GetCmdlineUserArgs().FirstOrDefault(a=>a.StartsWith("--peaks=",StringComparison.Ordinal)) is {Length:9 or 10} arg?arg[8..].ToUpperInvariant():"";
    internal static readonly char Peaks=Look==""?'\0':Look[0];
    // E walks to the top. E1 ends below crags, E2 on the summits. See PeaksClimb.cs.
    internal static readonly bool Stepped=Peaks=='E',Crags=Look=="E1";
    internal static bool Mountainous=>Peaks!='\0';
    // Where trees give out and where snow settles.
    // Look E2: grass all the way up, and building at any height.
    internal static readonly bool Grassy=Look=="E2";
    internal static readonly float Highest=Grassy?900:64;
    internal bool IsGround(GeometryInstance3D node)=>node.MaterialOverride==_ground;
    internal void Census(bool old){_ground.SetShaderParameter("census",true);_ground.SetShaderParameter("grassy",!old);}
    internal static float TreeLine=>Peaks switch{'A'=>215,'B'=>165,'D'=>195,'E'=>200,_=>150};
    internal static float SnowLine=>Peaks switch{'A'=>262,'B'=>225,'D'=>262,'E'=>392,_=>300};

    // Rounded value noise, blended between two turned lattices so no grid shows.
    private float Swell(float x,float z)=>.62f*Noise(x,z)+.38f*Noise(.8f*x-.6f*z+17.3f,.6f*x+.8f*z-9.1f);

    // One octave of running-water pattern: waves across the slope, so that spurs
    // and gullies run down it. After Clay John's eroded terrain noise.
    // Reaching zero where the sum stops keeps its cells from showing. B was judged without it.
    private static readonly float Cutoff=Peaks=='B'?0:Exp(-4.5f);
    private void Gullies(float px,float pz,float ax,float az,int salt,out float h,out float dx,out float dz)
    {
        int ix=(int)Floor(px),iz=(int)Floor(pz);
        float fx=px-ix,fz=pz-iz,total=0;
        h=dx=dz=0;
        for(int j=-1;j<=2;j++)
        for(int i=-1;i<=2;i++)
        {
            float ox=fx-i+.5f*Hash(ix+i+salt,iz+j),oz=fz-j+.5f*Hash(ix+i,iz+j-salt);
            float w=Max(0,Exp(-2*(ox*ox+oz*oz))-Cutoff),phase=Tau*(ox*ax+oz*az);
            var (s,c)=SinCos(phase);
            h+=w*c;dx-=w*s*Tau*ax;dz-=w*s*Tau*az;total+=w;
        }
        h/=total;dx/=total;dz/=total;
    }

    // Cut spurs and gullies into a slope, each octave following the last.
    private float Erode(float x,float z,float h,float gx,float gz,float size,float depth,int octaves,float finest)
    {
        for(int n=0;n<octaves && size>finest*(Peaks=='B'?3:5);n++,size*=.5f,depth*=.47f)
        {
            float grade=Sqrt(gx*gx+gz*gz),scale=1.05f/(grade+.22f);
            Gullies(x/size,z/size,gz*scale,-gx*scale,n*131+7,out float c,out float cx,out float cz);
            float strength=depth*Ease(.04f,.55f,grade)*(1+.75f*Swell(x/(size*2.3f)+n*7,z/(size*2.3f)));
            // Walls would come out combed.
            if(Peaks!='B')strength*=1-.55f*Ease(.9f,1.9f,grade);
            // Crests stay sharp and the bottoms of the gullies fill up.
            h+=strength*(c-.25f*c*c);
            gx+=strength*cx/size;gz+=strength*cz/size;
        }
        return h;
    }

    private float PeakAt(float x,float z,Vector2 at,float height,float radius)
    {
        float dx=x-at.X,dz=z-at.Y;
        float d=Sqrt(dx*dx+dz*dz)/radius*(1+.16f*Swell(x/210+at.X,z/210));
        if(d>=1.7f)return 0;
        // Concave sides sweep up into a horn.
        float t=1-d/1.7f;
        return height*(.42f*t*t+.58f*t*t*t*t)*1.0f;
    }

    // The large shape alone, in metres above the upland. Slow and smooth.
    private float Massif(float x,float z,float inland)
    {
        float wx=x+150*Swell(x/760+4,z/760-9)+38*Swell(x/240,z/240+31),wz=z+150*Swell(x/760-31,z/760+6)+38*Swell(x/240+12,z/240);
        float core=Ease(130,1020,inland);
        switch(Peaks)
        {
            case 'A':
            {
                float h=40*Ease(110,330,inland)+330*Ease(300,1080,inland)*(1+.30f*Swell(wx/520,wz/520))+30*core*Swell(wx/210+7,wz/210);
                return h>330?330+(h-330)*.35f:h;
            }
            case 'B':
            {
                float v=wz*.62f-wx*.785f,u=(wx*.62f+wz*.785f-190+120*Swell(v/380+5,wx/900))/650;
                float k=Floor(u),f=Sqrt(4*(u-k-.5f)*(u-k-.5f)+.0036f)-.06f; // 0 on a crest, 1 in a valley
                int id=(int)k;
                float along=v/400+id*3.7f;
                float crest=Max(.22f,.76f+.62f*Swell(along,id*5.3f)+.24f*Swell(along*2.7f+9,id*2.1f));
                // Each side sweeps up from a broad valley to a narrow crest.
                float side=1-f,profile=.34f*side+.66f*side*side*(1.25f-.25f*side);
                float rise=Ease(300,1050,inland);
                return 24*Ease(80,240,inland)+90*Ease(420,1100,inland)+Mix(105,400,rise)*crest*profile*Ease(110,420,inland);
            }
            case 'D':
            {
                // The ridges of B, closer together, on ground that climbs toward the middle.
                float v=wz*.62f-wx*.785f,u=(wx*.62f+wz*.785f-150+130*Swell(v/310+5,wx/700)+34*Swell(v/120,wx/300+8))/440;
                float k=Floor(u),f=(Sqrt(4*(u-k-.5f)*(u-k-.5f)+.0225f)-.15f)/.8612f; // Exactly 1 where two ridges meet
                int id=(int)k;
                float along=v/370+id*3.7f;
                float crest=Max(.12f,.78f+.86f*Swell(along,id*5.3f)+.42f*Swell(along*2.6f+9,id*2.1f));
                // Broad valleys to walk in, steepening all the way to the crest.
                float side=Max(0,1-f),profile=.24f*side+.76f*side*side;
                return 26*Ease(80,220,inland)+175*Ease(230,1020,inland)+Mix(75,285,Ease(300,980,inland))*crest*profile*Ease(110,380,inland);
            }
            default:
            {
                float edge=inland+170*Swell(wx/430,wz/430);
                float upland=205*Ease(120,820,edge)+26*Ease(500,1100,edge)*(1+Swell(wx/330+3,wz/330));
                return upland;
            }
        }
    }

    // Lone summits of the plateau, scattered on a coarse grid.
    private float Giants(float x,float z,float inland)
    {
        const float grid=1150;
        float most=0;
        int gi=(int)Floor(x/grid),gj=(int)Floor(z/grid);
        for(int j=gj-1;j<=gj+1;j++)
        for(int i=gi-1;i<=gi+1;i++)
        {
            var at=new Vector2((i+.5f+.27f*Hash(i,j+77))*grid,(j+.5f+.27f*Hash(i-41,j))*grid);
            most=Max(most,PeakAt(x,z,at,330+95*Hash(i+5,j-5),430+70*Hash(i,j+9)));
        }
        return most*Ease(620,1000,inland);
    }

    // Cliffs and ledges. Tall risers, broad treads, and ramps where they fade.
    private float Ledges(float x,float z,float h)
    {
        const float step=27;
        float open=Ease(-.30f,.05f,Swell(x/150+61,z/150)+.45f*Noise(x/47,z/47+3));
        float at=h/step+.20f*Swell(x/120-7,z/120)+.05f*Noise(x/19,z/19);
        float k=Floor(at),f=at-k;
        float half=.045f+.03f*(1+Noise(x/33+k*9,z/33)),mid=.74f;
        float cut=k+.30f*f+.70f*Ease(mid-half,mid+half,f);
        // A second, lower sill below some of the great faces.
        float sill=.10f*(Ease(.36f,.42f,f)-f*.8f)*Ease(-.1f,.3f,Noise(x/60,z/60+k*5));
        return h+(cut+sill-at)*step*open*Ease(24,60,h);
    }

    // Cliffs about as high as the woodland's, one above another, with turf on
    // the ledges between them and slopes to walk up where they fade.
    private float Shelves(float x,float z,float h,float grade,float finest)
    {
        const float step=12.5f;
        float amount=Ease(12,34,h)*(1-.8f*Ease(245,320,h))*(1-Ease(9,26,finest))*Ease(-.42f,-.12f,Swell(x/120+61,z/120)+.35f*Noise(x/41,z/41+3));
        if(amount<=0)return h;
        float at=h/step+.85f*Swell(x/130-7,z/130)+.20f*Noise(x/36,z/36)+.085f*Noise(x/12.5f,z/12.5f+4);
        float k=Floor(at),f=at-k,half=Math.Clamp(Max(1.35f,finest*.9f)*Max(grade,.2f)/step,.025f,.24f);
        float mid=.62f+.10f*Noise(x/60+k*9,z/60);
        float cut=k+.30f*f+.70f*Ease(mid-half,mid+half,f);
        // Each cliff starts and stops by itself, and none cuts a slope that is already a wall.
        amount*=(1-Ease(.95f,1.5f,grade))*Ease(-.38f,.02f,Swell(x/85-k*3.3f,z/85+k*1.7f)+.25f*Noise(x/29,z/29+k*5));
        return h+(cut-at)*step*amount;
    }

    // Bands of rock with turf between them, so that a slope is never one slab.
    private float Sills(float x,float z,float h,float grade)
    {
        const float step=8.5f;
        float at=h/step+.9f*Swell(x/90+19,z/90)+.35f*Noise(x/27,z/27+8)+.10f*Noise(x/9,z/9);
        float k=Floor(at),f=at-k;
        float cut=k+.38f*f+.62f*Ease(.66f,.86f,f);
        return h+(cut-at)*step*.9f*Ease(-.15f,.25f,Swell(x/70-k*3.3f,z/70+k*1.7f))*Ease(12,40,h)*(1-Ease(.75f,1.15f,grade));
    }

    /// <summary>Height with mountains. Finest is the sample spacing, so that far samples skip what they cannot show.</summary>
    private float Mountain(int x,int z,float ground,float inland,float finest)
    {
        if(inland<=90)return ground;
        const float reach=9;
        float m=Massif(x,z,inland);
        float ix=CoastalField(x+(int)reach,z),iz=CoastalField(x,z+(int)reach);
        float gx=(Massif(x+reach,z,ix)-m)/reach,gz=(Massif(x,z+reach,iz)-m)/reach;
        float fade=Ease(100,320,inland),h;
        if(Peaks!='B')
        {
            // Where the ground turns over on a crest or a valley floor the pattern
            // would swing round within a few metres and leave a row of spikes.
            const float back=42;
            float fx=(Massif(x+back,z,CoastalField(x+(int)back,z))-m)/back,fz=(Massif(x,z+back,CoastalField(x,z+(int)back))-m)/back;
            float bx=(m-Massif(x-back,z,CoastalField(x-(int)back,z)))/back,bz=(m-Massif(x,z-back,CoastalField(x,z-(int)back)))/back;
            gx=(fx+bx)*.5f;gz=(fz+bz)*.5f;
            fade*=Ease(.62f,.98f,Sqrt(gx*gx+gz*gz)/(.5f*(Sqrt(fx*fx+fz*fz)+Sqrt(bx*bx+bz*bz))+.01f));
        }
        switch(Peaks)
        {
            case 'A':
                h=Erode(x,z,m,gx,gz,300,24*fade,2,finest);
                h=Ledges(x,z,h);
                break;
            case 'D':
                h=Erode(x,z,m,gx,gz,290,36*fade*Mix(.45f,1,Ease(150,280,m)),5,finest);
                break;
            case 'B':
                h=Erode(x,z,m,gx,gz,300,40*fade,5,finest);
                break;
            default:
                h=Erode(x,z,m,gx,gz,260,26*fade,4,finest);
                float g=Giants(x,z,inland);
                if(g>0)
                {
                    float px=(Giants(x+reach,z,ix)-g)/reach,pz=(Giants(x,z+reach,iz)-g)/reach;
                    h+=Erode(x,z,g,px,pz,250,46*Ease(10,150,g),5,finest);
                }
                break;
        }
        h=Max(0,h);
        if(h>200)
        {
            // Broken teeth along the tops.
            float tx=x,tz=z;
            float teeth=Peaks=='B'
                // Whole number division, which breaks the crags into square blocks. Kept so that B stays as it was shown.
                ?(.45f-Abs(Swell(x/74+5,z/74)))+.55f*(.45f-Abs(Swell(x/31-8,z/31+3)))+.14f*(.45f-Abs(Noise(x/14,z/14+9)))
                :(.45f-Abs(Swell(tx/74+5,tz/74)))+.55f*(.45f-Abs(Swell(tx/31-8,tz/31+3)))+.14f*(finest<4?1:0)*(.45f-Abs(Noise(tx/14,tz/14+9)));
            float jag=Peaks switch{'A'=>6,'B' or 'D'=>30,_=>20};
            h+=jag*teeth*Ease(200,330,h);
        }
        if(Peaks=='D')h=Shelves(x,z,h,Sqrt(gx*gx+gz*gz),finest);
        else if(finest<20 && Peaks!='A')h=Sills(x,z,h,Sqrt(gx*gx+gz*gz));
        if(finest<6)
        {
            float rough=Ease(40,120,h);
            h+=rough*(1.5f*Noise(x/21f,z/21f+5)+.7f*Noise(x/8.3f-3,z/8.3f)+.22f*Noise(x/3.1f,z/3.1f));
        }
        // The six metre levels of the lowlands give way to the mountain.
        return Mix(ground,Upland,Ease(8,60,h))+h;
    }

    // Beaches that look over a stretch of water toward high ground.
    internal string Inlets()
    {
        var found=new System.Collections.Concurrent.ConcurrentBag<(float Score,string Text)>();
        System.Threading.Tasks.Parallel.For(-90,130,j=>{
            for(int i=-110;i<150;i++)
            {
                int x=(int)Landing.X+i*16,z=(int)Landing.Y+j*16;
                float h=NaturalVertex(x,z,out _,4);
                if(h is <.5f or >1.7f)continue;
                for(int a=0;a<24;a++)
                {
                    var d=Vector2.Up.Rotated(a*Tau/24);
                    int wet=0,n=0;float far=0,near=0;
                    for(int r=16;r<150;r+=12,n++)if(NaturalVertex((int)(x+d.X*r),(int)(z+d.Y*r),out _,4)<0)wet++;
                    if(wet<n*.75f)continue;
                    float dry=0,sky=0;int crests=0;float top=0;
                    foreach(float side in new[]{-.36f,-.18f,0,.18f,.36f})
                    {
                        var q=d.Rotated(side);float best=0;
                        for(int r=160;r<3000;r+=40)
                        {
                            float y=NaturalVertex((int)(x+q.X*r),(int)(z+q.Y*r),out _,20);
                            if(r<900 && y>0 && dry==0)dry=r;
                            float up=(y-3)/r;
                            if(up>best+.012f){crests++;best=up;}
                            top=Max(top,y);
                        }
                        sky+=Min(best,.26f);
                    }
                    if(dry==0)continue;
                    found.Add((sky+.012f*Min(crests,24),$"{x},{z},{a*15}  water to {dry:0} m, skyline {Mathf.RadToDeg(Atan(sky/5)):0.0} deg, steps {crests}, top {top:0}"));
                }
            }
        });
        return string.Join("\n",found.OrderByDescending(f=>f.Score).Take(24).Select(f=>f.Text));
    }

    // Level places between two heights with the most ridges one behind another.
    // With climb, also a steady way up to them from behind.
    internal string Outlooks(float low,float high,bool climb)
    {
        var found=new System.Collections.Concurrent.ConcurrentBag<(float Score,int X,int Z,string Text)>();
        float At(float x,float z,float fine)=>NaturalVertex((int)x,(int)z,out _,fine);
        System.Threading.Tasks.Parallel.For(-20,220,j=>{
            for(int i=-60;i<260;i++)
            {
                int x=i*11,z=j*11;
                float h=At(x,z,8);
                if(h<low || h>high)continue;
                if(Abs(At(x+6,z,4)-At(x-6,z,4))/12>.42f || Abs(At(x,z+6,4)-At(x,z-6,4))/12>.42f)continue;
                for(int a=0;a<24;a++)
                {
                    var d=Vector2.Up.Rotated(a*Tau/24);
                    float drop=0;
                    if(climb)
                    {
                        bool steady=true;float last=h;
                        for(int r=8;r<=112 && steady;r+=8)
                        {
                            float y=At(x-d.X*r,z-d.Y*r,4),g=(last-y)/8;
                            steady=g>-.12f && g<.62f;last=y;
                        }
                        drop=h-last;
                        if(!steady || drop<24)continue;
                    }
                    if(At(x+d.X*45,z+d.Y*45,8)>h-4)continue;
                    float score=0;int total=0;float top=0;
                    foreach(float side in new[]{-.34f,-.17f,0,.17f,.34f})
                    {
                        var q=d.Rotated(side);float best=-1;float since=0;int layers=0;
                        for(int r=24;r<3600;r+=r<600?20:45)
                        {
                            float up=(At(x+q.X*r,z+q.Y*r,16)-h-1.7f)/r;
                            if(up>best+.002f){if(since>110){layers++;score+=Min(1,since/300);}best=up;since=0;}
                            else since+=r<600?20:45;
                        }
                        total+=layers;top=Max(top,best);
                        score+=2.2f*Ease(.0f,.14f,best)-4*Ease(.24f,.36f,best);
                    }
                    if(climb)score+=drop*.02f;
                    found.Add((score,x,z,$"{x},{z},{a*15} ground {h:0}, layers {total}, skyline up {Mathf.RadToDeg(Atan(top)):0.0} deg, climb {drop:0}, score {score:0.0}"));
                }
            }
        });
        var kept=new System.Collections.Generic.List<(float Score,int X,int Z,string Text)>();
        foreach(var f in found.OrderByDescending(f=>f.Score))
        {
            if(kept.Exists(k=>Math.Abs(k.X-f.X)+Math.Abs(k.Z-f.Z)<130))continue;
            kept.Add(f);if(kept.Count==12)break;
        }
        return string.Join("\n",kept.Select(f=>f.Text));
    }

    // The gentlest way up to a place from somewhere well below it.
    internal string Route(int tx,int tz,float length)
    {
        const int cell=2,half=110,wide=2*half+1;
        var y=new float[wide*wide];
        System.Threading.Tasks.Parallel.For(0,wide*wide,n=>y[n]=NaturalVertex(tx+(n%wide-half)*cell,tz+(n/wide-half)*cell,out _,1));
        var cost=new float[wide*wide];var way=new float[wide*wide];var from=new int[wide*wide];
        Array.Fill(cost,float.MaxValue);
        var open=new System.Collections.Generic.PriorityQueue<int,float>();
        int start=half*wide+half;cost[start]=0;from[start]=-1;open.Enqueue(start,0);
        while(open.TryDequeue(out int at,out float c))
        {
            if(c>cost[at] || way[at]>length)continue;
            for(int j=-2;j<=2;j++)for(int i=-2;i<=2;i++)
            {
                int a=at%wide+i,b=at/wide+j,to=b*wide+a;
                if(i==0 && j==0 || a<1 || b<1 || a>=wide-1 || b>=wide-1)continue;
                float d=Sqrt(i*i+j*j)*cell,grade=Abs(y[to]-y[at])/d;
                float side=Max(Abs(y[to+1]-y[to-1]),Abs(y[to+wide]-y[to-wide]))/(2*cell);
                if(grade>.75f || side>.95f)continue;
                float next=c+d*(1+3*grade*grade+3*side*side);
                if(next>=cost[to])continue;
                cost[to]=next;way[to]=way[at]+d;from[to]=at;open.Enqueue(to,next);
            }
        }
        var ends=Enumerable.Range(0,wide*wide).Where(n=>way[n]>length*.93f && way[n]<=length).OrderByDescending(n=>y[start]-y[n]).ToList();
        var text=new System.Collections.Generic.List<string>();var used=new System.Collections.Generic.List<int>();
        foreach(int end in ends)
        {
            if(used.Exists(u=>Math.Abs(u%wide-end%wide)+Math.Abs(u/wide-end/wide)<18))continue;
            used.Add(end);var line=new System.Collections.Generic.List<string>();float last=float.MaxValue;
            for(int n=end;n>=0;n=from[n])
                if(last-way[n]>=5 || n==end || from[n]<0){last=way[n];line.Add($"{tx+(n%wide-half)*cell},{tz+(n/wide-half)*cell}");}
            text.Add($"up {y[start]-y[end]:0} m over {way[end]:0} m: {string.Join(";",line)}");
            if(used.Count==4)break;
        }
        return string.Join("\n",text);
    }

    // Seconds spent and a shaded map, to choose where to stand.
    internal Image PeaksMap(Vector2 middle,int size,float metres)
    {
        var image=Image.CreateEmpty(size,size,false,Image.Format.Rgb8);
        var rows=new Color[size*size];
        System.Threading.Tasks.Parallel.For(0,size,j=>{
            for(int i=0;i<size;i++)
            {
                int x=(int)(middle.X+(i-size/2)*metres),z=(int)(middle.Y+(j-size/2)*metres);
                float h=NaturalVertex(x,z,out _,metres*.7f);
                int d=Math.Max(2,(int)metres);
                float lit=(h-NaturalVertex(x-d,z-d,out _,metres*.7f))/d*.7f+.62f;
                var c=h<=0?new Color(.12f,.3f,.42f):h<60?new Color(.32f,.5f,.3f):h<TreeLine?new Color(.42f,.5f,.34f):h<SnowLine?new Color(.6f,.56f,.5f):new Color(.95f,.97f,1);
                if(h>0){c=new Color(c.R*lit,c.G*lit,c.B*lit);if((int)Floor(h/50)!=(int)Floor((h-Abs(lit-.62f)*metres)/50))c=c.Darkened(.25f);}
                if(new Vector2(x,z).DistanceTo(Landing)<20)c=Colors.Red;
                if(Math.Abs(x%500)<metres || Math.Abs(z%500)<metres)c=c.Lerp(Colors.Black,.18f);
                if(Math.Abs(x)<metres || Math.Abs(z)<metres)c=c.Lerp(Colors.Red,.35f);
                rows[j*size+i]=c;
            }
        });
        for(int j=0;j<size;j++)for(int i=0;i<size;i++)image.SetPixel(i,j,rows[j*size+i]);
        return image;
    }
}
