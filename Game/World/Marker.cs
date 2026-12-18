using Godot;
using System;

public partial class Marker : MeshInstance3D
{
    readonly ImmediateMesh ring = new();
    readonly StandardMaterial3D material=new() {
        ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode=BaseMaterial3D.CullModeEnum.Disabled,
        NoDepthTest=true, Transparency=BaseMaterial3D.TransparencyEnum.Alpha};
    public void ShowAt(Coast ground,Vector2 p,float radius,Color color)
    {
        Mesh=ring;Visible=true;
        CastShadow=ShadowCastingSetting.Off;
        material.AlbedoColor=color; ring.ClearSurfaces();
        ring.SurfaceBegin(Godot.Mesh.PrimitiveType.TriangleStrip,material);
        for(int i=0;i<=96;i++) {
            Vector2 v=Vector2.FromAngle(i*Mathf.Tau/96);
            Point(v,radius); Point(v,radius-.065f);
        }
        ring.SurfaceEnd();
        void Point(Vector2 v,float r) {
            Vector2 q=p+v*r;
            ring.SurfaceAddVertex(new(q.X,ground.Height(q.X,q.Y)+.067f,q.Y));
        }
    }
}
