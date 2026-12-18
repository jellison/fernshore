shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

// Keep the fine scale pattern attached to each moving anatomical part.
// A 3D pattern flows over the crest, toes and flexing limbs without UV seams.
varying vec3 hide;
void vertex() {
    hide = VERTEX;
}
vec3 dye(vec3 p) {
    vec3 q=fract(p*vec3(.1099,.1031,.1051));
    q+=dot(q,q.zyx+19.19);
    return fract((q.xxy+q.yzz)*q.zyx);
}

void fragment() {
    vec3 p=hide*vec3(31.0,35.0,28.0);
    vec3 color=COLOR.rgb;
    float detail=1.0-smoothstep(.22,.62,length(fwidth(p)));
    float pigment=1.0;
    detail*=1.0-.70*smoothstep(.14,.45,color.r-color.g);
    if(detail>.001){
        // An offset cell lattice with a warmer interior and a narrow dark seam.
        p+=.14*sin(p.zxy*1.57+p.yzx*.58);
        vec3 floorp=floor(p);
        float closest=4.0;
        float second=4.0;
        float stain=0.0;
        for(int i=0;i<8;i++){
            vec3 corner=floorp+vec3(float(i&1),float((i>>1)&1),float(i>>2));
            vec3 seed=dye(corner);
            vec3 v=corner+(seed-.5)*.48-p;
            float d=dot(v,v);
            if(d<closest){
                second=closest;
                closest=d;
                stain=seed.x;
            } else second=min(second,d);
        }
        float edge=1.0-smoothstep(.02,.16,second-closest);
        pigment+=detail*(.071-.071*edge-.16*closest+.142*(stain-.5));
    }
    vec3 tint=OUTPUT_IS_SRGB?pow(color,vec3(.78)):color;
    float rim=pow(max(0.0,1.0-abs(dot(normalize(NORMAL),VIEW))),3.0);
    ALBEDO=tint*pigment*(.99+.12*rim);
    ROUGHNESS=.72;
    SPECULAR=.29;
}
