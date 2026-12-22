using Godot;

// Clip the corners to match the flaps on the trail pack. Keep the wash
// inside the original rect so pointer and keyboard bounds stay identical.
internal static class Inlay
{
    static readonly Color brass=new("ebbb71"), fern=new("7bc5ab");
    internal static void Panel(CanvasItem canvas,Rect2 area,Color colour,float cut,bool trim=false)
    {
        float l=area.Position.X,r=area.End.X,t=area.Position.Y,b=area.End.Y;
        float c=Mathf.Clamp(cut,0,Mathf.Min(area.Size.X,area.Size.Y)*.42f);
        Vector2[] points={new(l+c,t),new(r-c,t),new(r,t+c),new(r,b-c),new(r-c,b),new(l+c,b),new(l,b-c),new(l,t+c)};
        bool dark=colour.R<.45f,wide=area.Size.X>=82;
        if(area.Size.Y<28||colour.A<.52f){
            canvas.DrawColoredPolygon(points,colour);
            return;
        }
        Color light=dark?colour.Lerp(new Color(fern,colour.A),wide?.105f:.073f):colour.Lightened(.17f);
        Color shade=colour.Darkened(dark?.21f:.13f);
        canvas.DrawPolygon(points,new[]{light,light,colour,shade,shade,shade,colour,light});
        if(trim){
            Color edge=new(brass,.84f);
            for(int i=0;i<8;i+=2){
                Vector2 a=points[(i+7)%8],z=points[i];
                var from=a.MoveToward(points[(i+6)%8],17);
                var to=z.MoveToward(points[i+1],17);
                canvas.DrawPolyline(new[]{from,a,z,to},edge,1.6f,true);
            }
            float x=area.GetCenter().X;
            canvas.DrawColoredPolygon(new Vector2[]{new(x-6,t),new(x,t-3),new(x+6,t),new(x,t+3)},brass);
        }else if(wide){
            canvas.DrawLine(points[0],points[1],dark?new Color(fern,.31f):new Color("fff0b6"),1,true);
            canvas.DrawLine(points[4],points[5],new Color("06172288"),1,true);
        }
    }
}
