shader_type spatial;
render_mode diffuse_lambert, specular_disabled, cull_disabled;
// The step between a detailed tile and the distance, in the colors of the tile.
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
    // Both sides face the same light.
    NORMAL=normalize((VIEW_MATRIX*vec4(normalize(slope),0.)).xyz);
    EMISSION=OUTPUT_IS_SRGB?stone:pow(stone,vec3(2.2));
    ALBEDO=OUTPUT_IS_SRGB?c:pow(c,vec3(2.2));
}
