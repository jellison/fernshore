using Godot;
using System;
using static System.MathF;

// The ground of one distant square: how high it lies, how it bends into the coarser
// square around it, and what Heath.gdshaderinc needs to know to paint it like the
// detailed tiles.
public partial class Coast
{
    // Written by the main thread and read by those who draw the distance. A square that is
    // drawn while its ground changes is drawn once more.
    private readonly System.Collections.Concurrent.ConcurrentDictionary<long,float> _reshaped=new();

    // How firmly grass holds on a slope. Above a half it grows there. See Survey.GrowTurf.
    private float Hold(int x,int z)=>1.1f*Noise(x*.03f+31,z*.03f-17)+.14f*Noise(x*.13f-9,z*.13f+23)-.08f;
    private static float TurfOn(float hold,float steep)=>Math.Clamp(.5f+hold-.6f*Max(0,steep-1),0,1);

    internal sealed partial class FarLand
    {
        internal sealed record Ground
        {
            public float[] Heights;
            public Vector2[] Slopes;
            // The coarser square it bends into, and whether it has its ramps.
            public float[] Above;
            public bool Exact;
            public int Version;
            // Null if nothing but deep water is there.
            public ArrayMesh Mesh;
            public bool Sea=>Mesh==null;
        }
        // What a mesh is made from. The engine copies it, so every thread fills its own again
        // and again and leaves nothing to clean up.
        sealed class Sheet
        {
            [ThreadStatic] static Sheet _finest,_other;
            internal static Sheet For(int cells)=>cells==Most?_finest??=new(cells):_other??=new(cells);
            internal readonly int Cells,Row,Wide;
            internal readonly float[] Fine,Net,Bend;
            internal readonly Vector3[] Points,Normals;
            internal readonly Color[] Colors;
            internal readonly Vector2[] Turf,Rough;
            internal readonly int[] Corners;
            Sheet(int cells)
            {
                Cells=cells;Row=cells+1;Wide=cells*2+2*Margin+1;
                int all=Row*Row;
                Fine=new float[Wide*Wide];Net=new float[all];Bend=new float[3*all];
                Points=new Vector3[all];Normals=new Vector3[all];Colors=new Color[all];
                Turf=new Vector2[all];Rough=new Vector2[all];Corners=new int[6*cells*cells];
            }
        }

        // There are twice as many samples as corners, and a margin for slopes.
        const int Margin=4;
        // Below this the sea has one color.
        const float Deep=-6.9f;

        // A pure function of the seed and the hoe, safe on any thread.
        Ground Dig(Key key,Ground above,Ground old,bool exact,int version)
        {
            if(old!=null && old.Exact==exact && old.Version==version)
            {
                // Only the coarser square has changed. It may not even have done so here.
                if(old.Sea || SameUnder(key,old.Above,above.Heights))return old with{Above=above.Heights};
            }
            var corner=key.Corner;
            int half=key.Step/2;
            var sheet=Sheet.For(key.Cells);
            var (fine,wide,row)=(sheet.Fine,sheet.Wide,sheet.Row);
            bool sea=true;
            for(int j=0,n=0;j<wide;j++)
            for(int i=0;i<wide;i++,n++)
            {
                int x=corner.X+(i-Margin)*half,z=corner.Y+(j-Margin)*half;
                if(!_land._reshaped.TryGetValue(SampleKey(x,z),out fine[n]))
                    fine[n]=exact?_land.NaturalVertex(x,z):_land.DistantHeight(x,z);
                sea&=fine[n]<Deep;
            }
            var made=new Ground{Heights=new float[row*row],Slopes=new Vector2[row*row],Above=above?.Heights,Exact=exact,Version=version};
            for(int j=0,n=0;j<row;j++)
            for(int i=0;i<row;i++,n++)
            {
                int m=(j*2+Margin)*wide+i*2+Margin;
                made.Heights[n]=key.Level==0?Light(fine,m,wide):Even(fine,m,wide);
                made.Slopes[n]=Slope(fine,m,wide,half);
            }
            if(sea)return made;
            Paint(key,made,sheet);
            BendInto(key,made,above,sheet.Bend);
            Split(made.Heights,key.Cells,sheet.Corners);
            made.Mesh=MeshOf(sheet.Points,sheet.Normals,sheet.Colors,sheet.Turf,sheet.Rough,sheet.Bend,sheet.Corners);
            return made;
        }

