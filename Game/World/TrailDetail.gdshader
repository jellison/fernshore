shader_type spatial;
render_mode unshaded, cull_disabled;
#include "res://World/Woodland.gdshaderinc"
varying vec3 place;
varying vec3 facet;
void vertex(){
    place=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    facet=COLOR.rgb*planes(normalize(MODEL_NORMAL_MATRIX*NORMAL));
}
void fragment(){
    vec3 c=leaf_light(facet,sunlight(canopy(place)));
    ALBEDO=OUTPUT_IS_SRGB?c:pow(c,vec3(2.2));
}
