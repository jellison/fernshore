using Godot;
using System;

/// <summary>
/// Functions that give the same bits on every machine. The ones in MathF come
/// from each platform's own library and may differ in the last place. That is
/// enough for a host and its guest to disagree about whether a boulder fits.
/// Use these wherever a seed decides what the ground is or what stands on it.
/// Plain arithmetic and square roots are exact everywhere already.
/// </summary>
internal static class Steady
{
    // Worked in double precision and accurate to the last place or two of a float.
    public static (float Sin,float Cos) SinCos(float angle)
    {
        double turns=Math.Round(angle*(2/Math.PI)),r=angle-turns*(Math.PI/2),q=r*r;
        double sin=r*(1+q*(-1/6d+q*(1/120d+q*(-1/5040d+q*(1/362880d+q*(-1/39916800d))))));
        double cos=1+q*(-1/2d+q*(1/24d+q*(-1/720d+q*(1/40320d+q*(-1/3628800d+q*(1/479001600d))))));
        return ((long)turns&3) switch {
            0=>((float)sin,(float)cos), 1=>((float)cos,(float)-sin),
            2=>((float)-sin,(float)-cos), _=>((float)-cos,(float)sin) };
    }
    public static float Sin(float angle)=>SinCos(angle).Sin;
    public static float Cos(float angle)=>SinCos(angle).Cos;
    public static Vector2 FromAngle(float angle)
    {
        var (sin,cos)=SinCos(angle);
        return new(cos,sin);
    }
    public static Vector2 Rotated(this Vector2 v,(float Sin,float Cos) turn)=>
        new(v.X*turn.Cos-v.Y*turn.Sin,v.X*turn.Sin+v.Y*turn.Cos);

    public static float Atan2(float y,float x)=>(float)Arc(y,x);
    public static float Asin(float v)=>(float)Arc(v,Math.Sqrt(Math.Max(0,1-(double)v*v)));
    static double Arc(double y,double x)
    {
        double a=Math.Abs(x),b=Math.Abs(y);
        if(a==0 && b==0)return 0;
        double t=Math.Min(a,b)/Math.Max(a,b),start=0;
        // Halve the range, so that the series is short.
        if(t>.41421356){t=(t-1)/(t+1);start=Math.PI/4;}
        double q=t*t,sum=0;
        for(int n=21;n>0;n-=2)sum=1d/n-q*sum;
        double angle=start+t*sum;
        if(b>a)angle=Math.PI/2-angle;
        if(x<0)angle=Math.PI-angle;
        return y<0?-angle:angle;
    }

    /// <summary>A power of a number that is not negative.</summary>
    public static float Pow(float value,float power)
    {
        if(value<=0)return power==0?1:0;
        // Split off the exponent and take the logarithm of what is left, from .7 to 1.4.
        long bits=BitConverter.DoubleToInt64Bits(value);
        int two=(int)(bits>>52)-1023;
        double m=BitConverter.Int64BitsToDouble(bits&0xfffffffffffff|1023L<<52);
        if(m>1.41421356){m*=.5;two++;}
        double s=(m-1)/(m+1),q=s*s,sum=0;
        for(int n=19;n>0;n-=2)sum=1d/n+q*sum;
        const double ln2=.693147180559945309;
        double log=power*(two*ln2+2*s*sum);
        double whole=Math.Round(log/ln2),r=log-whole*ln2,result=1;
        if(whole<-1000)return 0;
        for(int n=13;n>0;n--)result=1+r/n*result;
        return (float)(result*BitConverter.Int64BitsToDouble((long)(1023+whole)<<52));
    }
}