        // The mean of the ground around a corner. A rim that runs across the lattice would
        // jump from one corner to the next and have teeth.
        static float Even(float[] fine,int m,int wide)
        {
            float sum=0;
            for(int t=-2;t<=2;t++)
            {
                int row=m+t*wide;
                sum+=Weight[t+2]*(6*fine[row]+4*(fine[row-1]+fine[row+1])+fine[row-2]+fine[row+2]);
            }
            return sum/256;
        }
        static readonly float[] Weight={1,4,6,4,1};
        // Close by, the shape has to be nearer the real one.
        static float Light(float[] fine,int m,int wide)=>.25f*fine[m]+.125f*(fine[m-1]+fine[m+1]+fine[m-wide]+fine[m+wide])
            +.0625f*(fine[m-wide-1]+fine[m-wide+1]+fine[m+wide-1]+fine[m+wide+1]);
        static Vector2 Slope(float[] fine,int m,int across,int half)
        {
            var slope=new Vector2(fine[m+1]-fine[m-1],fine[m+across]-fine[m-across])/(2*half);
            if(slope.LengthSquared()<=.3f)return slope;
            // A wall that runs across the lattice comes out as a staircase. Shade it by
            // the wall and not by its steps.
            Vector2 wide=default;
            for(int t=-2;t<=2;t++)
                wide+=new Vector2(fine[m+2+t*across]-fine[m-2+t*across],fine[m+2*across+t]-fine[m-2*across+t])/(20*half);
            float all=wide.Length(),share=Ease(.3f,.7f,all);
            slope=slope.Lerp(wide,share);
            // That flattens a low wall, which would turn to grass. As much rock shows as the
            // steepest spot next to it has. Farther out that would reach across a whole ledge.
            float steep=0;
            int near=half>4?0:1;
            for(int z=-near;z<=near;z++)
            for(int x=-near;x<=near;x++)
            {
                int n=m+z*across+x;
                steep=Max(steep,new Vector2(fine[n+1]-fine[n-1],fine[n+across]-fine[n-across]).Length()/(2*half));
            }
            if(half>2)steep+=.5f*Ease(.5f,.8f,steep);
            float now=slope.Length();
            return steep>now && now>.01f?slope*(steep/now):slope;
        }

        static bool SameUnder(Key key,float[] a,float[] b)
        {
            if(a==b)return true;
            if(a==null || b==null)return false;
            int half=key.Cells/2,row=Cells+1,left=key.Corner.X/(2*key.Step)&(Cells-1),top=key.Corner.Y/(2*key.Step)&(Cells-1);
            for(int j=0;j<=half;j++)
            {
                int from=(top+j)*row+left;
                if(!a.AsSpan(from,half+1).SequenceEqual(b.AsSpan(from,half+1)))return false;
            }
            return true;
        }

        void Paint(Key key,Ground made,Sheet sheet)
        {
            int step=key.Step,half=step/2,cells=sheet.Cells,row=sheet.Row,across=sheet.Wide;
            var corner=key.Corner;
            var (fine,net,points,normals,colors,turf,rough)=(sheet.Fine,sheet.Net,sheet.Points,sheet.Normals,sheet.Colors,sheet.Turf,sheet.Rough);
            // Mountains and woods begin gently, so a net of 16 m is enough to blend between.
            int wide=Math.Max(1,BlendNet/step),nets=cells/wide+1;
            for(int n=0;n<nets*nets;n++)
                net[n]=_land.MountainCorner((corner.X+n%nets*wide*step)/BlendNet,(corner.Y+n/nets*wide*step)/BlendNet);
            for(int j=0,n=0;j<row;j++)
            for(int i=0;i<row;i++,n++)
            {
                int m=(j*2+Margin)*across+i*2+Margin,x=corner.X+i*step,z=corner.Y+j*step;
                float h=made.Heights[n],here=fine[m];
                var slope=made.Slopes[n];
                points[n]=new(i*step,h,j*step);
                normals[n]=new Vector3(-slope.X,1,-slope.Y).Normalized();
                int a=Math.Min(i/wide,nets-2),b=Math.Min(j/wide,nets-2),q=b*nets+a;
                float u=i/(float)wide-a,v=j/(float)wide-b;
                float mountain=Mix(Mix(net[q],net[q+1],u),Mix(net[q+nets],net[q+nets+1],u),v);
                colors[n]=_land.Pigment(x,z,here,normals[n],mountain);
                float mean=.25f*(fine[m-1]+fine[m+1]+fine[m-across]+fine[m+across]);
                colors[n].A=Math.Clamp(.5f+.22f*(here-mean)/half,0,1);
                float steep=slope.Length();
                // A wall is steeper than it looks between corners this far apart.
                turf[n]=new(TurfOn(_land.Hold(x,z),steep+2.2f*Max(0,steep-.8f)),mountain);
                rough[n]=new(key.Level==0?_land.Bare(x,z,mountain):.1f*mountain,_trees.Wooded(x,z,mountain,here,steep));
            }
        }

