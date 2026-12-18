shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

// Remap the hand-painted flank bars at vertices. Keep the feet, bill, eyes
// and warm belly colors so even the lightest individual still has weight.
uniform int coat = -1;
uniform bool head = false;
uniform float chew = 0.0;
varying float crest_mask;
varying vec3 hide;

vec3 dapples(vec3 c) {
    float cool = smoothstep(.05,.44,1.0-c.r / max(.002,c.g));
    float warm = smoothstep(.14,.39,c.r-c.g) * (1.0-smoothstep(.12,.26,c.b));
    vec3 dusk, mid, sun;
    if(coat == 0) { // Ochre
        dusk=vec3(.113,.039,.025); mid=vec3(.46,.219,.045); sun=vec3(.77,.48,.132);
    }else if(coat == 1) { // Tide
        dusk=vec3(.014,.035,.062); mid=vec3(.044,.198,.262); sun=vec3(.363,.61,.582);
    }else if(coat == 2) { // Birch
        dusk=vec3(.144,.105,.085); mid=vec3(.594,.499,.34); sun=vec3(.778,.702,.575);
    }else{ // Sorrel
        dusk=vec3(.068,.024,.023); mid=vec3(.31,.079,.035); sun=vec3(.726,.273,.091);
    }
    vec3 base=mix(dusk,mid,smoothstep(.038,.245,c.g));
    return mix(mix(c,base,cool),sun*(.46+.82*c.r),warm);
}

void vertex() {
    hide = VERTEX;
    crest_mask=0.0;
    if(coat>=0){
        vec3 c=COLOR.rgb;
        COLOR.rgb=dapples(c);
        if(head){
            crest_mask=max(smoothstep(.38,.415,hide.y),step(.055,c.r-c.g)*smoothstep(.145,.226,hide.y));
            // Vary the curve of the bony tube past its join with the skull.
            float end=smoothstep(.03,.98,hide.z);
            vec2 tip=coat==0 ? vec2(.08,.14) : coat==1 ? vec2(-.125,.21) :
                     coat==2 ? vec2(.102,-.206) : vec2(-.061,-.098);
            VERTEX.yz+=end*tip;
            // Hinge the lower bill as the animal crops a mouthful.
            VERTEX.y-=chew*max(-.11-hide.z,0.0)*(1.0-smoothstep(-.269,-.23,hide.y));
        }
    }
}

vec3 dye(vec3 p) {
    vec3 q=fract(p*vec3(.1099,.1031,.1051));
    q+=dot(q,q.zyx+19.19);
    return fract((q.xxy+q.yzz)*q.zyx);
}

// Readable at a distance. Each band curves around its own crest.
vec3 crest(vec3 p) {
    float z=p.z + .049*sin(p.y*12.0) + .007*sin(p.y*42.0);
    float t=clamp(.5 + (p.y - .504 - p.z*.67 + p.z*p.z*.276)*3.6,0.0,1.0);
    vec3 mark;
    if(coat==0){
        mark=mix(vec3(.43,.043,.018),vec3(1.,.643,.082),t);
        mark=mix(mark,vec3(.137,.034,.021),smoothstep(.56,.60,z));
        mark=mix(mark,vec3(.97,.796,.425),smoothstep(.753,.79,z));
    }else if(coat==1){
        mark=mix(vec3(.552,.073,.025),vec3(.969,.721,.287),t);
        float stripe=min(abs(z-.357),abs(z-.585));
        mark=mix(vec3(.018,.093,.115),mark,smoothstep(.038,.066,stripe));
        mark=mix(mark,vec3(.02,.095,.127),smoothstep(.81,.85,z));
    }else if(coat==2){
        mark=mix(vec3(.281,.084,.027),vec3(.97,.847,.626),t);
        mark=mix(mark,vec3(.272,.076,.027),smoothstep(.498,.54,z));
        mark=mix(vec3(.96,.815,.62),mark,smoothstep(.013,.036,abs(z-.661)));
    }else{
        mark=mix(vec3(.18,.046,.031),vec3(.974,.422,.147),t);
        mark=mix(mark,vec3(.081,.028,.024),smoothstep(.223,.255,z));
        mark=mix(vec3(.95,.768,.53),mark,smoothstep(.078,.11,abs(z-.407)));
        mark=mix(mark,vec3(.87,.295,.074),smoothstep(.678,.718,z));
    }
    return mark * (.72 + .24*t);
}

// Keep the fine scale pattern attached to each moving anatomical part.
// A 3D pattern flows over the crest, toes and flexing limbs without UV seams.
void fragment() {
    vec3 p=hide*vec3(31.0,35.0,28.0);
    vec3 color=COLOR.rgb;
    if(head && crest_mask>.001) color=mix(color,crest(hide),crest_mask);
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
