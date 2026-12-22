shader_type spatial;
render_mode diffuse_lambert, specular_disabled;
#include "res://World/Woodland.gdshaderinc"
uniform bool coastal=false;
varying vec3 place;
void vertex(){
    place=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
}
void fragment(){
    // Follow Fernshore's local heath, scree and meadow colors. The study's
    // fixed path has no counterpart in a procedurally generated woodland.
    vec3 flake=texture(strata,place.xz*.451).rgb;
    vec3 fleck=texture(strata,place.xz*.137).rgb;
    float sun=sunlight(canopy(place));
    float dry=smoothstep(-.052,.067,COLOR.r-COLOR.g);
    float soil=smoothstep(.56,.68,fleck.r+.20*(flake.g-.5)+.15*dry);
    vec3 grass=mix(vec3(.075,.222,.198),vec3(.497,.532,.213),
                   clamp(.19+.37*sun+.88*(fleck.r-.39)+.16*dry,0.,1.));
    grass+=vec3(.12,.094,.036)*smoothstep(.54,.59,flake.g)*fleck.r;
    vec3 earth=mix(vec3(.398,.24,.162),vec3(.839,.63,.375),
                   .17+.26*sun+.61*(fleck.r-.45)+.15*smoothstep(.58,.62,flake.g));
    earth+=vec3(.18,.16,.12)*(flake.b-.5)+vec3(.089,.057,.026)*(flake.g-.45);
    earth=mix(earth,vec3(.283,.166,.145),smoothstep(.64,.77,flake.b)*.47);
    vec3 c=mix(grass,earth,soil);
    c=mix(c,COLOR.rgb,.18);
    c=mix(c,vec3(.057,.173,.177),.51*(1.-sun)*(1.-soil));
    c+=vec3(.155,.14,.078)*smoothstep(.68,.73,flake.g)*soil;
    c=mix(c*vec3(.55,.673,.769)+vec3(0.,.023,.047),c*vec3(1.183,1.045,.92),sun);
    c*=1.15;
    if(coastal){
        // Use the same sand, wet edge and fractured pigment as the classic coast.
        float dune=1.-smoothstep(.83,1.63,place.y+.45*(fleck.r-.5));
        float wet=1.-smoothstep(.03,.33,place.y+.17*(flake.g-.5));
        vec3 sand=vec3(.78,.55,.32)+vec3(.16,.18,.15)*fleck.r;
        sand=leaf_light(mix(sand,COLOR.rgb,.25)+.18*(flake.b-.5),mix(sun,.74,.7));
        c=mix(c,sand,dune);
        c=mix(c,c*vec3(.49,.64,.71)+vec3(.023,.06,.08),wet);
    }
    ALBEDO=OUTPUT_IS_SRGB?c:pow(c,vec3(2.2));
}