        // The same ground as the coarser square draws it.
        static void BendInto(Key key,Ground made,Ground above,float[] bend)
        {
            int row=key.Cells+1,over=Cells+1,left=key.Corner.X/key.Step&(2*Cells-1),top=key.Corner.Y/key.Step&(2*Cells-1);
            for(int j=0,n=0;j<row;j++)
            for(int i=0;i<row;i++,n++)
            {
                float h=made.Heights[n];
                var slope=made.Slopes[n];
                if(above!=null)
                {
                    int x=left+i,z=top+j,a=(z>>1)*over+(x>>1),b=((z+1)>>1)*over+((x+1)>>1);
                    // The middle of a cell lies on whichever diagonal splits it.
                    if((x&z&1)!=0 && Crossed(above.Heights[a],above.Heights[a+1],above.Heights[b-1],above.Heights[b])){a++;b--;}
                    h=.5f*(above.Heights[a]+above.Heights[b]);
                    slope=.5f*(above.Slopes[a]+above.Slopes[b]);
                }
                bend[3*n]=h;bend[3*n+1]=slope.X;bend[3*n+2]=slope.Y;
            }
        }

        // Every cell is split along its flatter diagonal, as in the detailed tiles.
        static void Split(float[] heights,int cells,int[] corners)
        {
            for(int j=0,n=0;j<cells;j++)
            for(int i=0;i<cells;i++,n+=6)
            {
                int a=j*(cells+1)+i,b=a+1,c=a+cells+1,d=c+1;
                bool crossed=Crossed(heights[a],heights[b],heights[c],heights[d]);
                corners[n]=a;corners[n+1]=b;corners[n+2]=crossed?c:d;
                corners[n+3]=crossed?b:a;corners[n+4]=d;corners[n+5]=c;
            }
        }

