using Godot;
using System.Collections.Generic;
using static System.MathF;

// Scene-lit viewmodel. Coordinates below are millimetres around the grip.
// The grip and item share a surface and cast no shadows onto the world.
public partial class HandGear : Node3D {
    static readonly Dictionary<string, ArrayMesh> shapes=new();
    MeshInstance3D tool,sleeve;
    internal static readonly Vector3 GripWrist=new(.074f,-.017f,.018f);
    string shown;
    float time,focus,lift,pace,phase;

    // Both camera views crest at 28% and contact the trunk halfway through.
    internal static (float wind,float strike) ChopWeights(float phase){
        float cut=Mathf.SmoothStep(.28f,.5f,phase);
        return (Mathf.SmoothStep(0,.28f,phase)*(1-cut),cut*(1-Mathf.SmoothStep(.54f,1,phase)));
    }
    // Draw back, drive the point to full reach at 240 ms, then recover.
    internal static (float draw,float thrust) JabWeights(float phase){
        float extend=Mathf.SmoothStep(.18f,.40f,phase);
        return (Mathf.SmoothStep(0,.18f,phase)*(1-extend),
            extend*(1-Mathf.SmoothStep(.46f,1,phase)));
    }
    internal static ArrayMesh SpearMesh(){
        if(!shapes.TryGetValue("worldSpear",out var mesh))
            shapes["worldSpear"]=mesh=new Carver().Build("spear",false,false);
        return mesh;
    }
    internal static ArrayMesh AxeMesh(){
        if(!shapes.TryGetValue("worldAxe",out var mesh))
            shapes["worldAxe"]=mesh=new Carver().Build("axe",false,false);
        return mesh;
    }

    public override void _Ready(){
        AddChild(tool=new MeshInstance3D{
            Name="InHand", Layers=3, Visible=false,
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off
        });
        if(!shapes.TryGetValue("sleeve",out var mesh))
            shapes["sleeve"]=mesh=new Carver().Build("sleeve",false,false);
        AddChild(sleeve=new MeshInstance3D{
            Name="AxeSleeve",Mesh=mesh,Layers=3,Visible=false,
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off
        });
        // Compress camera-space depth to keep the tip inside the player's
        // collision radius without changing its apparent dimensions.
        Scale=Vector3.One*.42f;
    }
    public void Present(string item,bool aiming,float kick,float speed,float dt,bool loaded){
        if(tool==null)return;
        sleeve.Visible=item is "axe" or "spear";
        bool pipe=item=="pipe";
        if(item is not ("pipe" or "axe" or "spear" or "bloom" or "hammer" or "hoe")){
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
        }else if(item is "hammer" or "hoe"){
            // Keep the head to the right of the placement preview. The hoe
            // reaches down and draws back, the mallet turns into the strike.
            bool hoe=item=="hoe";
            float stroke=kick*kick*(3-2*kick);
            tool.Position=new Vector3(.306f,-.211f,-.478f)+sway+
                (hoe ? new Vector3(-.123f,-.032f,-.106f) : new Vector3(-.122f,-.005f,-.092f))*stroke;
            tool.Rotation=new Vector3((hoe?1.03f:1.19f)-.37f*low-(hoe?.67f:.91f)*stroke,
                .32f+.06f*stroke,(hoe?.05f:.34f)+(hoe?.37f:.24f)*stroke+.04f*drift*Cos(phase));
        }else if(item=="axe"){
            var (wind,strike)=ChopWeights(kick);
            // Sweep across the view, turning the cutting edge into the trunk.
            float sweep=.12f-.54f*wind+.46f*strike;
            var plane=new Basis(Vector3.Back,sweep);
            tool.Position=sway+new Vector3(.26f,-.35f,-.47f)+
                plane*new Vector3(0,.16f+.14f*wind,0)+new Vector3(0,.08f*strike,-.02f*wind-.055f*strike);
            tool.Basis=plane*new Basis(Vector3.Right,1.31f-.3f*low+.40f*wind-.24f*strike)*
                new Basis(Vector3.Back,.12f+.43f*strike);

        }else if(item=="spear"){
            var (draw,thrust)=JabWeights(kick);
            tool.Position=new Vector3(.253f,-.194f,-.49f)+sway*(1-thrust)+
                new Vector3(.051f,.012f,.104f)*draw+new Vector3(-.15f,.103f,-.379f)*thrust;
            var point=new Vector3(.105f+.13f*draw,.355f-.10f*draw,-1.72f).Lerp(new(0,0,-2.25f),thrust);
            tool.Basis=Basis.LookingAt(point-tool.Position)*new Basis(Vector3.Back,-.39f+.20f*thrust);
        }
        if(sleeve.Visible){
            // Only the glove rotates with the haft. Keep the forearm running
            // from inside the glove through the lower right edge of the view.
            var wrist=tool.Transform*GripWrist;
            var forearm=new Vector3(.49f,-.51f,-.16f)-wrist;
            var frame=Basis.LookingAt(-forearm);
            frame.Z=forearm/.5f;
            sleeve.Transform=new Transform3D(frame,wrist);
        }
    }

