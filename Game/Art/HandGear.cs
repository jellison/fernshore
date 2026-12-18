using Godot;
using System.Collections.Generic;
using static System.MathF;

// Scene-lit viewmodel. Coordinates below are millimetres around the grip.
// The grip and item share a surface and cast no shadows onto the world.
public partial class HandGear : Node3D {
    static readonly Dictionary<string, ArrayMesh> shapes=new();
    MeshInstance3D tool;
    string shown;
    float time,focus,lift,pace,phase;

    public override void _Ready(){
        AddChild(tool=new MeshInstance3D{
            Name="InHand", Layers=3, Visible=false,
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off
        });
        // Compress camera-space depth to keep the tip inside the player's
        // collision radius without changing its apparent dimensions.
        Scale=Vector3.One*.42f;
    }
    public void Present(string item,bool aiming,float kick,float speed,float dt,bool loaded){
        if(tool==null)return;
        bool pipe=item=="pipe";
        if(item is not ("pipe" or "axe" or "knife" or "bloom")){
            tool.Visible=false;shown=null;lift=focus=0;return;
        }
        var key=pipe&&loaded ? "loaded" : item;
        if(shown!=key){
            if(!shapes.TryGetValue(key,out var mesh)){
                mesh=new Carver().Build(item,loaded);shapes[key]=mesh;
            }
            tool.Mesh=mesh;
            if(!pipe||shown is not ("pipe" or "loaded"))lift=0;
            shown=key;
        }
        tool.Visible=true;
        time+=dt;
        pace=Mathf.MoveToward(pace,Mathf.Clamp(speed/7,0,1),dt*5);
        phase=(phase+dt*(5+pace*8))%Mathf.Tau;
        focus=Mathf.MoveToward(focus,pipe&&aiming?1:0,dt*5.8f);
        lift=Mathf.MoveToward(lift,1,dt*4.9f);
        float a=Mathf.SmoothStep(0,1,focus),low=1-Mathf.SmoothStep(0,1,lift);
        float drift=pace*(1-.83f*a);
        var sway=new Vector3(.013f*Sin(phase)*drift,
            (.003f-.002f*a)*Sin(time*2.25f)-.18f*low-.014f*drift*(1+Cos(2*phase)),.009f*drift*Cos(phase));
        if(pipe){
            tool.Position=new Vector3(.193f,-.155f,-.44f).Lerp(new(.024f,-.099f,-.453f),a)
                +sway+new Vector3(.004f,.002f,.014f)*kick;
            tool.Rotation=new Vector3(.13f-.06f*a-.22f*low+.026f*kick,.32f-.28f*a,.05f+.034f*drift*Cos(phase));
        }else{
            bool axe=item=="axe";
            tool.Position=(axe ? new Vector3(.272f,-.193f,-.47f) : new(.223f,-.17f,-.412f))
                +sway+new Vector3(-.088f,.038f,-.135f)*kick;
            tool.Rotation=new Vector3(1.24f-.3f*low-.82f*kick,.3f,.11f+.05f*drift*Cos(phase));
        }
    }