        void DrawGround(Node node,Ground ground)
        {
            var was=node.Ground?.Mesh;
            bool first=node.Drawn==null;
            node.Ground=ground;
            if(!first && ground.Mesh==was)return;
            // The finer ones are not needed.
            if(ground.Sea)_stale=true;
            if(first)
            {
                if(!_spare.TryPop(out node.Drawn))
                {
                    var (land,trees)=(new MeshInstance3D(),new MultiMeshInstance3D());
                    land.CastShadow=trees.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;
                    land.Visible=false;
                    land.AddChild(trees);_root.AddChild(land);
                    node.Drawn=new(){Land=land,Trees=trees};
                }
                node.Drawn.Land.Position=new(node.Key.Corner.X,0,node.Key.Corner.Y);
                node.Drawn.Land.ExtraCullMargin=node.Key.Step;
            }
            node.Drawn.Land.Mesh=ground.Mesh??_seas[node.Key.Level];
            was?.Dispose();
            if(node.Seen!=_look)return;
            Dress(node);
            if(Meets(node.Key))_joined=false;
        }
        static ArrayMesh MeshOf(Vector3[] points,Vector3[] normals,Color[] colors,Vector2[] turf,Vector2[] rough,float[] bend,int[] corners)
        {
            using var arrays=new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex]=points;
            arrays[(int)Mesh.ArrayType.Normal]=normals;
            arrays[(int)Mesh.ArrayType.Color]=colors;
            arrays[(int)Mesh.ArrayType.TexUV]=turf;
            arrays[(int)Mesh.ArrayType.TexUV2]=rough;
            arrays[(int)Mesh.ArrayType.Custom0]=bend;
            arrays[(int)Mesh.ArrayType.Index]=corners;
            var mesh=new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays,
                flags:(Mesh.ArrayFormat)((long)Mesh.ArrayCustomFormat.RgbFloat<<(int)Mesh.ArrayFormat.FormatCustom0Shift));
            return mesh;
        }

        // Open sea needs no more than four corners. It reaches a little below its
        // neighbors, because their edges have more.
        readonly ArrayMesh[] _seas=new ArrayMesh[Coarsest+1];
        static ArrayMesh Water(int level)
        {
            float low=-.5f,high=new Key(level,0,0).Size+.5f;
            var up=new[]{Vector3.Up,Vector3.Up,Vector3.Up,Vector3.Up};
            var bend=new float[12];
            for(int n=0;n<4;n++)bend[3*n]=-9;
            return MeshOf(new Vector3[]{new(low,-9,low),new(high,-9,low),new(low,-9,high),new(high,-9,high)},up,
                new Color[4],new Vector2[4],new Vector2[4],bend,new[]{0,1,3,0,3,2});
        }

        // They all look alike, so one batch draws every one that is clear of the tiles.
        const int Lots=128;
        MultiMeshInstance3D _sea;
        readonly float[] _spots=new float[12*Lots];
        bool _seaChanged;
        void StartSea()
        {
            float all=2*Range[^1]+2*new Key(Coarsest,0,0).Size;
            var quads=new MultiMesh{TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,Mesh=Water(0),InstanceCount=Lots,VisibleInstanceCount=0,
                CustomAabb=new(new(-all/2,-10,-all/2),new(all,2,all))};
            _root.AddChild(_sea=new(){Multimesh=quads,MaterialOverride=PaintOf(Coarsest,false,false),CastShadow=GeometryInstance3D.ShadowCastingSetting.Off});
        }
        // A square draws its own water if there is no room, or if tiles may cut into it.
        bool Shared(Node node)=>node.Ground.Sea && !node.Edge && !Meets(node.Key);
        void DrawSea()
        {
            if(!_seaChanged)return;
            _seaChanged=false;
            var middle=((Vector2I)_eye).Snapped(new Vector2I(Tile,Tile));
            int count=0;
            foreach(var node in _shown)
            {
                if(!node.Ground.Sea || node.Drawn.Land.Layers!=0)continue;
                if(count==Lots){node.Drawn.Land.Layers=1;continue;}
                var key=node.Key;
                var row=_spots.AsSpan(12*count++,12);
                float size=key.Size/(float)new Key(0,0,0).Size;
                row.Clear();
                row[0]=row[10]=size;row[5]=1;
                row[3]=key.Corner.X-middle.X;row[11]=key.Corner.Y-middle.Y;
            }
            _sea.Position=new(middle.X,0,middle.Y);
            RenderingServer.MultimeshSetBuffer(_sea.Multimesh.GetRid(),_spots);
            _sea.Multimesh.VisibleInstanceCount=count;
        }

        // What a square is painted with depends on its spacing, on whether trees stand on
        // it, and on whether detailed tiles lie inside.
        readonly ShaderMaterial[] _paints=new ShaderMaterial[(Coarsest+1)*4];
        ShaderMaterial PaintOf(int level,bool planted,bool edge)
        {
            ref var paint=ref _paints[level*4+(planted?2:0)+(edge?1:0)];
            if(paint!=null)return paint;
            paint=Woodland.Material(edge?"FarEdge":"FarLand");
            paint.SetShaderParameter("coastal",true);
            if(level<Coarsest)paint.SetShaderParameter("reach",Range[level]);
            paint.SetShaderParameter("planted",planted);
            if(edge)paint.SetShaderParameter("tiles",_mask);
            return paint;
        }

        // The hoe has changed the ground between two corners.
        internal void GroundChanged(Vector2I low,Vector2I high)
        {
            _stale=true;_settled=_joined=false;
            foreach(var (key,node) in _nodes)
            {
                int margin=(Margin+1)*key.Step/2;
                var from=key.Corner-new Vector2I(margin,margin);
                var to=key.Corner+new Vector2I(key.Size+margin,key.Size+margin);
                if(high.X>=from.X && high.Y>=from.Y && low.X<=to.X && low.Y<=to.Y)node.Version++;
            }
        }
        internal void GroundChanged()
        {
            _stale=true;_settled=_joined=false;
            foreach(var node in _nodes.Values)node.Version++;
        }
    }
}
