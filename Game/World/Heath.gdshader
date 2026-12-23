shader_type spatial;
render_mode diffuse_lambert, specular_disabled;
#include "res://World/Woodland.gdshaderinc"
uniform bool coastal=false;
varying vec3 place;
varying vec3 slope;
void vertex(){
    place=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    slope=NORMAL;
}
float chance(vec2 p){
    vec3 q=fract(vec3(p.xyx)*.1031);
    q+=dot(q,q.yzx+33.33);
    return fract((q.x+q.y)*q.z);
}
// Bedded sandstone, the same as the loose rocks. A face is far steeper than the
// ground map can follow, so everything here is measured along and up the face.
vec3 bedrock(vec3 p,vec3 n,float sun,float bend){
    vec2 uv=abs(n.x)>abs(n.z)?p.zy:p.xy;
    vec3 broad=texture(strata,uv*vec2(.075,.11)).rgb;
    vec3 grain=texture(strata,uv*.43).rgb;
    // Uneven beds that dip a little and wander along the face.
    float level=p.y*1.12+dot(p.xz,vec2(.045,-.03))+1.1*(broad.g-.5)+.23*sin(p.y*2.1);
    float bed=floor(level),up=level-bed;
    float hard=chance(vec2(bed,7.));
    // Each bed breaks into blocks of its own width.
    float width=mix(1.3,3.1,chance(vec2(bed,3.)));
    float along=uv.x/width+chance(vec2(bed,11.))*9.+.35*(grain.r-.5);
    float block=floor(along),across=along-block;
    float own=chance(vec2(block,bed));
    float near=1.-smoothstep(.02,.09,length(fwidth(uv)));
    float joint=(1.-smoothstep(.0,.055,min(across,1.-across)*width))*step(.34,own);
    float seam=1.-smoothstep(.0,.13,up);
    float lip=smoothstep(.72,.95,up)*(1.-smoothstep(.97,1.,up));
    vec3 c=mix(vec3(.72,.60,.455),vec3(.80,.70,.545),own)*mix(.86,1.08,hard);
    c*=.74+.34*grain.g+.22*(broad.b-.45);
    c=mix(c,vec3(.54,.37,.235),smoothstep(.52,.66,broad.r)*.40);
    c+=vec3(.085,.07,.045)*smoothstep(.60,.66,grain.g);
    c*=1.-.40*seam*mix(.55,1.,hard)-.34*joint*mix(.4,1.,near);
    c*=1.+.13*lip;
    // Moss holds on to the ledges and runs down from the rim.
    float moss=smoothstep(.63,.80,broad.b*.55+.42*grain.r+.34*n.y+.16*lip+.22*bend);
    c=mix(c,vec3(.33,.42,.18)*(.6+.75*grain.g),moss*.72);
    c*=planes(n)*mix(.66,1.12,clamp(.5+bend,0.,1.));
    return mix(c*vec3(.74,.86,.98)+vec3(.012,.022,.046),c*vec3(1.30,1.13,.92)+vec3(.035,.018,.0),sun);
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
        // Bare rock wherever the ground is too steep to hold soil. The edge
        // follows the texture instead of the metre grid beneath it.
        vec3 up=normalize(slope);
        float bare=smoothstep(.0,.085,.775-up.y+.20*(fleck.r-.5)+.13*(flake.g-.5));
        if(bare>0.)c=mix(c,bedrock(place,up,sun,(COLOR.a-.5)*2.),bare);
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
