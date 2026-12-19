using System;
using System.Collections.Generic;
using Godot;

/// <summary>Local X runs along the snap line. Each span is a single shared mesh.</summary>
public static class Timber
{
    private static readonly Dictionary<(float, bool, bool), ArrayMesh> Spans = new();
    private static readonly Dictionary<Color, StandardMaterial3D> Ghosts = new();

    public static Node3D Make(float width, bool gate, bool open, Color? preview = null)
    {
        var key = (width, gate, gate && open);
        if (!Spans.TryGetValue(key, out var mesh))
        {
            var builder = new Builder();
            if (gate) builder.Gate(width, open);
            else builder.Stockade(width);
            Spans[key] = mesh = builder.Finish();
        }
        return Instance(mesh,gate ? "Gate" : "Palisade",preview);
    }

    private static ArrayMesh hut;
    public static Node3D Shelter(Color? preview=null)
    {
        if(hut==null){
            var builder=new Builder();
            builder.GabledShelter();
            hut=builder.Finish();
        }
        return Instance(hut,"GabledShelter",preview);
    }

    internal static Node3D Instance(ArrayMesh mesh,string name,Color? preview)
    {
        var model = new MeshInstance3D { Mesh = mesh, Name = name };
        if (preview is Color tint)
        {
            if (!Ghosts.TryGetValue(tint, out var material))
            {
                material = new StandardMaterial3D
                {
                    AlbedoColor = new Color(tint, MathF.Min(.55f, tint.A)),
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    EmissionEnabled = true,
                    Emission = new Color(tint, 1),
                    EmissionEnergyMultiplier = .52f,
                    Roughness = 1,
                };
                // Most users alternate between two tints. Bound this for animated previews.
                if (Ghosts.Count == 8) Ghosts.Clear();
                Ghosts[tint] = material;
            }
            model.MaterialOverride = material;
            model.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }
        return model;
    }

    internal sealed class Builder
    {
        private readonly List<Vector3> _points = new();
        private readonly List<Vector3> _normals = new();
        private readonly List<Color> _colors = new();
        private readonly List<int> _indices = new();

        private static readonly Color[] Cedar =
        {
            new("7b5c44"), new("866c51"), new("745540"), new("997b59"),
            new("875f42"), new("70513d"), new("806047"), new("69523c")
        };
        private static readonly Color Sapwood = new("ab8863"), Rail = new("70432f");
        private static readonly Color Leather = new("4b342b"), Iron = new("38454a");
        private static readonly Color Teal = new("375955"), Flax = new("af9a70");
        private static readonly Color Saffron = new("b18243"), Brass = new("af8855");
        private static readonly int[] Sides = { -1, 1 };

        // Make one mipmapped strip atlas, shared by every piece. Strip zero stays
        // white for untextured fittings. The other strips carry long fibres that
        // bend and bunch up around the cut ends of small branches.
        internal const int Strips=9;
        static Texture2D _wood;
        readonly List<Vector2> _uv = new();
        int variety;

