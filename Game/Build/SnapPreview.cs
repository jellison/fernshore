using Godot;

// The preview shows the footprint, end joints and the actual support height.
// Reuse two meshes between cursor moves. They do not join the collision world.
public partial class Expedition {
    MeshInstance3D snapGuide;
    ImmediateMesh guideMesh;
    Site? shownSite;
    bool lastLegal;
    float lastGrade;
    void HideSnap(){
        if(IsInstanceValid(snapGuide))snapGuide.Visible=false;
    }
    void ShowSnap(Site site,bool legal){
        if(!IsInstanceValid(snapGuide) || snapGuide.GetParent()!=island){
            guideMesh=new ImmediateMesh();
            snapGuide=new MeshInstance3D{
                Mesh=guideMesh,Name="SnapGuide",
                CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,
                MaterialOverride=new StandardMaterial3D {
                    ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,
                    CullMode=BaseMaterial3D.CullModeEnum.Disabled,
                    VertexColorUseAsAlbedo=true, NoDepthTest=true,RenderPriority=3,
                    Transparency=BaseMaterial3D.TransparencyEnum.Alpha
                }
            };
            island.AddChild(snapGuide);shownSite=null;
        }
        snapGuide.Visible=true;
        float y=ghost.Position.Y;
        if(site==shownSite && legal==lastLegal && y==lastGrade)return;
        shownSite=site;lastLegal=legal;lastGrade=y;
        Camp.Pose(snapGuide,site,y);
        guideMesh.ClearSurfaces();
        guideMesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
        var tint=new Color(legal?"8cfad5":"ff9577");
        float w=site.Width*.5f,d=Mathf.Max(site.HalfDepth,.16f);
        void Strip(float x,float z,float dx,float dz,float h,float a){
            guideMesh.SurfaceSetColor(new Color(tint,a));
            Vector3 p=new(x,h,z),u=new(dx,0,0),v=new(0,0,dz);
            guideMesh.SurfaceAddVertex(p);guideMesh.SurfaceAddVertex(p+v);guideMesh.SurfaceAddVertex(p+u);
            guideMesh.SurfaceAddVertex(p+u);guideMesh.SurfaceAddVertex(p+v);guideMesh.SurfaceAddVertex(p+u+v);
        }
        void Frame(float h,float intensity){
            foreach(int a in new[]{-1,1}){
                Strip(-w,a*d-.01f,2*w,.02f,h,.63f*intensity);
                Strip(a*w-.01f,-d,.02f,2*d,h,.63f*intensity);
                foreach(int b in new[]{-1,1}){
                    Strip(a*w-.025f,b*d-.025f,.05f,-b*.25f,h,intensity);
                    Strip(a*w-.025f,b*d-.025f,-a*.25f,.05f,h,intensity);
                }
            }
        }
        Frame(.08f,site.Kind==Piece.Roof?.55f:1);
        if(site.Kind==Piece.Roof)Frame(2.16f,1);
        guideMesh.SurfaceEnd();
    }
}