    private sealed class Carver {
        readonly SurfaceTool surface=new();
        static readonly Vector3 X=Vector3.Right,Y=Vector3.Up,Z=Vector3.Back;
        static readonly Color Hide=new("5e3628"), Hem=new("aa6541"), Palm=new("885032"),
            Reed=new("cd8c4d"), Honey=new("e8b670"), Jade=new("326c63"), Cord=new("e7be78"),
            Flint=new("68828a"), Edge=new("c1d6ce");
        public ArrayMesh Build(string item,bool loaded){
            surface.Begin(Mesh.PrimitiveType.Triangles);
            Glove(item=="pipe");
            if(item=="pipe")Pipe(loaded);
            else if(item=="bloom")Flower();
            else Tool(item=="axe");
            var result=surface.Commit();
            surface.Dispose();
            result.SurfaceSetMaterial(0,new StandardMaterial3D{
                VertexColorIsSrgb=true, VertexColorUseAsAlbedo=true, Roughness=.73f,
                MetallicSpecular=.25f, CullMode=BaseMaterial3D.CullModeEnum.Disabled
            });
            return result;
        }
        void Tri(Vector3 a,Vector3 b,Vector3 c,Color tone){
            var n=(c-a).Cross(b-a).Normalized();
            surface.SetNormal(n); surface.SetColor(tone);
            surface.AddVertex(a*.001f);surface.AddVertex(b*.001f);surface.AddVertex(c*.001f);
        }
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color tone){
            Tri(a,b,c,tone);Tri(a,c,d,tone);
        }
        void Rod(Vector3 a, Vector3 b,float width,Color tone,float end=0,int sides=12,bool grain=false){
            var axis=(b-a).Normalized();
            var u=axis.Cross(Abs(axis.Y)<.98f?Y:X).Normalized();var v=axis.Cross(u);
            end=end==0?width:end;
            for(int k=0;k<sides;k++){
                float theta=k*Mathf.Tau/sides,next=(k+1)*Mathf.Tau/sides;
                var p=u*Cos(theta)+v*Sin(theta);
                var q=u*Cos(next)+v*Sin(next);
                var t=grain ? tone.Lerp(k%5==0 ? Honey : Hide, k%5==0?.34f:.065f*(k%3)) : tone;
                Quad(a+p*width,b+p*end,b+q*end,a+q*width,t);
                Tri(a,a+p*width,a+q*width,tone);
                Tri(b,b+q*end,b+p*end,tone);
            }
        }
        void Orb(Vector3 center,Vector3 size,Color tone){
            Vector3 Vertex(float u,float v)=>center+size*new Vector3(Cos(u)*Cos(v),Sin(v),Sin(u)*Cos(v));
            for(int i=0;i<12;i++)for(int j=-3;j<3;j++){
                float f=Mathf.Pi/6;
                var p=Vertex(i*f,j*f);var q=Vertex((i+1)*f,j*f);
                var r=Vertex((i+1)*f,(j+1)*f);var s=Vertex(i*f,(j+1)*f);
                if(j!=-3)Tri(p,q,r,tone);
                if(j!=2)Tri(p,r,s,tone);
            }
        }
        void Glove(bool pipe){
            Vector3 wrist=new(74,-17,18),elbow=pipe ? new(258,-146,150) : new(219,87,198);
            Rod(wrist,elbow,37,Hide,54,16);
            void Strap(float t,float span,float r,Color c)=>Rod(wrist.Lerp(elbow,t),wrist.Lerp(elbow,t+span),r,c,r+17*span,16);
            Strap(.02f,.09f,42,Hem);Strap(.017f,.014f,43,Cord);
            Strap(.11f,.14f,41,Jade); Strap(.15f,.02f,42,new("79a594"));
            // Rolled leather edges stop the ends of the woven cuff fraying.
            Strap(.101f,.014f,43,Hide);
            Strap(.134f,.004f,42,Cord);Strap(.191f,.005f,43,Cord);
            Strap(.238f,.011f,43,Hem);
            Strap(.262f,.02f,44,Cord);Strap(.34f,.09f,46,Hem);Strap(.43f,.018f,47,Cord);
            Orb(wrist,new(45,36,38),Hide);
            Orb(new(42,-6,5),new(43,38,53),Hide);
            // Palm heel, overlapping thumb, then individually bent fingers.
            var thumb=pipe ? new Vector3(8,-32,36) : new Vector3(14,-24,-38);
            var pad=pipe ? new Vector3(-22,-16,34) : new Vector3(-17,-13,-48);
            Rod(new(49,-19,15),thumb,22,Palm,16);
            Orb(thumb,new(17,18,17),Palm);
            Rod(thumb,pad,16,Hem,13);
            Orb(pad,new(13,13,14),Hem);
            for(int k=0;k<4;k++){
                float z=30-k*20,r=11.8f-.42f*k;
                float x=k==3?7:0;
                var joint=new Vector3(x+20,24-k,z);
                var mid=new Vector3(x-13,28-k,z+(k-1)*1.4f);
                var tip=new Vector3(x-28,4-k,z+2);
                var last=new Vector3(x-25,-12,z+2);
                Rod(new(46,14,z*.8f),joint,r+5,Palm,r+2);
                Orb(joint,new(r+2,r+2,r+1),Palm);
                Rod(joint,mid,r+1.5f,Palm,r);
                Rod(joint.Lerp(mid,.3f),joint.Lerp(mid,.43f),r+2,Hem);
                Orb(mid,new(r,r,r),Palm);
                Rod(mid,tip,r,Palm,r-1);
                Rod(mid.Lerp(tip,.17f),mid.Lerp(tip,.32f),r+.4f,Hide,r-.1f);
                Rod(mid.Lerp(tip,.37f),mid.Lerp(tip,.42f),r+.3f,Hem,r-.1f);
                Orb(tip,new(r-1,r-1,r-1),Palm);
                Rod(tip,last,r-1,Hide,r-2);
                Orb(last,new(r-2,r-2,r-2),Hide);
            }
        }
        void Segment(float start,float stop,float r,Color c,float end=0,bool grain=false)=>Rod(Z*start,Z*stop,r,c,end,18,grain);
        void Binding(float center,float r,float width){
            var below=center-width*.5f; var above=below+width;
            Segment(below-6,above+6,r-.8f,Hide);
            Segment(below,above,r,Jade);
            foreach(float z in new[]{below-4,above+1})Segment(z,z+3,r+.6f,Cord);
            int n=(int)(width/4);
            for(int k=0;k<n;k++){
                float z=below+k*width/n;
                Segment(z,z+1.55f,r+.24f,k%3==0?new("438374"):new("39776b"));
            }
        }
        void Pipe(bool loaded){
            Segment(-465,300,16,Reed,21,true);
            Segment(-470,-456,18,Honey,17);
            Segment(-471,-469,15,Hide);
            // Broken fine longitudinal streaks in the reed sheath.
            for(int i=0;i<9;i++){
                if(i==4)continue;
                float azimuth=(i-4)*.34906585f;
                var d=new Vector3(Sin(azimuth),Cos(azimuth),0);
                float start=-409+i*17;
                float end=-170-(i%3)*26;
                Vector3 Surface(float z)=>d*(16.43f+(465+z)*5/765)+Z*z;
                Rod(Surface(start),Surface(end),.77f,i%2==0?new("ae6233"):Honey,.51f,5);
            }
            Binding(-426,18.5f,26);
            Binding(-141,20.5f,32);
            Binding(105,22,29);
            Binding(210,23,34);
            Segment(-60,62,20.6f,Hide);
            for(int i=0;i<15;i++)Segment(-60+i*8,-53+i*8,21,Hem);
            // Faceted longitudinal inlay and split-reed side stiffeners.
            for(int sign=-1;sign<=1;sign+=2){
                Rod(new(sign*14,7,-414),new(sign*16,8,-153),2,Honey,2.6f,7);
                Rod(new(sign*16,7,-119),new(sign*17,7,-51),2.5f,Hem,2.6f,7);
            }
            for(int k=0;k<4;k++){
                float z=-352+k*49;
                float radius=17.45f+k*.35f;
                Quad(new(-6,radius,z),new(0,radius,z+21),new(6,radius,z),new(0,radius,z+9),Hide);
                Tri(new(-4,radius+.35f,z+3),new(0,radius+.35f,z+14),new(4,radius+.35f,z+3),Cord);
            }
            // Three rimmed openings along the upper quarter of the cane.
            var dir=new Vector3(-.38f,.92f,0);
            for(int k=0;k<3;k++){
                var p=Z*(138+k*21)+dir*20.6f;
                Rod(p-dir*3,p,6,Honey,5.5f);
                Rod(p,p+dir*.25f,4,new("362721"));
            }
            // Pale bone front bead and a dyed binding when a dart is chambered.
            Rod(new(0,15,-427),new(0,24,-427),4,Hide,3);
            Orb(new(0,24,-427),new(3.5f,3.5f,3.5f),Cord);
            if(loaded){
                Segment(80,84,22,new("c64d2c"));
                Segment(-168,-165,20,new("ce542b"));
            }
        }
        void Tool(bool axe){
            float top=axe?-277:-83;
            Segment(top,156,16,Reed,18,true);
            Segment(-66,78,18.8f,Hide);
            for(int i=0;i<17;i++)Segment(-66+i*8,-59+i*8,19.2f,Hem);
            Binding(-79,20,13);
            Binding(83,20.3f,16);
            if(axe){
                Binding(-198,18.5f,28);
                Blade(new Vector2[]{new(51,-268),new(47,-221),new(-35,-223),new(-87,-210),new(-118,-195),new(-141,-236),new(-146,-277),new(-139,-305),new(-83,-284),new(-18,-274)},new(-53,-250),34);
                // Crisscross the lacing over the widest points of the flint.
                for(int i=0;i<4;i++){
                    int dx=i*6-9;
                    Vector3 a=new(-27+dx,24,-273),b=new(16+dx,23,-220);
                    Vector3 c=new(16+dx,24,-273),d=new(-27+dx,26,-220);
                    void Lash(Vector3 start,Vector3 stop,Color color){
                        Rod(start,stop,3.6f,color);
                        Rod(start,start-Y*38,3.8f,color);
                        Rod(stop,stop-Y*38,3.8f,color);
                    }
                    Lash(a,b,i%2==0?Palm:Hem);
                    Lash(c+Y*4,d+Y*4,i%2==0?Cord:Honey);
                }
            }else{
                Blade(new Vector2[]{new(21,-70),new(-18,-70),new(-31,-115),new(-27,-147),new(-18,-185),new(-12,-198),new(-11,-210),new(-5,-227),new(15,-184),new(26,-140),new(28,-104)},new(4,-133),12);
            }
        }
        void Blade(Vector2[] edge,Vector2 center,float thick){
            Vector3 V(Vector2 p,float d)=>new(p.X,d,p.Y);
            for(int sign=-1;sign<=1;sign+=2){
                var root=V(center,sign*thick);
                Vector3 Facet(int k)=>V(edge[k].Lerp(center,.2f+.09f*(k%3)),sign*thick*(.36f+.1f*(k%4)));
                for(int i=0;i<edge.Length;i++){
                    int j=(i+1)%edge.Length;
                    var a=V(edge[i],0);var b=V(edge[j],0);
                    var p=Facet(i);var q=Facet(j);
                    var flake=a.Lerp(b,.47f)+(p-a)*.26f;
                    Tri(a,b,flake,Edge.Lerp(Flint,.09f*(i%4)));
                    Tri(b,q,flake,Edge.Lerp(Flint,.23f*(i%4)));
                    Tri(flake,q,p,Flint.Lerp(Edge,.12f*(i%5)));
                    Tri(a,flake,p,Edge.Lerp(Flint,.24f*(i%3)));
                    Tri(p,q,root,Flint.Lerp(new("334b5c"),.21f*(i%4)));
                }
            }
        }
        void Flower(){
            Segment(-174,95,5,new("4e7c42"));
            for(int n=0;n<2;n++){
                var basePt=Z*(-70-n*26);
                var tip=basePt+new Vector3(n==1 ? -58:53,6,-35);
                var ridge=basePt.Lerp(tip,.55f)+Y*9;
                for(int s=-1;s<=1;s+=2){
                    var edge=basePt.Lerp(tip,.5f)+new Vector3(8*s,0,14*s);
                    Tri(basePt,edge,ridge,new("3c642b"));
                    Tri(ridge,edge,tip,new("6e9744"));
                }
            }
            var heart=Z*-174;
            for(int k=0;k<15;k++){
                float a=k*Mathf.Tau/15;
                var outwards=new Vector3(Cos(a),0,Sin(a));
                var side=outwards.Cross(Y);
                var tip=heart+outwards*(55+10*(k%2))+Y*15;
                var bend=heart+outwards*41+Y*10;
                var tint=k%2==1 ? new Color("f6a120") : new Color("ffc72a");
                Quad(heart,bend-side*13,tip,bend+side*13,tint);
            }
            Orb(heart+Y*10,new(22,12,22),new("a74519"));
            for(int i=0;i<9;i++){
                float a=i*Mathf.Tau/9;
                Orb(heart+new Vector3(16*Cos(a),19,16*Sin(a)),new(4,4,4),Honey);
            }
        }
    }
}
