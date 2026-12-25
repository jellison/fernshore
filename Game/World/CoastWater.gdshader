shader_type spatial;
render_mode unshaded, cull_disabled;
global uniform vec3 evening;
global uniform float dusk;
#include "res://World/Woodland.gdshaderinc"
uniform sampler2D sea_floor : filter_linear, repeat_disable;
uniform float span=256.0;
uniform vec2 tile_center=vec2(0.0);
uniform bool tiled=false;
varying vec3 surface_point;

void vertex(){
    surface_point=(MODEL_MATRIX * vec4(VERTEX,1.)).xyz;
}
void fragment(){
    vec2 p=surface_point.xz;
    vec2 u=(p-tile_center+span*.5+.5)/(span+1.);
    float depth=-texture(sea_floor,u).r;
    if(!tiled) depth=mix(depth,18.,smoothstep(span*.5-2.,span*.5+9.,max(abs(p.x),abs(p.y))));
    vec3 eye=normalize(CAMERA_POSITION_WORLD-surface_point);
    float sheen=pow(1.-clamp(eye.y,0.,1.),3.);
    float light=pow(max(dot(eye,normalize(vec3(.61,.05,.79))),0.),18.);
    vec2 drift=vec2(TIME*.029,-TIME*.009);
    // Pull the fractured stone texture into long brush strokes across the
    // swell. Mipmaps fade the short glints as the viewing angle flattens.
    vec3 swell=texture(strata,p*vec2(.054,.023)-drift*.48).rgb;
    vec3 ripples=texture(strata,p*vec2(.37,.072)+drift+vec2(swell.g*.042,0.)).rgb;
    float crest=ripples.g+.41*(swell.r-.5);
    float lip=depth+.21*(swell.r-.5)+.105*(ripples.g-.5)+.044*sin(p.y*1.5+TIME*1.21);
    vec3 tint=mix(vec3(.58,.70,.56),vec3(.097,.56,.52),smoothstep(-.14,1.45,lip));
    tint=mix(tint,vec3(.059,.236,.325),smoothstep(.87,6.4,depth+swell.r));
    tint=mix(tint,vec3(.49,.654,.714),sheen*(.39+.34*swell.r));
    tint=mix(tint,vec3(1.,.747,.467),light*(.16+.37*swell.g));
    float fade=1.-smoothstep(35.,119.,length(VERTEX));
    tint+=fade*(.25*(swell.r-.5)+.063*smoothstep(.55,.58,crest)-.054*step(crest,.41));
    float glitter=smoothstep(.67,.725,crest+.089*light);
    tint=mix(tint,mix(vec3(.68,.895,.875),vec3(1.,.93,.7),light),glitter*fade*(.47+.52*light));
    float foam=1.-smoothstep(.04,.117,abs(lip-.12));
    float lace=1.-smoothstep(.019,.051,abs(lip-.36-.068*sin(TIME*1.33)));
    tint=mix(tint,vec3(.92,.97,.834),max(foam*(.52+.47*ripples.g),lace*smoothstep(.41,.62,crest))*fade);
    ALBEDO=OUTPUT_IS_SRGB?tint:pow(max(tint,vec3(0.)),vec3(2.2));
    ALBEDO*=mix(evening,vec3(1.05,.72,.80),dusk*sheen*.7);
}
