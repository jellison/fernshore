shader_type spatial;
render_mode unshaded;
global uniform vec3 evening;
#include "res://World/Woodland.gdshaderinc"
// One draw covers many rocks. Each instance carries its own stain, lichen
// cover, pattern offset and brightness so equal shapes don't look alike.
varying vec3 place;
varying vec3 normal;
varying vec3 spot;
varying vec3 side;
varying vec2 rim;
varying float lift;
varying flat vec4 own;
void vertex(){
    // Instances are stretched unevenly. Undo that for normals and measure the
    // surface pattern in metres so it keeps its size on a large boulder.
    vec3 size=vec3(length(MODEL_MATRIX[0].xyz),length(MODEL_MATRIX[1].xyz),length(MODEL_MATRIX[2].xyz));
    place=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    side=normalize(NORMAL/size);
    normal=normalize(mat3(MODEL_MATRIX)*(NORMAL/(size*size)));
    own=INSTANCE_CUSTOM;
    rim=UV;
    lift=VERTEX.y*size.y;
    spot=VERTEX*size+vec3(37.,19.,53.)*own.z;
}
void fragment(){
    vec3 n=abs(side);
    vec2 uv=n.y>.62?spot.xz:n.x>n.z?spot.zy:spot.xy;
    float steep=1.-smoothstep(.5,.8,n.y);
    float sun=sunlight(canopy(place));
    // Patterns lie flat on each side of the block, so steep faces don't smear.
    vec3 broad=texture(strata,uv*.13+.31).rgb;
    vec3 patchy=texture(strata,uv*.41).rgb;
    vec3 grain=texture(strata,uv*.52).rgb;
    // Beds show as long faint streaks around the sides.
    float level=spot.y+.10*(broad.g-.5);
    float bed=texture(strata,vec2((spot.x+spot.z)*.035,level*.55)).g;

    vec3 c=COLOR.rgb*mix(vec3(.93,.99,1.05),vec3(1.06,.985,.90),own.x)*(.88+.22*abs(own.w));
    c*=.86+.26*(broad.b-.42)+.13*(grain.g-.5);
    // Not in a face, where they would add up to layers.
    if(own.w<0.)bed=.5;
    c*=1.+steep*.34*(bed-.5);
    // Iron runs out of some beds and warms the stone below.
    float iron=smoothstep(.54,.70,broad.r*.7+.3*patchy.r+.30*(bed-.5)+.08*own.x);
    c=mix(c,c*vec3(1.08,.89,.70),iron*.42);
    // A few worn hollows, by tone alone.
    c*=1.-.13*smoothstep(.62,.68,grain.b)*smoothstep(.60,.68,patchy.r);

    // Crusts of lichen gather in some places along the upper edges. The rest
    // of the rock is bare. The fine texture only breaks up their outline.
    float colony=smoothstep(.50,.62,broad.b+.10*(patchy.r-.5)+.09*own.y);
    float crust=.60*rim.x+.66*patchy.g+.24*(grain.r-.5)+.10*normal.y;
    crust=smoothstep(.83,.86,crust)*colony;
    vec3 pale=mix(vec3(.79,.78,.66),vec3(.67,.72,.62),smoothstep(.4,.6,patchy.b))*(.88+.26*grain.g);
    c=mix(c,pale,crust*.80);

    float moss=smoothstep(.66,.74,broad.r*.6+.4*patchy.r+.24*normal.y-.10*own.x);
    c=mix(c,vec3(.35,.42,.19)*(.62+.6*grain.g),moss*.62);

    // Soil and damp climb unevenly from the ground. Small rocks dry near the top.
    float damp=1.-smoothstep(.0,.42,max(lift,rim.y*.55)-.30*(patchy.g-.4));
    c*=mix(vec3(1.),vec3(.46,.49,.49),damp*(own.w<0.?.25:1.));

    // Neighbouring faces need a clear step in value to read as split stone.
    c*=planes(normal)*(.90+.24*dot(normal,vec3(-.66,.36,-.66)))*mix(.36,1.,COLOR.a);
    c=mix(c*vec3(.74,.86,.98)+vec3(.012,.022,.046),c*vec3(1.30,1.13,.92)+vec3(.035,.018,.0),sun);
    ALBEDO=OUTPUT_IS_SRGB?c:pow(max(c,vec3(0.)),vec3(2.2));
    ALBEDO*=evening;
}