        internal static Texture2D WoodAtlas()
        {
            if (_wood != null) return _wood;
            const int band=80, height=704, width=Strips*band;
            var pixels=new byte[width*height*3];
            Array.Fill(pixels,(byte)255);
            var random=new Random(417);
            static byte Gray(float tone) => (byte)Math.Clamp(tone*255f,0,255);
            for(int s=1; s<Strips; s++)
            {
                float knotX=.28f+.44f*random.NextSingle(), knotY=.26f+.57f*random.NextSingle();
                float ringScale=1.12f+.64f*random.NextSingle();
                for(int y=0; y<height; y++)
                {
                    float v=(float)y/height;
                    float wave=.018f*MathF.Sin(v*12+s)+.006f*MathF.Sin(v*36+3*s);
                    float dy=(v-knotY)*4.35f;
                    for(int x=0; x<band; x++)
                    {
                        float u=(x+.5f)/band, dx=u-knotX+wave+.19f*dy;
                        float r=MathF.Sqrt(dx*dx+dy*dy)*ringScale;
                        r*=1f+.036f*MathF.Sin(dy*46+dx*14);
                        float warp=dx*.67f*MathF.Exp(-13*r*r);
                        float line=u+wave+.013f*MathF.Sin(9*u+16*v+s)+warp;
                        float phase=5.7f*line+.24f*MathF.Sin(line*15+v*7)+s;
                        float ridge=MathF.Sin(phase*Mathf.Tau);
                        float tone=.929f+.045f*ridge+.041f*MathF.Sin(line*82+v*3)
                                      +.022f*MathF.Sin(phase*35)+.042f*(random.NextSingle()-.5f);
                        tone-=.095f*MathF.Max(0,-ridge-.73f)*3f;
                        if(r<.285f && (s==1 || s==3 || s==6))
                        {
                            float knot=r<.085f?.46f+r*3.4f:.81f+.135f*MathF.Sin(100*r);
                            tone=Mathf.Lerp(knot,tone,Mathf.SmoothStep(.135f,.285f,r));
                        }
                        // Narrow dark trough under each rounded board seam.
                        tone-=.19f*MathF.Max(0,1-MathF.Min(u,1-u)*10);
                        int p=3*(y*width+s*band+x);
                        pixels[p]=Gray(tone+.01f);
                        pixels[p+1]=Gray(tone);
                        pixels[p+2]=Gray(tone-.018f);
                    }
                }
            }
            using var texture=Image.CreateFromData(width,height,false,Image.Format.Rgb8,pixels);
            texture.GenerateMipmaps();
            _wood=ImageTexture.CreateFromImage(texture);
            return _wood;
        }

        // Each corner is turned through three cuts. Blend the normals along
        // the rounds but keep the plane of each broad hand-hewn face.
        static Vector3[] Hewn(Vector3 c,Vector3 u,Vector3 v,float radius)
        {
            var points = new Vector3[16];
            for (int i=0;i<points.Length;i++)
            {
                float angle=(i/4)*Mathf.Pi*.5f+i%4*Mathf.Pi/6;
                float x=(i/4==0 || i/4==3 ? 1f:-1f)*(1-radius)+MathF.Cos(angle)*radius;
                float z=(i/4<2 ? 1f:-1f)*(1-radius)+MathF.Sin(angle)*radius;
                points[i]=c+u*x+v*z;
            }
            return points;
        }

        void HewnSides(Vector3[] a, Vector3[] b, Vector3 start,Vector3 end, Color paint, bool round=true)
        {
            // Leave knots out of the freshly chopped tips.
            int strip=round ? 1+variety++%(Strips-1) : Strips-1;
            Vector3 axis=(end-start).Normalized();
            var u=new Vector3(axis.Y,-axis.X,0);
            float radius=MathF.Abs((a[0]-start).Dot(u));
            float depth=MathF.Abs(a[3].Z-start.Z);
            float length=start.DistanceTo(end);
            bool upright=MathF.Abs(axis.Y)>.99f;
            float firstV=length>1.5f?.008f:.04f;
            float lastV=length>1.5f?.992f:length>.4f?.71f:.19f;
            var normals=new Vector3[a.Length];
            for(int i=0;i<a.Length;i++)
            {
                int j=(i+1)%a.Length;
                Vector3 n=(a[j]-a[i]).Cross(b[i]-a[i]).Normalized();
                normals[i]=n.Dot(a[i]-start)>0?n:-n;
            }
            for(int i=0;i<a.Length;i++)
            {
                int j=(i+1)%a.Length;
                Vector3 n=normals[i];
                bool side=MathF.Abs(n.Z)<.65f;
                int first=_points.Count;
                Face(n,paint.Lightened(.072f),a[i],a[j],b[j],b[i]);
                for(int k=0;k<4;k++)
                {
                    int ix=first+k;
                    var point=_points[ix];
                    var local=point-(k<2?start:end);
                    float across=side?local.Z/depth:local.Dot(u)/radius;
                    float t=.5f+.46f*across;
                    _uv[ix]=new((strip+t)/Strips,k<2?firstV:lastV);
                    if (round)
                    {
                        Vector3 other=normals[(k==0 || k==3)?(i+a.Length-1)%a.Length:j];
                        _normals[ix]=(n*.58f+other*.42f).Normalized();
                    }
                    if(upright && point.Y<.05f)_colors[ix]=_colors[ix].Darkened(.19f);
                }
            }
        }

