shader_type spatial;
render_mode diffuse_burley;
uniform int coat = -1;
// Variation stays in rest-skin coordinates across every pose. Preserve
// the painter's ochre dorsal bars, lower jaw, eye line and foot shading.
varying vec3 hide;
void vertex(){
    hide=vec3(UV.x,1.-UV.y,-UV2.x);
    if(coat>=0){
        vec3 c=COLOR.rgb;
        float l=dot(c,vec3(.24,.66,.10));
        float bars=smoothstep(.006,.045,c.r-c.g);
        float back=smoothstep(.48,1.26,hide.y);
        float mask=smoothstep(-2.81,-2.54,hide.z)*back;
        vec3 dark;
        vec3 light;
        vec3 russet;
        vec3 tip;
        if(coat==0){
            dark=vec3(.079,.040,.018);
            light=vec3(.60,.32,.107);
            russet=vec3(.93,.51,.11);
            tip=vec3(.92,.52,.17);
        }else if(coat==1){
            dark=vec3(.014,.033,.045);
            light=vec3(.082,.296,.265);
            russet=vec3(.12,.29,.374);
            tip=vec3(.02,.049,.062);
        }else if(coat==2){
            dark=vec3(.089,.083,.062);
            light=vec3(.696,.665,.508);
            russet=vec3(.39,.201,.088);
            tip=vec3(.83,.741,.522);
        }else{
            dark=vec3(.052,.025,.019);
            light=vec3(.351,.110,.051);
            russet=vec3(.71,.20,.054);
            tip=vec3(.48,.072,.02);
        }
        vec3 tone=mix(dark,light,clamp((l-.026)*5.,0.,1.));
        vec3 coat_color=mix(tone,russet*(l*2.24+.295),bars);
        float stripe=sin(12.3*hide.z+1.61*sin(hide.y*5.1)+float(coat)*2.6);
        float fleck=smoothstep(.68,1.,stripe)*smoothstep(1.,1.69,hide.y);
        coat_color*=1.+.19*fleck;
        coat_color=mix(coat_color,c,smoothstep(.23,.51,l));
        c=mix(c,coat_color,.77*mask);
        float crest=smoothstep(2.59,2.83,hide.y)*(1.-smoothstep(-1.48,-1.19,hide.z));
        float s=hide.z+.024*sin(20.*hide.y);
        float bands=coat==0?smoothstep(-1.80,-1.76,s):
                    coat==1?1.-smoothstep(.032,.056,abs(abs(s+1.92)-.138)):
                    coat==2?1.-smoothstep(.066,.093,abs(s+1.89)):
                    smoothstep(-2.127,-2.086,s);
        COLOR.rgb=mix(c,tip*(.54+1.2*l),crest*bands);
    }
}
vec3 rnd(vec3 x){
    vec3 q=fract(x * vec3(.121,.113,.109));
    q+=dot(q,q.yzx+32.47);
    return fract((q.xxy+q.yxx)*q.zyx);
}
float noise3(vec3 p){
    vec3 grid=floor(p),v=fract(p);
    v=v*v*(3.-2.*v);
    return mix(mix(mix(rnd(grid).x,rnd(grid+vec3(1,0,0)).x,v.x),mix(rnd(grid+vec3(0,1,0)).x,rnd(grid+vec3(1,1,0)).x,v.x),v.y),mix(mix(rnd(grid+vec3(0,0,1)).x,rnd(grid+vec3(1,0,1)).x,v.x),mix(rnd(grid+vec3(0,1,1)).x,rnd(grid+vec3(1)).x,v.x),v.y),v.z);
}
float pebble(vec3 p){
    vec3 k=floor(p), q=fract(p)-.5;
    float best=3.;
    vec3 cell=sign(q);
    for(int i=0;i<8;i++){
        vec3 id=vec3(float(i&1),float((i>>1)&1),float((i>>2)&1))*cell;
        vec3 d=q-id-.6*(rnd(k+id)-.5);
        best=min(best,dot(d,d));
    }
    return 1.-smoothstep(.06,.46,best);
}
void fragment() {
    vec3 c=COLOR.rgb;
    vec3 base=OUTPUT_IS_SRGB?mix(c*12.92,1.055*pow(max(c,vec3(.0001)),vec3(1./2.4))-.055,step(.0031308,c)):c;
    float detail=length(fwidth(hide));
    float w=detail<.022?pebble(hide*47.):.56;
    float fine=detail<.071?noise3(hide*27.):.5;
    float a=(1.-smoothstep(.006,.022,detail))*.75;
    float tint=1.+.11*(fine-.5)+.18*a*(w-.56);
    ALBEDO=.802*tint*mix(base,vec3(dot(base,vec3(.2126,.7152,.0722))),.156);
    ROUGHNESS=.77+.05*(fine-.5);
    SPECULAR=.17;
}
