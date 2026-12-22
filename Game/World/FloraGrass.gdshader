shader_type spatial;
render_mode cull_disabled, diffuse_lambert, specular_disabled;
#include "res://World/Woodland.gdshaderinc"
varying vec3 place;
void vertex(){
    vec3 root=MODEL_MATRIX[3].xyz;
    float gust=sin(dot(root.xz,vec2(.86,.47))+TIME*1.8);
    float breeze=gust*.047+sin(root.z*2.7+TIME*2.9)*.024;
    float extent=clamp(VERTEX.y,0.,.62);
    VERTEX.xz+=vec2(breeze,breeze*.6)*extent*extent*2.85;
    place=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    COLOR.rgb*=.82+extent*.63;
}
void fragment(){
    vec3 leaf=canopy(place);
    vec3 c=leaf_light(COLOR.rgb*(.87+.23*leaf.b),sunlight(leaf));
    // Bias toward the sky so the two faces of a blade stay close in value.
    vec3 up=(VIEW_MATRIX*vec4(0.,1.,0.,0.)).xyz;
    NORMAL=normalize(up+.23*NORMAL);
    c*=1.07;
    ALBEDO=OUTPUT_IS_SRGB?c:pow(c,vec3(2.2));
}
