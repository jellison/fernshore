shader_type spatial;
render_mode diffuse_lambert, specular_disabled;
#include "res://World/Heath.gdshaderinc"
varying vec3 place;
varying vec3 slope;
void vertex(){
    place=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    slope=NORMAL;
}
void fragment(){
    vec3 stone;
    vec3 c=ground_cover(place,normalize(slope),dFdx(place),dFdy(place),UV,UV2,COLOR,length(VERTEX),stone);
    if(coastal)EMISSION=OUTPUT_IS_SRGB?stone:pow(stone,vec3(2.2));
    ALBEDO=OUTPUT_IS_SRGB?c:pow(c,vec3(2.2));
}
