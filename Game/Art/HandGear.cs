using Godot;
using static System.MathF;

// The camera uses the same grip-space meshes as the full player. The pipe
// is authored from the lips, with the supporting glove 399 mm forward.
public partial class HandGear : Node3D {
    MeshInstance3D tool,glove,band,sleeve;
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

    public override void _Ready(){
        MeshInstance3D Attach(Node3D parent,string name){
            var part=FieldKit.Part(name);
            part.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;
            parent.AddChild(part);
            return part;
        }
        tool=Attach(this,"InHand");
        glove=Attach(tool,"Glove");
        band=Attach(tool,"Loaded");
        sleeve=Attach(this,"AxeSleeve");
        sleeve.Mesh=FieldKit.Shape("sleeve");
        glove.Visible=true;
        tool.Visible=false;
        Scale=Vector3.One*.42f;
    }
    public void Present(string item,bool aiming,float kick,float speed,float dt,bool loaded){
        if(tool==null)return;
        sleeve.Visible=item is "axe" or "spear";
        bool pipe=item=="pipe";
        if(!pipe&&!FieldKit.Carried(item)){
            tool.Visible=false;shown=null;lift=focus=0;return;
        }
        if(shown!=item){
            tool.Mesh=FieldKit.Shape(item);
            glove.Position=pipe?Vector3.Forward*.399f:Vector3.Zero;
            glove.Mesh=FieldKit.Shape(pipe?"pipeglove":sleeve.Visible?"grip":"glove");
            if(pipe)band.Mesh=FieldKit.Shape("dartband");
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
            tool.Position+=tool.Basis*(Vector3.Back*.399f);
        }else if(item is "hammer" or "hoe"){
            // Keep the head to the right of the placement preview. The hoe
            // reaches down and draws back, the mallet turns into the strike.
            bool hoe=item=="hoe";
            float stroke=kick*kick*(3-2*kick);
            tool.Position=new Vector3(.324f,-.215f,-.478f)+sway+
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
        }else{
            tool.Position=new Vector3(.236f,-.176f,-.412f)+sway;
            tool.Rotation=new Vector3(1.24f-.3f*low,.3f,.11f+.05f*drift*Cos(phase));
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
}
