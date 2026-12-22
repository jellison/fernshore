shader_type spatial;
render_mode diffuse_lambert, specular_disabled;
#include "res://World/Woodland.gdshaderinc"

varying vec3 place;
void vertex(){
    place=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
}
void fragment(){
    // Keep the generated trail, sand and scree masks. Project the same
    // fractured pigment and moving patches of light as on the woodland.
    vec3 broad=texture(strata,place.xz*.137).rgb;
    vec3 chips=texture(strata,place.xz*.451).rgb;
    float sun=sunlight(canopy(place));
    float dry=smoothstep(.04,.116,COLOR.r-COLOR.g+.134*(broad.r-.5));
    float dune=1.-smoothstep(.83,1.63,place.y+.45*(broad.r-.5));
    float wet=1.-smoothstep(.03,.33,place.y+.17*(chips.g-.5));
    float shale=smoothstep(.068,.33,1.-dot(NORMAL,VIEW_MATRIX[1].xyz));
    vec3 turf=mix(vec3(.057,.196,.164),vec3(.565,.583,.204),
                  clamp(.24+.35*sun+.91*(broad.r-.425),0.,1.));
    vec3 dust=mix(vec3(.45,.27,.18),vec3(.95,.71,.4),
                  .16+.36*sun+.79*(broad.r-.47));
    dust+=vec3(.14,.104,.062)*smoothstep(.6,.67,chips.g);
    dust*=1.-.29*smoothstep(.66,.73,chips.b);
    vec3 c=mix(turf,dust,dry);
    c=mix(c,vec3(.78,.55,.32)+vec3(.16,.18,.15)*broad.r,dune);
    c=mix(c,vec3(.26,.31,.35)+.24*chips.g,shale*.72);
    c=mix(c,COLOR.rgb,.25)+.18*(chips.b-.5);
    c=leaf_light(c,mix(sun,.74,dune*.7));
    c=mix(c,c*vec3(.49,.64,.71)+vec3(.023,.06,.08),wet);
    ALBEDO=OUTPUT_IS_SRGB?c:pow(max(c,vec3(0.)),vec3(2.2));
}
