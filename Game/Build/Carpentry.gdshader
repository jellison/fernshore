shader_type spatial;
render_mode diffuse_lambert, specular_disabled;
#include "res://World/Woodland.gdshaderinc"
uniform sampler2D grain : filter_linear_mipmap, repeat_disable;
varying vec3 place;
varying vec3 face;
void vertex(){
    place=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    face=MODEL_NORMAL_MATRIX*NORMAL;
}
void fragment(){
    vec3 cut=texture(grain,UV).rgb;
    float sun=sunlight(canopy(place));
    vec3 n=normalize(face);
    vec3 wood=COLOR.rgb*(.28+1.37*cut.r);
    wood+=vec3(.14,.076,.024)*cut.b;
    wood*=mix(vec3(.35,.26,.34),vec3(1.),cut.g);
    // Cool bounce under the eaves, warm exposed edges. The diffuse component
    // receives moving shadows from the player, foliage and adjoining pieces.
    float plane=dot(n,vec3(-.43,.8,-.41));
    float side=.76+.12*smoothstep(-.54,-.49,plane)+.12*smoothstep(.04,.08,plane);
    vec3 glaze=mix(vec3(.72,.854,.968),vec3(1.152,1.05,.904),sun);
    vec3 coat=wood*glaze;
    vec3 bounce=wood*side*mix(vec3(.47,.529,.583),vec3(.738,.65,.56),sun);
    bounce+=vec3(.025,.018,.035)*(.93-.45*sun);
    ALBEDO=OUTPUT_IS_SRGB?coat*.61:pow(max(coat*.61,vec3(0.)),vec3(2.2));
    EMISSION=OUTPUT_IS_SRGB?bounce:pow(max(bounce,vec3(0.)),vec3(2.2));
}
