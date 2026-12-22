using Godot;

public partial class Marker : MeshInstance3D
{
    readonly ImmediateMesh ring = new();
    readonly StandardMaterial3D material=new() {
        ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode=BaseMaterial3D.CullModeEnum.Disabled,
        VertexColorUseAsAlbedo=true, VertexColorIsSrgb=true, Transparency=BaseMaterial3D.TransparencyEnum.Alpha};

    public override void _Ready()
    {
        Mesh=ring;
        CastShadow=ShadowCastingSetting.Off;
    }

    public void ShowAt(Coast ground,Vector2 p,float radius,Color color)
    {
        Visible=true;
        ring.ClearSurfaces();
        ring.SurfaceBegin(Godot.Mesh.PrimitiveType.Triangles,material);
        // The outer seam is the exact brush edge, even on a slope. Eight
        // inward points mark the radius without hiding the edited surface.
        Vector3 At(float i,float r){
            Vector2 q=p+Vector2.FromAngle(i*Mathf.Tau/96)*r;
            return new(q.X,ground.Height(q.X,q.Y)+.067f,q.Y);
        }
        void Face(Vector3 a,Vector3 b,Vector3 c){
            ring.SurfaceAddVertex(a);ring.SurfaceAddVertex(b);ring.SurfaceAddVertex(c);
        }
        var a=At(0,radius);
        var b=At(0,radius-.052f);
        for(int i=0;i<96;i++){
            var c=At(i+1,radius);
            var d=At(i+1,radius-.052f);
            ring.SurfaceSetColor(new Color(color,i%3==0?.44f:.95f));
            Face(a,b,c);Face(b,d,c);
            if(i%12==0){
                float length=i%24==0?.29f:.18f;
                var tip=At(i,radius-length);
                ring.SurfaceSetColor(new Color("ffdb92"));
                Face(b,At(i-.48f,radius-.12f),tip);
                ring.SurfaceSetColor(color);
                Face(b,tip,At(i+.48f,radius-.12f));
            }
            a=c;b=d;
        }
        ring.SurfaceEnd();
    }
}
