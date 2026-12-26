using Godot;
using System;
using System.Collections.Generic;
using static System.MathF;

// PROTOTYPE, only with --peaks. What covers the ground above the woods: heath and
// moss in patches, tufts of grass, and loose stones below the cliffs and in beds.
// None of it is solid, and the ways between ledges stay clearer than the rest.
public partial class Flora
{
    const int Alpine=7168;
    readonly Dictionary<(RockKind Kind,int Shape),List<Transform3D>> _scree=new();

    void AlpineCover(Vector2I key,int seed,Coast.Survey land)
    {
        var corner=(Vector2)key*Coast.Tile;
        (_left,_top)=(corner.X,corner.Y);
        float lowest=1e9f;
        for(int i=0;i<=4;i++)for(int j=0;j<=4;j++)lowest=Min(lowest,land.Height(corner.X+i*8,corner.Y+j*8));
        if(lowest<18 && land.Height(corner.X+16,corner.Y+16)<30)return;
        var roll=new Roll(seed,key,Alpine);
        // Plants. A cell offers one place to grow.
        const float pitch=1.02f;
        for(float a=0;a<Coast.Tile;a+=pitch)for(float b=0;b<Coast.Tile;b+=pitch)
        {
            var p=corner+new Vector2(a+roll.In(0,pitch),b+roll.In(0,pitch));
            float luck=roll.Unit(),kind=roll.Unit(),size=roll.In(.7f,1.35f),turn=roll.In(0,Tau);
            if(p.X>=corner.X+Coast.Tile || p.Y>=corner.Y+Coast.Tile)continue;
            float y=land.Height(p.X,p.Y),high=Ease(45,120,y)*(1-(Coast.Grassy?0:.82f)*Ease(Coast.SnowLine-45,Coast.SnowLine+30,y));
            if(high<=0 || land.OnFace(p.X,p.Y) || Blocked(p.X,p.Y,-.1f))continue;
            float heath=_grove.Density(p.X*1.9f+31,p.Y*1.9f),moss=_grove.Density(p.Y*2.6f-17,p.X*2.6f);
            float chance=.05f+.52f*Ease(.12f,.8f,heath)+.20f*Ease(.2f,.9f,moss);
            if(land.IsPath((int)Floor(p.X),(int)Floor(p.Y)))chance*=.16f;
            if(luck>chance*high)continue;
            // Mostly grass, with ferns and bushes under the trees.
            float shade=Woody?Ease(0,.7f,_grove.Density(p.X,p.Y)):0;
            if(kind>.40f && kind<.40f+.16f*shade){Place(Form.Fern,p.X,p.Y,size,angle:turn);continue;}
            if(Coast.Grassy && kind>.40f && kind<.90f-.07f*shade)kind=.95f;
            else if(shade>0 && kind>.80f && kind<.90f)kind=1;
            var form=heath>.35f && kind<.62f?Form.Heather:moss>.3f && kind<.80f?Form.Cushion:kind<.90f?Form.Straw:kind<.965f?Form.Grass:Form.Shrub;
            Place(form,p.X,p.Y,form==Form.Shrub?size*.62f:form==Form.Cushion?size*1.15f:size,angle:turn);
        }
        // Debris fans out from the foot of a cliff, the largest blocks first.
        var face=land.FaceCells();
        int fall=Math.Min(230,face.Count*2/3);
        for(int n=0;n<fall;n++)
        {
            var on=face[roll.Below(face.Count)];
            var down=-land.Rise(on);
            float out_=roll.Unit(),kind=roll.Unit(),size=roll.Unit(),yaw=roll.In(0,Tau);
            if(land.Height(on.X,on.Y)<24 || Coast.Crags && land.Height(on.X,on.Y)>315 || down.Length()<Coast.Climbable)continue;
            down=down.Normalized();
            var foot=Follow(land,on,down);
            if(land.OnFace(foot.X,foot.Y) && land.OnFace(foot.X+down.X,foot.Y+down.Y))continue;
            float tall=land.Height(on.X,on.Y)-land.Height(foot.X,foot.Y),reach=1.2f+Min(6.5f,tall*.42f);
            var at=foot+down*(.1f+reach*out_*out_)+down.Orthogonal()*(kind-.5f)*1.4f;
            Loose(land,at,kind<.45f?RockKind.Cobble:RockKind.Stone,(kind<.45f?.30f+.72f*size*size:.13f+.36f*size)*(1.15f-.5f*out_),yaw,n);
        }
        // Beds of broken stone out on the ledges.
        for(int bed=0;bed<(Coast.Grassy?3:7);bed++)
        {
            var middle=corner+new Vector2(roll.In(0,Coast.Tile),roll.In(0,Coast.Tile));
            bool stony=roll.Unit()<.30f+.5f*_outcrop.Density(middle.X*1.3f,middle.Y*1.3f);
            float wide=roll.In(.9f,3.4f);
            int count=5+roll.Below(17);
            for(int n=0;n<count;n++)
            {
                var at=middle+roll.Around(0,wide);float size=roll.Unit(),kind=roll.Unit(),yaw=roll.In(0,Tau);
                if(stony)Loose(land,at,kind<.22f?RockKind.Cobble:RockKind.Stone,kind<.22f?.28f+.5f*size:.10f+.34f*size*size,yaw,n+bed*31);
            }
        }
    }