    private sealed class Carver {
        readonly SurfaceTool surface=new();
        static readonly Vector3 X=Vector3.Right,Y=Vector3.Up,Z=Vector3.Back;
        static readonly Color Hide=new("5e3628"), Hem=new("aa6541"), Palm=new("885032"),
            Reed=new("cd8c4d"), Honey=new("e8b670"), Jade=new("326c63"), Cord=new("e7be78"),
            Flint=new("68828a"), Edge=new("c1d6ce");
        public ArrayMesh Build(string item,bool loaded,bool glove=true){
            surface.Begin(Mesh.PrimitiveType.Triangles);
            if(glove)Glove(item=="pipe",item is "hammer" or "hoe",item is "axe" or "spear");
            if(item=="sleeve")Sleeve(Vector3.Zero,Z*250,2);
            else if(item=="pipe")Pipe(loaded);
            else if(item=="bloom")Flower();
            else if(item is "hammer" or "hoe")WorkTool(item=="hoe");
            else Tool(item=="axe",glove);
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
        void Sleeve(Vector3 wrist,Vector3 elbow,float length){
            Rod(wrist,wrist.Lerp(elbow,length),37,Hide,37+17*length,16);
            void Strap(float t,float span,float r,Color c)=>Rod(wrist.Lerp(elbow,t),wrist.Lerp(elbow,t+span),r,c,r+17*span,16);
            Strap(.02f,.09f,42,Hem);Strap(.017f,.014f,43,Cord);
            Strap(.11f,.14f,41,Jade); Strap(.15f,.02f,42,new("79a594"));
            // Rolled leather edges stop the ends of the woven cuff fraying.
            Strap(.101f,.014f,43,Hide);
            Strap(.134f,.004f,42,Cord);Strap(.191f,.005f,43,Cord);
            Strap(.238f,.011f,43,Hem);
            Strap(.262f,.02f,44,Cord);Strap(.34f,.09f,46,Hem);Strap(.43f,.018f,47,Cord);
        }
        void Glove(bool pipe,bool longSleeve,bool separateSleeve){
            var wrist=GripWrist*1000;
            if(!separateSleeve)Sleeve(wrist,pipe ? new(258,-146,150) : new(219,87,198),longSleeve?2.4f:1);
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
        void Tool(bool axe,bool firstPerson){
            float top=axe?-277:-1170;
            Segment(top,axe?156:firstPerson?310:465,16,Reed,18,true);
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
                // Split ash shaft, knapped flint point and fiber lashings.
                Blade(new Vector2[]{new(0,-1380),new(38,-1292),new(56,-1210),new(34,-1166),
                    new(13,-1148),new(-14,-1148),new(-34,-1168),new(-55,-1212),new(-35,-1299)},
                    new(0,-1220),18,1.05f);
                Segment(-1174,-1092,20,Jade);
                Binding(-1155,22,36);Binding(-1094,20,17);
                for(int k=0;k<4;k++){
                    float z=-1140+k*11;
                    Rod(new(-18,12,z),new(18,12,z+16),3,Honey);
                    Rod(new(-18,-12,z),new(18,-12,z+16),3,Honey);
                }
                if(!firstPerson)Binding(441,19,28);
            }
        }
        void WorkTool(bool hoe){
            float head=hoe?-362:-254;
            Segment(head-46,hoe?310:153,20,new("bc7136"),16,true);
            Segment(head-51,head-45,16,Honey,20);
            // Grain in the exposed ash, a leather grip and a green neck wrap.
            for(int i=0;i<6;i++){
                float a=i*.45f+.28f;
                Vector3 Grain(float z)=>Z*z+(X*Cos(a)+Y*Sin(a))*
                    (20-4*(z-head+46)/((hoe?310:153)-head+46));
                Rod(Grain(head+88+i%3*15),Grain(-90-i%2*24),1.1f,i%2==0?Hide:Honey,.35f,5);
            }
            Segment(-75,101,20,Hide);
            for(int i=0;i<16;i++)Segment(-70+i*10,-61+i*10,20.4f,Hem);
            Binding(-82,21,16);
            Binding(100,21,20);
            if(hoe)HoeBlade(head);
            else HammerHead(head);
            Binding(head+(hoe?49:65),22.3f,26);
        }
        void HammerHead(float head){
            // A waisted stone with two broad working faces. Each bevel has
            // its own facets, including the little chips on the striking ends.
            Vector2[] oct={new(1,-.69f),new(1,.7f),new(.73f,1),new(-.67f,1),
                new(-1,.65f),new(-1,-.66f),new(-.62f,-1),new(.65f,-1)};
            Vector3 P(int i,float x,float r)=>new(x,oct[i].X*r,head+oct[i].Y*r*1.08f);
            void Band(float a,float b,float r,float s,Color tone,bool stone){
                for(int i=0;i<8;i++){
                    int j=(i+1)%8;
                    var u=P(i,a,r);var v=P(i,b,s);var w=P(j,b,s);var t=P(j,a,r);
                    if(stone){
                        var pit=u.Lerp(w,.35f+.12f*(i%3))-new Vector3(0,oct[i].X,oct[i].Y)*1.7f;
                        Tri(u,v,pit,tone);Tri(v,w,pit,tone.Lerp(Edge,.18f));
                        Tri(w,t,pit,tone.Lerp(new("263b48"),.27f));Tri(t,u,pit,tone.Lerp(Flint,.34f));
                    }else Quad(u,v,w,t,tone);
                }
            }
            Color rock=new("586979");
            Band(-103,-93,33,43,Edge,true);
            Band(-93,-64,43,46,Flint,true);
            Band(-64,-22,46,39,rock,true);
            Band(-22,22,39,39,rock,false);
            Band(22,57,39,45,rock,true);
            Band(57,83,45,43,Flint,true);
            Band(83,94,43,34,Edge,true);
            for(int i=0;i<8;i++){
                int j=(i+1)%8;
                Tri(P(i,-103,33),P(j,-103,33),new(-105,0,head),Flint.Lerp(Edge,.2f*(i%3)));
                Tri(P(j,94,34),P(i,94,34),new(96,0,head),Flint.Lerp(Edge,.2f*(i%3)));
            }
            Band(-29,29,42,42,Hide,false);
            for(int i=-2;i<=2;i++)Band(i*10-4,i*10+4,43,43,i%2==0?Hem:Palm,false);
            // Two bundles run over the stone to the collar on the haft.
            for(int side=-1;side<=1;side+=2)
            for(int t=-1;t<=1;t++){
                float y=side==1?51:45;
                var a=new Vector3(-side*28+t*8,y,head-31);
                var b=new Vector3(side*28+t*8,y,head+31);
                var c=new Vector3(side*10+t*5,10,head+57);
                var d=new Vector3(-side*13+t*6,11,head-48);
                var tone=side==1?(t==0?Honey:Cord):(t==0?Palm:Hem);
                Rod(d,a,4.25f,tone);Rod(a,b,4.25f,tone);Rod(b,c,4.25f,tone);
            }
        }
        void HoeBlade(float head){
            // The adze-like blade flares as it leaves the crooked wooden
            // socket. Its cutting edge is transverse to the shaft.
            var origin=Z*head;
            var along=new Vector3(-.6f,-.735f,.315f).Normalized();
            var across=new Vector3(-along.Y,along.X,0).Normalized();
            var normal=along.Cross(across);
            Vector3 P(float reach,float offset,float height=0)=>origin+along*reach+across*offset+normal*height;
            Rod(P(-24,0),P(70,0),28,Palm,21,12,true);
            Rod(P(-27,0),P(-24,0),24,Honey,28);
            Vector2[] rim={new(41,-22),new(78,-35),new(109,-61),new(147,-78),
                new(165,-75),new(171,-52),new(173,-31),new(171,-23),new(178,4),
                new(176,37),new(172,60),new(166,76),new(147,78),new(110,62),new(78,35),new(41,22)};
            for(int side=-1;side<=1;side+=2){
                var crown=P(99,0,side*19);
                Vector3 Point(int i,bool bevel){
                    var c=rim[i];
                    if(bevel)c=c.Lerp(new(105,0),.14f+.07f*(i%3));
                    return P(c.X,c.Y,bevel?side*(9+i%3):0);
                }
                for(int i=0;i<rim.Length;i++){
                    int j=(i+1)%rim.Length;
                    var a=Point(i,false);var b=Point(j,false);
                    var p=Point(i,true);var q=Point(j,true);
                    var edge=i>=4&&i<=10?new Color("e5ebd4"):Flint;
                    void Face(Vector3 u,Vector3 v,Vector3 w,Color c){
                        if(side==1)Tri(u,v,w,c);else Tri(u,w,v,c);
                    }
                    Face(a,b,p,edge.Lerp(Edge,.25f*(i%3)));
                    Face(p,b,q,Edge.Lerp(Flint,.22f*(i%4)));
                    Face(p,q,crown,Flint.Lerp(Edge,.16f*(i%4)));
                }
            }
            Binding(head-34,22,13);
            for(int i=0;i<5;i++){
                float d=31+i*6;
                Rod(P(d,0),P(d+5,0),25,i%2==0?Honey:Hem,25);
            }
            for(int side=-1;side<=1;side+=2)
            for(int k=-1;k<=1;k++){
                float d=side*22+k*6;
                Rod(P(-15,d,-24),P(-25,-d,25),4.5f,side<0?Cord:Hem);
            }
        }
        void Blade(Vector2[] edge,Vector2 center,float thick,float roll=0){
            var orientation=new Basis(Z,roll);
            Vector3 V(Vector2 p,float d)=>orientation*new Vector3(p.X,d,p.Y);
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
