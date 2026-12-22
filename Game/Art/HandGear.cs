using Godot;
using static System.MathF;

// The camera uses the same grip-space meshes as the full player. The pipe
// is authored from the lips, with the supporting glove 399 mm forward.
public partial class HandGear : Node3D {
    readonly Node3D tool=new(){Name="Grip"};
    MeshInstance3D itemMesh,glove,band;
    string shown;
    float time,focus,lift,pace,phase;

    public override void _Ready(){
        AddChild(tool);
        MeshInstance3D Attach(string name){
            var part=FieldKit.Part(name);
            part.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;
            tool.AddChild(part);
            return part;
        }
        itemMesh=Attach("InHand");
        glove=Attach("Glove");
        band=Attach("Loaded");
        itemMesh.Visible=glove.Visible=true;
        tool.Visible=false;
        Scale=Vector3.One*.42f;
    }
    public void Present(string item,bool aiming,float kick,float speed,float dt,bool loaded){
        if(itemMesh==null)return;
        bool pipe=item=="pipe";
        if(!pipe&&!FieldKit.Carried(item)){
            tool.Visible=false;shown=null;lift=focus=0;return;
        }
        if(shown!=item){
            itemMesh.Mesh=FieldKit.Shape(item);
            itemMesh.Position=pipe ? Vector3.Back*.399f : Vector3.Zero;
            glove.Mesh=FieldKit.Shape(pipe?"pipeglove":"glove");
            if(pipe){
                band.Mesh=FieldKit.Shape("dartband");
                band.Position=itemMesh.Position;
            }
            shown=item;
            lift=0;
        }
        band.Visible=pipe&&loaded;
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
            tool.Position=new Vector3(.324f,-.215f,-.478f)+sway+
                (hoe ? new Vector3(-.123f,-.032f,-.106f) : new Vector3(-.122f,-.005f,-.092f))*stroke;
            tool.Rotation=new Vector3((hoe?1.03f:1.19f)-.37f*low-(hoe?.67f:.91f)*stroke,
                .32f+.06f*stroke,(hoe?.05f:.34f)+(hoe?.37f:.24f)*stroke+.04f*drift*Cos(phase));
        }else{
            bool axe=item=="axe";
            tool.Position=(axe ? new Vector3(.299f,-.206f,-.47f) : new(.236f,-.176f,-.412f))
                +sway+new Vector3(-.088f,.038f,-.135f)*kick;
            tool.Rotation=new Vector3(1.24f-.3f*low-.82f*kick,.3f,.11f+.05f*drift*Cos(phase));
        }
    }
}
