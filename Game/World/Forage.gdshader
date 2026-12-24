shader_type spatial;
render_mode unshaded, cull_disabled;
global uniform vec3 evening;
#include "res://World/Woodland.gdshaderinc"
uniform sampler2D bast : filter_linear_mipmap, repeat_enable;
uniform bool grows = false;
uniform bool wood = false;
varying vec3 place;
varying vec3 local;
varying vec3 face;

void vertex(){
    local=VERTEX;
    face=MODEL_NORMAL_MATRIX*NORMAL;
    if(grows){
        vec3 root=MODEL_MATRIX[3].xyz;
        float gust=sin(dot(root.xz,vec2(.86,.47))+TIME*1.8);
        float breeze=gust*.047+sin(root.z*2.7+TIME*2.9)*.024;
        VERTEX.xz+=vec2(1.,.6)*breeze*smoothstep(0.,1.4,VERTEX.y);
    }
    place=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
}

void fragment(){
    vec3 n=normalize(face)*(FRONT_FACING?1.:-1.);
    float sky=sunlight(canopy(place));
    vec3 c=pow(max(COLOR.rgb,vec3(0.)),vec3(.454545));
    float light=planes(n);
    float height=smoothstep(-.03,grows?.64:.19,local.y);
    if(wood){
        vec3 grain=texture(bast,vec2(local.z+local.y*.82,local.x)*vec2(.88,.14)).rgb;
        c*=.40+1.09*grain.r;
        vec3 patch=canopy(place*3.4);
        float moss=smoothstep(.53,.66,patch.g*.61+grain.g*.39+.091*n.y)*smoothstep(.13,.68,n.y);
        c=mix(c,vec3(.37,.45,.16)*(.53+grain.r),moss*.88);
        c+=vec3(.14,.072,.032)*grain.b;
    }
    if(!wood && !grows){
        vec3 fracture=canopy(place*4.);
        c*=vec3(.80,.94,1.18)*(.77+.47*fracture.b);
    }
    if(grows){
        light=mix(light,1.,.48);
        c+=vec3(.064,.032,.011)*smoothstep(.71,.89,n.y);
    }
    vec3 lit=leaf_light(c*light,mix(.35,sky,.70))*(.54+.52*height);
    ALBEDO=OUTPUT_IS_SRGB?lit:pow(max(lit,vec3(0.)),vec3(2.2));
    ALBEDO*=evening;
}