        public ArrayMesh Finish()
        {
            using var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = _points.ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
            arrays[(int)Mesh.ArrayType.Color] = _colors.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV] = _uv.ToArray();
            arrays[(int)Mesh.ArrayType.Index] = _indices.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            mesh.SurfaceSetMaterial(0, new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true,
                AlbedoTexture=WoodAtlas(),
                Roughness = .86f, MetallicSpecular = .22f
            });
            return mesh;
        }

        // Accept either input winding and emit clockwise triangles as viewed from outside.
        private void Face(Vector3 outward, Color paint, params Vector3[] ring)
        {
            var n = (ring[1] - ring[0]).Cross(ring[2] - ring[0]).Normalized();
            bool reverse = n.Dot(outward) > 0;
            if (!reverse) n = -n;
            int first = _points.Count;
            foreach (var p in ring)
            {
                _points.Add(p);
                _uv.Add(new Vector2(.5f/Strips,.5f));
                _normals.Add(n);
                _colors.Add(paint);
            }
            for (int i = 2; i < ring.Length; i++)
            {
                _indices.Add(first);
                _indices.Add(first + (reverse ? i : i - 1));
                _indices.Add(first + (reverse ? i - 1 : i));
            }
        }

        // An octagonal section with broad faces to catch the light on hand-hewn edges.
        private static Vector3[] Ring(Vector3 c, Vector3 u, Vector3 v, float bevel) =>
            new[] { c-u+v*(1-bevel), c-u*(1-bevel)+v, c+u*(1-bevel)+v, c+u+v*(1-bevel),
                    c+u-v*(1-bevel), c+u*(1-bevel)-v, c-u*(1-bevel)-v, c-u-v*(1-bevel) };

        private void SidesOf(Vector3[] a, Vector3[] b, Vector3 center, Color paint)
        {
            for (int i = 0; i < a.Length; i++)
            {
                int j = (i+1) % a.Length;
                var normalHint = (a[i]+a[j]+b[i]+b[j]) * .25f - center;
                Face(normalHint, (i & 1) == 0 ? paint.Lightened(.06f) : paint, a[i], a[j], b[j], b[i]);
            }
        }

        private void Beam(Vector3 start, Vector3 end, float width, float depth, Color paint, float bevel = .18f)
        {
            var axis = (end - start).Normalized();
            var u = new Vector3(axis.Y, -axis.X, 0) * (width * .5f);
            var v = Vector3.Back * (depth * .5f);
            if (paint==Rail || Array.IndexOf(Cedar,paint)>=0)
            {
                var near = Hewn(start,u,v,.38f);
                var far = Hewn(end,u,v,.38f);
                HewnSides(near,far,start,end,paint);
                Face(-axis,paint,near);
                Face(axis,paint.Lightened(.095f),far);
                return;
            }
            var a = Ring(start,u,v,bevel);
            var b = Ring(end,u,v,bevel);
            SidesOf(a,b,(start+end)*.5f,paint);
            Face(-axis,paint,a);
            Face(axis,paint,b);
        }

        private void Post(float x, float bottom, float top, float width, float depth, Color paint) =>
            Beam(new Vector3(x,bottom,0),new Vector3(x,top,0),width,depth,paint);

        // Raised forged studs, blackened around their seats.
        private void Fastener(float x, float y, float z, float radius, Color paint)
        {
            var c=new Vector3(x,y,z);
            var outward=Vector3.Back*MathF.Sign(z);
            var foot=Ring(c,Vector3.Right*radius,Vector3.Up*radius,.58f);
            var shoulder=Ring(c+outward*radius*.15f,Vector3.Right*radius*.82f,Vector3.Up*radius*.82f,.58f);
            var crown=Ring(c+outward*radius*.42f,Vector3.Right*radius*.53f,Vector3.Up*radius*.53f,.58f);
            SidesOf(foot,shoulder,c,paint.Darkened(.46f));
            SidesOf(shoulder,crown,c+outward*radius*.25f,paint);
            Face(outward,paint.Lightened(.09f),crown);
        }

        private void Pull(int leaf, int side)
        {
            float x=.076f*leaf;
            foreach (float y in new[]{1.088f,1.331f})
                Fastener(x,y,side*.148f,.014f,Brass);

            // A drop ring in front of the inset plate, hinged from the upper stud.
            var center=new Vector3(x,1.187f,.167f*side);
            const int segments=16;
            Vector3[] Section(int i)
            {
                float angle=i*Mathf.Tau/segments;
                var radial=new Vector3(MathF.Cos(angle),MathF.Sin(angle),0);
                var at=center+radial*new Vector3(.049f,.077f,0);
                return Ring(at,radial*.009f,Vector3.Back*.010f,.57f);
            }
            var previous=Section(0);
            for(int i=1;i<=segments;i++)
            {
                var current=Section(i);
                // Surface normals point away from the local wire centreline.
                var midpoint=(previous[0]+previous[4]+current[0]+current[4])*.25f;
                SidesOf(previous,current,midpoint,Brass);
                previous=current;
            }
            Fastener(x,1.261f,side*.148f,.036f,Brass);
            Beam(new(x,1.24f,side*.17f),new(x,1.281f,side*.17f),.025f,.02f,Brass,.40f);
        }

        private void Hinge(float outer, float height, int leaf, int side)
        {
            float x=leaf*outer;
            var c=new Vector3(x,height-.017f,side*.157f);
            Vector3 At(float dx,float dy) => c+new Vector3(leaf*dx,dy,0);
            Beam(At(-.281f,0),At(.069f,0),.066f,.014f,Iron);
            foreach (int s in Sides)
            {
                Beam(At(0,s*.059f),At(0,s*.004f),.048f,.048f,Iron.Lightened(.085f),.58f);
                Beam(At(0,s*.073f),At(0,s*.058f),.052f,.052f,Brass,.58f);
            }
            foreach (float dx in new[]{-.24f,-.086f,.053f})
                Fastener(x+leaf*dx,c.Y,side*.165f,.014f,Brass);
        }

        public void Stockade(float width)
        {
            int count = Math.Max(3, (int)MathF.Round(width/.245f));
            float spacing = width/count, half = width/2;
            var rand = new Random(63);
            for (int i = 0; i < count; i++)
            {
                float x = (i+.5f)*spacing - half;
                float depth = .084f + rand.NextSingle()*.009f;
                float y = 1.83f + rand.NextSingle()*.07f;
                if (i == 2) y = 1.9f;
                var c = new Vector3(x, 0, 0);
                var radius = Vector3.Right*(spacing*.5f-.001f);
                var front = Vector3.Back * depth;
                var baseRing = Hewn(c-Vector3.Up*.42f,radius,front,.54f);
                var topRing = Hewn(c+Vector3.Up*y,radius,front,.54f);
                var tip = c+new Vector3(rand.NextSingle()*.046f-.023f,y+.16f+rand.NextSingle()*.09f,0);
                if (i == 2) tip.Y = 2.15f;
                var cap = Hewn(tip,radius*.27f,front*.24f,.56f);
                Color paint = Cedar[i%Cedar.Length];
                HewnSides(baseRing,topRing,c-Vector3.Up*.42f,c+Vector3.Up*y,paint);
                HewnSides(topRing,cap,c+Vector3.Up*y,tip,Sapwood.Lerp(paint,.27f),false);
                Face(Vector3.Down, paint, baseRing);
                Face(Vector3.Up, Sapwood, cap);
            }
            foreach (int side in Sides)
            foreach (float h in new[]{.46f,1.51f})
            {
                float z = side*.113f;
                Beam(new(-half,h,z),new(half,h,z),.14f,.06f,Rail);
                foreach (int edge in Sides)
                {
                    float x = edge*(half-spacing*.53f);
                    foreach (int winding in Sides)
                    {
                        float front=side*(winding>0?.168f:.152f);
                        foreach(float dx in new[]{-.011f,.011f})
                        {
                            Beam(new(x-.058f+dx,h-.094f*winding,front),
                                new(x+.058f+dx,h+.094f*winding,front),
                                .019f,.018f,winding>0 ? Flax : Flax.Darkened(.21f),.58f);
                        }
                        foreach(int dx in Sides)
                        {
                            float yBind=h+.088f*winding;
                            Beam(new(x+.058f*dx-.017f,yBind,side*.126f),
                                 new(x+.058f*dx+.017f,yBind,side*.126f),.026f,.069f,Flax,.37f);
                        }
                    }
                }
                Fastener(-spacing*.5f,h,side*.144f,.023f,Iron);
                Fastener(spacing*.5f,h,side*.144f,.023f,Iron);
            }
        }

        private void Pennant(float x, int side)
        {
            // A sun-colored hanging swallowtail with a turquoise lozenge.
            Vector3 front = Vector3.Back*side;
            Vector3 At(float dx, float y, float depth) => new(x+dx,y,depth*side);
            Face(front,Saffron,At(-.106f,3.19f,.144f),At(.106f,3.19f,.144f),
                At(.106f,2.71f,.156f),At(-.106f,2.71f,.156f));
            Face(front,Saffron,At(-.106f,2.71f,.156f),At(0,2.71f,.156f),At(-.106f,2.5f,.161f));
            Face(front,Saffron,At(.106f,2.71f,.156f),At(0,2.71f,.156f),At(.106f,2.5f,.161f));
            Face(front,Teal,At(-.082f,2.94f,.157f),At(0,3.09f,.157f),
                At(.082f,2.94f,.157f),At(0,2.79f,.157f));
            Face(front,Flax,At(-.039f,2.94f,.159f),At(0,3.016f,.159f),
                At(.039f,2.94f,.159f),At(0,2.864f,.159f));
        }

        private void Gatepost(float x)
        {
            Post(x,-.42f,3.45f,.25f,.25f,Rail);
            Post(x,-.42f,.28f,.264f,.27f,Leather);
            Post(x,.25f,.32f,.27f,.285f,Iron);
            Post(x,3.15f,3.38f,.27f,.309f,Teal);
            Post(x,3.35f,3.39f,.27f,.314f,Brass);
            foreach (var y in new[]{.49f,2.19f})
            {
                Post(x,y-.12f,y+.12f,.266f,.27f,Leather);
                for(int i = -1; i <= 1; i++)
                    Post(x,y+i*.042f-.017f,y+i*.042f+.017f,.27f,.29f,
                        i == 0 ? Flax : Flax.Darkened(.11f));
            }
            foreach (int side in Sides)
            {
                Pennant(x,side);
                Fastener(x,3.25f,side*.156f,.038f,Brass);
                Fastener(x,.14f,side*.136f,.035f,Iron);
            }
        }

        // Transform a finished section in-place, including its normals. The
        // roof, walls, fittings and frame all share a single draw surface.
        private void TurnSection(int first,float yaw,Vector3 shift)
        {
            var basis=new Basis(Vector3.Up,yaw);
            for(int i=first;i<_points.Count;i++){
                _points[i]=basis*_points[i]+shift;
                _normals[i]=basis*_normals[i];
            }
        }

        public void GabledShelter()
        {
            const float edge=1.8f, ridge=3.865f;
            // Tight horizontal weatherboards, open ventilation under the eaves.
            foreach(int face in new[]{-1,0,1}){
                int start=_points.Count;
                for(int i=0;i<12;i++){
                    float h=-.3f+.24f*i;
                    Beam(new(-edge,h,0),new(edge,h,0),.244f,.118f,Cedar[(i*5+face+1)%8]);
                }
                Post(0,-.43f,2.77f,.16f,.21f,Rail);
                foreach(int s in Sides){
                    Beam(new(0,1.28f,s*.082f),new(1.78f*s,.25f,s*.082f),.105f,.068f,Rail);
                    Beam(new(-edge,.18f,s*.082f),new(edge,.18f,s*.082f),.16f,.08f,Leather);
                    Beam(new(-edge,2.36f,s*.082f),new(edge,2.36f,s*.082f),.12f,.08f,Teal);
                }
                TurnSection(start,face*Mathf.Pi*.5f,face==0?new(0,0,-edge):new(-face*edge,0,0));
            }
            foreach(int f in Sides){
                int start=_points.Count;
                foreach(int s in Sides){
                    float x=edge*s;
                    Post(x,-.43f,2.78f,.248f,.248f,Rail);
                    Post(x,-.43f,.31f,.264f,.26f,Leather);
                    foreach(float y in new[]{.32f,2.16f,2.52f}){
                        Post(x,y-.082f,y+.082f,.255f,.258f,Teal);
                        Post(x,y-.023f,y+.023f,.263f,.264f,Flax);
                        Fastener(x,y,.134f,.032f,Brass);
                    }
                    Beam(new(x,2.08f,0),new(1.24f*s,2.66f,0),.124f,.138f,Rail);
                    Beam(new(0,3.735f,0),new(s*2.09f,2.56f,0),.163f,.182f,Rail);
                    Beam(new(0,3.735f,.103f),new(s*2.09f,2.56f,.103f),.045f,.029f,Flax);
                    Beam(new(.73f*s,2.68f,0),new(0,3.37f,0),.097f,.128f,Rail);
                }
                Beam(new(-2.02f,2.649f,0),new(2.02f,2.649f,0),.176f,.23f,Rail);
                Post(0,2.58f,3.742f,.168f,.182f,Cedar[0]);
                if(f==1){
                    Beam(new(-.735f,3.18f,.098f),new(.735f,3.18f,.098f),.069f,.083f,Rail);
                    Pennant(.50f,1);
                    foreach(float x in new[]{.42f,.58f})Fastener(x,3.18f,.145f,.014f,Brass);
                }
                TurnSection(start,f==1?0:Mathf.Pi,new(0,0,edge*f));
            }
            // Unequal hand-split roof shakes. Each upper course overlaps the
            // next one so the irregular lower edges cast a narrow shadow.
            var random=new Random(710);
            foreach(int side in Sides){
                for(int tier=0;tier<4;tier++){
                    float top=.534f*tier;
                    int strips=tier%2==0?16:17;
                    float pitch=4.28f/strips;
                    for(int i=0;i<strips;i++){
                        float z=-2.14f+(i+.5f)*pitch;
                        float end=top+.61f+.052f*random.NextSingle();
                        float y=ridge+.059f*(3-tier);
                        Beam(new(side*top,y-top*.56f,z),new(side*end,y-end*.56f,z),
                            .082f,pitch+.002f,Cedar[random.Next(8)]);
                    }
                }
            }
            int frame=_points.Count;
            Beam(new(-2.2f,ridge+.162f,0),new(2.2f,ridge+.162f,0),.14f,.22f,Rail);
            foreach(int s in Sides){
                Beam(new(-2.105f,2.72f,s*edge),new(2.105f,2.72f,s*edge),.162f,.21f,Rail);
                Beam(new(-2.105f,2.603f,s*edge),new(2.105f,2.603f,s*edge),.072f,.23f,Teal);
            }
            TurnSection(frame,Mathf.Pi*.5f,Vector3.Zero);
        }

        public void Gate(float width, bool open)
        {
            foreach (int leaf in Sides)
            {
                Gatepost(leaf*(width*.5f-.135f));
                if (open) continue;
                float outer = width*.5f-.276f, inner = .014f;
                int count = Math.Max(2,(int)MathF.Ceiling((outer-inner)/.215f));
                float spacing = (outer-inner)/count;
                for(int i=0; i<count; i++)
                {
                    float x = leaf*(inner+spacing*(i+.5f));
                    float h = 2.18f+.204f*i/(count-1);
                    var wood = Cedar[(i*3+1)%Cedar.Length];
                    Post(x,-.42f,h,spacing-.003f,.133f,wood);
                }
                foreach (int side in Sides)
                {
                    float a = leaf*inner, b = leaf*outer;
                    float z = side*.089f;
                    Beam(new(b-.065f*leaf,.46f,z),new(a+.065f*leaf,1.99f,z),.14f,.064f,Rail);
                    foreach (var h in new[]{.37f,2.055f})
                    {
                        Beam(new(a,h,side*.107f),new(b,h,side*.107f),.168f,.087f,Rail);
                        Beam(new(a,h+.042f,side*.153f),new(b,h+.042f,side*.153f),
                            .035f,.017f,Flax,.42f);
                        Hinge(outer,h,leaf,side);
                        Fastener(leaf*.065f,h-.018f,side*.152f,.029f,Brass);
                        if(outer>.9f)Fastener(leaf*outer*.48f,h-.018f,side*.152f,.029f,Brass);
                    }
                    Beam(new(.076f*leaf,.46f,z), new(.076f*leaf,1.968f,z),.108f,.095f,Teal);
                    Beam(new(.076f*leaf,1.06f,side*.14f),
                        new(.076f*leaf,1.36f,side*.14f),.096f,.014f,Iron);
                    Pull(leaf,side);
                }
            }
        }
    }
}