    void Loose(Coast.Survey land,Vector2 at,RockKind kind,float size,float yaw,int n)
    {
        if(at.X<_left || at.Y<_top || at.X>=_left+Coast.Tile || at.Y>=_top+Coast.Tile)return;
        float y=land.Height(at.X,at.Y);
        if(y<24 || land.OnFace(at.X,at.Y) || Blocked(at.X,at.Y,.05f))return;
        if(land.IsPath((int)Floor(at.X),(int)Floor(at.Y)) && (size>.24f || (n&3)!=0))return;
        int shape=(int)((uint)(n*7+(int)at.X*3+(int)at.Y)%(uint)_shapes[kind].Length);
        // The same few shapes for each tile, so that a tile costs few draws.
        shape=((Mathf.PosMod((int)(_left/Coast.Tile),3)+3*Mathf.PosMod((int)(_top/Coast.Tile),3))*RockShape.PerTile(kind)+shape%RockShape.PerTile(kind))%_shapes[kind].Length;
        var rise=land.Rise(at);
        var basis=new Basis(new Quaternion(Up,new Vector3(-rise.X,1,-rise.Y).Normalized()))*new Basis(Up,yaw);
        float squat=Min(1.05f,TallestLoose/(size*_shapes[kind][shape].Height));
        if(!_scree.TryGetValue((kind,shape),out var list))_scree[(kind,shape)]=list=new();
        list.Add(new(basis.ScaledLocal(new Vector3(size,size*squat,size*.94f)),new(at.X,y-.06f*size,at.Y)));
    }
    float _left,_top;

    void DrawScree()
    {
        foreach(var ((kind,shape),poses) in _scree)
        {
            var mesh=new MultiMesh{TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,UseCustomData=true,UseColors=true,
                Mesh=_shapes[kind][shape].Mesh,InstanceCount=poses.Count};
            for(int i=0;i<poses.Count;i++)
            {
                mesh.SetInstanceTransform(i,poses[i]);mesh.SetInstanceColor(i,Colors.White);
                float a=Frac(poses[i].Origin.X*13.7f),b=Frac(poses[i].Origin.Z*7.9f);
                mesh.SetInstanceCustomData(i,new(a,b,Frac(a*31+b*17),.01f+.99f*Frac(a*11-b*5+3)));
            }
            AddChild(new MultiMeshInstance3D{Multimesh=mesh,Name=$"Scree_{kind}_{shape}",CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,
                VisibilityRangeEnd=kind==RockKind.Cobble?84:46,VisibilityRangeEndMargin=4});
        }
    }
    static float Frac(float v)=>v-Floor(v);
    static float Ease(float a,float b,float x){float v=Math.Clamp((x-a)/(b-a),0,1);return v*v*(3-2*v);}
}
