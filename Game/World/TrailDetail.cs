using Godot;
using System;
using System.Collections.Generic;
using static System.MathF;

public partial class Coast
{
    // Trail-side stones and flower heads are grouped into short runs. A brush
    // stroke rebuilds only the runs it touches. They never affect collision.
    readonly Dictionary<int,MeshInstance3D> margins=new();
    static readonly Color[] petalColors={new("e89b44"),new("f6e2c4"),new("b3a5da"),new("e7bf61")};
    static readonly Color[] stones={new("97785d"),new("b59c77"), new("a89b83"),new("847869")};
    // Trail decorations use their own mesh, separate from Flora's grass.
    // Coalesce overlapping edits in the same tick, particularly on reconnect.
    readonly HashSet<Site> builtOver=new();
    float dirtyLow=float.PositiveInfinity,dirtyHigh=float.NegativeInfinity;
    internal void CoverTrail(Site s,int delta){
        if(s.Kind==Piece.Roof||TrailDistance(s.Xz.X,s.Xz.Y)>11)return;
        if(delta>0)builtOver.Add(s);else builtOver.Remove(s);
        if(float.IsPositiveInfinity(dirtyLow))Callable.From(RefreshTrail).CallDeferred();
        dirtyLow=Min(dirtyLow,s.Xz.Y-2.5f);
        dirtyHigh=Max(dirtyHigh,s.Xz.Y+2.5f);
    }
    void RefreshTrail(){
        if(IsInsideTree())Verge(dirtyLow,dirtyHigh);
        dirtyLow=float.PositiveInfinity;dirtyHigh=float.NegativeInfinity;
    }
    bool HiddenAt(Vector3 foot){
        var p=new Vector2(foot.X,foot.Z);
        foreach(var site in builtOver)if(site.Near(p,.34f))return true;
        return false;
    }
    void Verge(float minZ=-110,float maxZ=110)
    {
        if(Wilderness){
            foreach(var edge in margins.Values)edge.Visible=false;
            return;
        }
        for(int chunk=Math.Max(-10,(int)Floor((minZ-1.5f)/12));chunk<=Math.Min(9,(int)Floor((maxZ+1.5f)/12));chunk++)
        {
            if(!margins.TryGetValue(chunk,out var mesh)){
                var material=new StandardMaterial3D{VertexColorUseAsAlbedo=true,VertexColorIsSrgb=true,
                    CullMode=BaseMaterial3D.CullModeEnum.Disabled,Roughness=1};
                mesh=new MeshInstance3D{Name="Trailside",MaterialOverride=material,VisibilityRangeEnd=42f};
                margins[chunk]=mesh;
                AddChild(mesh);
            }
            mesh.Visible=true;
            var rng=new Random(unchecked(_seed*251+chunk*229+382));
            float Range(float a,float b)=>a+(b-a)*rng.NextSingle();
            var positions=new List<Vector3>(); var colors=new List<Color>(); var normals=new List<Vector3>();
            Vector3 up=Vector3.Up;
            Vector3 Along(float angle)=>new(Cos(angle),0,Sin(angle));
            // Still consume the same seeded random draws for covered plants.
            bool hidden=false;
            void Face(Vector3 a,Vector3 b,Vector3 c, Color baseColor,Color tip)
            {
                if(hidden)return;
                Vector3 n=(b-a).Cross(c-a).Normalized();
                if(n.Y<0)n=-n;
                n=(n+up*.44f).Normalized();
                positions.Add(a);positions.Add(b);positions.Add(c);
                normals.Add(n);normals.Add(n);normals.Add(n);
                colors.Add(baseColor); colors.Add(tip);colors.Add(tip);
            }
            Vector3 Surface(float x,float z)=>new(x,Height(x,z),z);
            void Gravel(float x,float z,float r){
                if(Height(x,z)<.6f)return;
                var center=Surface(x,z)-up*r*.12f;
                hidden=HiddenAt(center);
                float angle=Range(0,6.28f);
                var axis=Along(angle)*r;var side=axis.Cross(up)*Range(.5f,.88f);
                var apex=center+up*r*Range(.38f,.67f)+axis*.2f;
                var color=stones[rng.Next(4)];
                float a=Range(.76f,1);
                Vector3 Edge(int i)=>center+axis*(.97f*Cos(i*Tau/7))+side*(a*Sin(i*Tau/7));
                for(int i=0;i<7;i++){
                    var e=Edge(i);var f=Edge(i+1);var col=color.Darkened(Range(0,.16f));
                    Face(apex,e,f,col,col.Darkened(.34f));
                }
            }
            void Bloom(Vector3 foot,float height,float angle, Color tint){
                if(foot.Y<1.9f)return;
                hidden=HiddenAt(foot);
                Vector3 top=foot+up*height+Along(angle)*height*.34f;
                Color leaf=new("85934c");
                for(int k=0;k<2;k++){
                    var span=Along(angle+k*1.57f)*.004f;
                    Face(foot-span,top+span,foot+span,leaf.Darkened(.4f),leaf);
                    Face(top+span,foot-span,top-span,leaf,leaf.Darkened(.25f));
                }
                for(int i=0;i<5;i++){
                    float t=angle+2.4f*i;Vector3 d=Along(t);
                    var stem=foot.Lerp(top,.12f*i);
                    var mid=stem+(d*.32f+up*.24f)*height;
                    var tip=mid+(d*.22f+up*.07f)*height;
                    var blade=d.Cross(up)*height*.072f;
                    Face(stem,mid-blade,mid+blade,leaf.Darkened(.55f),leaf);
                    Face(tip,mid+blade,mid-blade,leaf.Lightened(.18f),leaf);
                }
                var normal=(up+Along(angle)*.7f).Normalized();
                Vector3 raxis=Along(angle+1.571f),raxis2=normal.Cross(raxis);
                var radius=height*.182f;
                for(int j=0;j<8;j++){
                    float t=Tau*j/8+angle;
                    var d=raxis*Sin(t)+raxis2*Cos(t);var across=d.Cross(normal);
                    var mid=top+(d*.72f+normal*.17f)*radius;
                    var side=across*.3f*radius;
                    var tip=top+(d+normal*Range(.12f,.43f))*radius;
                    Face(top,mid+side,mid-side,tint.Darkened(.26f),tint);
                    Face(tip,mid-side,mid+side,tint.Lightened(.18f),tint);
                    var center=top+normal*radius*.25f;
                    Face(center,top+(d*.29f+across*.13f)*radius,top+(d*.29f-across*.13f)*radius,new Color("ffcf53"),new Color("b25e25"));
                }
            }
            foreach(float sign in new[]{-1f,1f}){
                for(int i=0;i<24;i++){
                    float z=chunk*12+Range(0,12);
                    float x=Trail(z)+sign*Range(.42f,2.4f);
                    float radius=Range(.024f,.095f)*(TrailDistance(x,z)<1.14f?.66f:1);
                    Gravel(x,z,radius);
                    for(int j=0;j<3;j++)Gravel(x+Range(-.19f,.19f),z+Range(-.12f,.12f),radius*Range(.28f,.67f));
                }
                for(int i=0;i<9;i++){
                    float z=chunk*12+Range(0,12);
                    float x=Trail(z)+sign*Range(1.66f,4.6f);
                    Color petals=petalColors[rng.Next(4)];
                    float size=Range(.20f,.38f);
                    for(int j=0;j<5;j++){
                        var point=Surface(x+Range(-.38f,.38f),z+Range(-.28f,.28f));
                        Bloom(point-up*.014f,size*Range(.70f,1.17f),Range(0,Tau),petals);
                    }
                }
            }
            mesh.Mesh=positions.Count==0?null:MeshOf(positions.ToArray(),normals.ToArray(),colors.ToArray());
        }
    }
}
