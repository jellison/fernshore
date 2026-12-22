using Godot;
using System;
using static System.MathF;

// Shared by the modular kit and the older gate and shelter builder. All trim
// is part of the source mesh so previews, placement and reload agree.
internal static class Carpentry
{
    internal const int Strips=9;
    internal static readonly Vector2 Plain=new(.5f/Strips,.5f);
    private static ShaderMaterial material;
    internal static ShaderMaterial Finish()
    {
        if(material!=null) return material;
        material=Woodland.Material("Carpentry","Build");
        material.SetShaderParameter("grain",Grain());
        return material;
    }

    // Long brush strokes bend around the heart of a knot. Store value,
    // recess and glints separately so a single tile works on cedar and dye.
    private static Texture2D Grain()
    {
        const int band=96, h=640;
        var pixels=new byte[Strips*band*h*3];
        static byte Pack(float value)=>(byte)Math.Clamp(value*255,0,255);
        for(int y=0;y<h;y++)
        for(int s=0;s<Strips;s++)
        {
            float v=(y+.5f)/h;
            float curl=.033f*Sin(v*10+s)+.017f*Sin(v*23+2*s);
            float dz=(v-(.19f+.078f*s))*5f;
            for(int x=0;x<band;x++)
            {
                int k=((y*Strips+s)*band+x)*3;
                if(s==0){pixels[k]=134;pixels[k+1]=255;continue;}
                float u=(x+.5f)/band;
                float dx=u-.5f-.21f*Cos(s*7)+curl+dz*.29f;
                float r=Sqrt(dx*dx+dz*dz);
                bool knot=s is 2 or 4 or 7;
                float warp=knot?dx*.69f*Exp(-10*r*r):0;
                float p=u+curl-warp+.016f*Sin(12*u+v*6+s);
                float phase=3.75f*p+.24f*Sin(p*8+v*4)+s;
                float line=Cos(phase*Mathf.Tau);
                float brush=Sin(p*47+v*3)+.41f*Cos(p*128+v*12);
                float value=.531f+.032f*line+.027f*brush+.049f*Sin(12*p+s);
                // Break up the long strokes with a few broad, slanted facets.
                if(Sin(v*15+s+4*p)+.45f*line>1.03f)value+=.062f;
                if(brush>.96f && line<-.13f)value+=.078f;
                float glint=.32f*Mathf.SmoothStep(.78f,1.19f,brush);
                float length=Sin(v*29+phase*1.3f);
                if(line<-.72f && length>-.47f)value-=.053f;
                if(brush< -1.06f && length>.0f)value-=.078f;
                if(knot && r<.25f){
                    float swirl=.41f+.093f*Sin(133*r+dx*5);
                    value=Mathf.Lerp(r<.059f?.19f:swirl,value,Mathf.SmoothStep(.136f,.246f,r));
                }
                float split=Abs(u-.5f+.27f*Sin(s*5f)+.025f*Sin(v*63+s));
                if(split<.024f-v*.17f || split<.019f-(1-v)*.14f)value*=.48f;
                float seam=Mathf.SmoothStep(.061f,.099f,Min(u,1-u));
                float end=Mathf.SmoothStep(0,.065f,Min(v,1-v));
                pixels[k]=Pack(value);
                pixels[k+1]=Pack((.045f+.955f*seam)*(.60f+.40f*end));
                pixels[k+2]=Pack(glint);
            }
        }
        using var image=Image.CreateFromData(band*Strips,h,false,Image.Format.Rgb8,pixels);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    internal static readonly Color Brass=new("ffc768"), Light=new("fff1b2"),
        Bronze=new("96512c"), Pine=new("144444"), Jade=new("237570");
    internal static readonly Color[] Shingles={
        new("27605e"),new("286762"),new("347973"),new("315860"),
        new("265358"),new("366e6e"),new("356960"),new("438374")
    };

    internal delegate void Polygon(Vector3 normal,Color color,params Vector3[] ring);
    // A clipped butt with a thin bright bevel. Each upper course covers the
    // next, so only the last few centimetres need the split end and shadow.
    internal static void Shake(Polygon face,Action<Vector3,Vector3,Vector3,Vector3> top,
        int side,float slope,float x0,float x1,float y,float z0,float z1,
        float edgeDepth,Color tint)
    {
        Vector3 P(float x,float z)=>new(side*x,y-x*slope,z);
        float cut=(z1-z0)*.16f;
        var a=P(x0,z0);
        var b=P(x0,z1);
        var c=P(x1-cut,z1);
        var d=P(x1-cut,z0);
        var e=P(x1,z1-cut);
        var f=P(x1,z0+cut);
        top(a,b,c,d);
        face(Vector3.Up,tint.Lightened(.1f),d,c,e,f);
        var dark=tint.Darkened(.51f);
        var down=Vector3.Down*.044f;
        var edge=Vector3.Down*edgeDepth;
        face(Vector3.Right*side,dark,f,e,e+down,f+down);
        face(Vector3.Forward,dark,a,d,d+edge,a+edge);
        face(Vector3.Forward,dark,d,f,f+down,d+edge);
        face(Vector3.Back,dark,b,c,c+edge,b+edge);
        face(Vector3.Back,dark,c,e,e+down,c+edge);
    }

    // A split leaf like the one sewn onto Wren's cape. Convex facets are
    // inlaid on a fixed plane, with warm and cool sides to the midrib.
    internal static void Sprig(Polygon face,Vector3 at,int sign,float width,float height)
    {
        var n=Vector3.Back*sign;
        Vector3 P(float x,float y)=>at+new Vector3(x*width,y*height,0);
        face(n,Brass,P(-.032f,-.48f),P(0,.17f),P(.032f,-.48f));
        face(n,Light,P(0,.052f),P(-.147f,.30f),P(0,.51f));
        face(n,Brass,P(0,.052f),P(.147f,.30f),P(0,.51f));
        for(int i=0;i<3;i++){
            float y=-.426f+i*.169f;
            float w=i==2?.38f:.484f;
            foreach(int s in new[]{-1,1})
            {
                var tip=P(s*w,y+.343f);
                var basePt=P(0,y);
                face(n,s<0?Light:Brass,basePt,P(s*w*.42f,y+.201f),tip);
                face(n,s<0?Brass:new Color("cd813d"),basePt,P(s*w*.76f,y+.128f),tip);
            }
        }
    }
}
