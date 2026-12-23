shader_type spatial;
render_mode diffuse_lambert, specular_disabled;
#include "res://World/Woodland.gdshaderinc"
uniform bool coastal=false;
varying vec3 place;
varying vec3 slope;
// Set on the split stone of a face: 1, and the shade in its corners. See FaceBeds.cs.
varying vec2 split;
void vertex(){
    place=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    slope=NORMAL;
    split=UV;
}
float chance(vec2 p){
    vec3 q=fract(vec3(p.xyx)*.1031);
    q+=dot(q,q.yzx+33.33);
    return fract((q.x+q.y)*q.z);
}
// The same stone as the loose rocks in Rock.gdshader, so that slabs belong to
// the face they stand in. A face is far steeper than the ground map can follow,
// so the pattern is measured along and up it.
vec3 bedrock(vec3 p,vec3 n,float sun,float bend,float cut){
    vec2 uv=abs(n.x)>abs(n.z)?p.zy:p.xy;
    vec3 fold=texture(strata,uv*vec2(.047,.061)+.17).rgb;
    vec3 broad=texture(strata,uv*.13+.31).rgb;
    vec3 patchy=texture(strata,uv*.41).rgb;
    vec3 grain=texture(strata,uv*.52).rgb;
    float level=p.y+dot(p.xz,vec2(.06,-.04))+.35*(broad.g-.5);
    float bed=texture(strata,vec2((p.x+p.z)*.035,level*.55)).g;

    // Split stone. Thick beds break into blocks, and most blocks break again
    // along a slant. Every piece is one flat plane that leans its own way.
    float rows=(p.y+dot(p.xz,vec2(.10,-.07))+.8*(fold.b-.5))/1.9;
    float row=floor(rows),up=rows-row;
    float width=mix(2.2,4.6,chance(vec2(row,3.)));
    float along=uv.x/width+chance(vec2(row,11.))*9.+.22*(up-.5)*(chance(vec2(row,5.))-.5)*4.;
    float block=floor(along),across=along-block;
    float slant=chance(vec2(block,row+17.));
    float half_of=step(.3,slant)*step(up,slant>.65?across*1.15:1.1-across*1.15);
    vec2 piece=vec2(block*2.+half_of,row);
    vec3 lean=vec3(chance(piece),chance(piece+31.),chance(piece+67.))-.5;
    vec3 tilt=normalize(n+lean*vec3(1.25,.8,1.25));

    vec3 c=mix(vec3(.64,.60,.535),vec3(.75,.635,.485),smoothstep(.36,.56,fold.g+.35*(broad.g-.5)));
    // Real blocks need no painted ones.
    tilt=normalize(mix(tilt,n,cut));
    c*=mix(.93+.17*chance(piece+7.),1.02,cut);
    c*=.86+.26*(broad.b-.42)+.13*(grain.g-.5);
    c*=1.+.34*(bed-.5);
    float iron=smoothstep(.54,.70,broad.r*.7+.3*patchy.r+.30*(bed-.5));
    c=mix(c,c*vec3(1.08,.89,.70),iron*.42);
    c*=1.-.13*smoothstep(.62,.68,grain.b)*smoothstep(.60,.68,patchy.r);
    // The bottom of a bed is worn back in some places and shaded by the next.
    c*=1.-.34*(1.-smoothstep(.0,.13,up))*smoothstep(.35,.62,chance(vec2(block,row+41.)))*(1.-cut);

    float colony=smoothstep(.54,.64,broad.b+.10*(patchy.r-.5));
    float crust=smoothstep(.83,.86,.60*(.55+.4*bend)+.66*patchy.g+.24*(grain.r-.5))*colony;
    c=mix(c,vec3(.74,.75,.64)*(.88+.26*grain.g),crust*.80);
    // Moss creeps over the rim and down the gentler parts.
    float moss=smoothstep(.66,.76,broad.r*.6+.4*patchy.r+.30*n.y+.30*bend-.08);
    c=mix(c,vec3(.35,.42,.19)*(.62+.6*grain.g),moss*.66);
    // Soil and damp gather along the foot.
    c*=mix(vec3(1.),vec3(.46,.49,.49),smoothstep(.12,.60,-bend+.30*(patchy.g-.4)));

    // Many small sides stand next to each other here. Keep their steps in value low.
    c*=mix(planes(tilt),.93,.30*cut)*(.90+.24*dot(tilt,vec3(-.66,.36,-.66)));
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
    float bare=0.;
    vec3 stone=vec3(0.);
    if(coastal){
        // Bare rock wherever the ground is too steep to hold soil. The edge
        // follows the texture instead of the metre grid beneath it.
        vec3 up=normalize(slope);
        bare=smoothstep(.0,.085,.775-up.y+.20*(fleck.r-.5)+.13*(flake.g-.5));
        // Soil and moss gather on some ledges. Others are swept clean.
        float swept=smoothstep(.50,.58,fleck.g+.25*(flake.r-.5));
        bare=mix(bare,max(bare,swept),split.x);
        if(bare>0.)stone=bedrock(place,up,sun,(COLOR.a-.5)*2.,split.x)*mix(1.,split.y,split.x);
        // Use the same sand, wet edge and fractured pigment as the classic coast.
        float dune=1.-smoothstep(.83,1.63,place.y+.45*(fleck.r-.5));
        float wet=1.-smoothstep(.03,.33,place.y+.17*(flake.g-.5));
        vec3 sand=vec3(.78,.55,.32)+vec3(.16,.18,.15)*fleck.r;
        sand=leaf_light(mix(sand,COLOR.rgb,.25)+.18*(flake.b-.5),mix(sun,.74,.7));
        c=mix(c,sand,dune);
        c=mix(c,c*vec3(.49,.64,.71)+vec3(.023,.06,.08),wet);
        // Loose rocks are not lit by the engine, so the bare share isn't either.
        c*=1.-bare;
        stone*=bare;
        EMISSION=OUTPUT_IS_SRGB?stone:pow(stone,vec3(2.2));
    }
    ALBEDO=OUTPUT_IS_SRGB?c:pow(c,vec3(2.2));
}
