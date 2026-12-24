shader_type spatial;
render_mode unshaded;
#include "res://World/Woodland.gdshaderinc"

varying vec3 ground;
// Where the detailed tiles are loaded: west, north, east, south.
uniform vec4 detailed;
float beyond(vec2 p){
    vec2 out_by=max(detailed.xy-p,p-detailed.zw);
    return max(out_by.x,out_by.y);
}
void vertex(){
    ground=VERTEX;
    // These samples are too far apart to follow a rock face. Next to the
    // detailed tiles use the lowest ground nearby, and dip below their edge.
    float away=beyond(ground.xz);
    float y=mix(UV.x,ground.y,smoothstep(8.,56.,away));
    VERTEX.y=max(0.,y)-.25-8.*(1.-smoothstep(-24.,0.,away));
}
void fragment(){
    vec2 p=ground.xz;
    if(beyond(p)<-24.)discard;
    vec3 detail=texture(strata,p*.015).rgb;
    vec3 grove=texture(strata,p*.0018).rgb;
    float h=ground.y+.24*(detail.g-.5);
    vec3 sea=mix(vec3(.059,.236,.325),vec3(.097,.56,.52),smoothstep(-6.,-1.,h));
    sea=mix(sea,vec3(.58,.70,.56),smoothstep(-1.5,0.,h));
    vec3 eye=normalize(CAMERA_POSITION_WORLD-vec3(p.x,0.,p.y));
    float sheen=pow(1.-clamp(eye.y,0.,1.),3.);
    float glint=pow(max(dot(eye,normalize(vec3(.61,.05,.79))),0.),18.);
    vec3 swell=texture(strata,p*vec2(.054,.023)-vec2(.029,-.009)*TIME*.48).rgb;
    sea=mix(sea,vec3(.49,.654,.714),sheen*(.39+.34*swell.r));
    sea=mix(sea,vec3(1.,.747,.467),glint*(.16+.37*swell.g));
    float light=.36*(detail.r-.5)+.83*(grove.g-.5)+.028*h;
    vec3 woods=mix(vec3(.10,.26,.20),vec3(.51,.58,.29),clamp(light,0.,1.));
    vec3 canopy_tint=texture(strata,p*.084).rgb;
    woods*=.8+.42*canopy_tint.g;
    vec3 sand=vec3(.78,.58,.33)*(.74+.48*detail.r);
    vec3 land=mix(sand,woods,smoothstep(.8,1.9,h));
    // Match the shade of the inner woodland at the detailed tile boundary.
    float edge=smoothstep(155.,360.,distance(CAMERA_POSITION_WORLD.xz,p));
    vec3 shade=mix(vec3(.35,.25,.16),vec3(.12,.17,.12),smoothstep(.6,2.,h));
    land=mix(shade*(.6+.85*canopy_tint.g),land,edge);
    vec3 c=mix(sea,land,smoothstep(-.12,.18,h));
    ALBEDO=OUTPUT_IS_SRGB?c:pow(c,vec3(2.2));
}
