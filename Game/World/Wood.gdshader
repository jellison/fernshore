shader_type spatial;
render_mode unshaded, cull_disabled;
global uniform vec3 evening;
#include "res://World/Woodland.gdshaderinc"
uniform sampler2D bast : filter_linear_mipmap, repeat_enable;
varying vec3 place;
varying vec3 normal;
varying vec2 bark_uv;
void vertex(){
    place=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    normal=normalize(MODEL_NORMAL_MATRIX*NORMAL);
    bark_uv=vec2(abs(NORMAL.x)>abs(NORMAL.z)?VERTEX.z:VERTEX.x,VERTEX.y)*vec2(.58,.29);
}
void fragment(){
    float sun=sunlight(canopy(place));
    vec3 c=COLOR.rgb*planes(normal);
    if(COLOR.a<.5){
        vec3 wood=texture(bast,bark_uv).rgb;
        float moss=wood.g*max(0.,normal.z*.68+.42);
        c*=.41+1.19*wood.r;
        c+=vec3(.148,.073,.024)*smoothstep(.60,.74,wood.r)*wood.b;
        c=mix(c,vec3(.295,.322,.196)*(.5+.67*wood.r),moss*.72);
        float facing=clamp(.6+.4*normal.y+.14*normal.z,0.,1.);
        c=mix(c,c*vec3(1.42,1.18,.87)+vec3(.078,.039,.007),sun*facing);
        c+=vec3(.015,.022,.046)*(1.-sun);
    }else{
        vec2 detail=texture(strata,(place.xz+place.y*vec2(.572,.293))*.351).rg;
        c*=.58+.56*detail.r+.23*smoothstep(.53,.58,detail.g);
        c=leaf_light(c,sun);
    }
    ALBEDO=OUTPUT_IS_SRGB?c:pow(c,vec3(2.2));
    ALBEDO*=evening;
}
