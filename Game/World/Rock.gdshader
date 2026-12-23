shader_type spatial;
render_mode unshaded;
#include "res://World/Woodland.gdshaderinc"
// One draw covers many rocks. Each instance carries its own stain, lichen
// cover, pattern offset and brightness so equal shapes don't look alike.
varying vec3 place;
varying vec3 normal;
varying vec3 spot;
varying vec3 side;
varying flat vec4 own;
void vertex(){
    // Instances are stretched unevenly. Undo that for normals and measure the
    // surface pattern in metres so pits keep their size on a large boulder.
    vec3 size=vec3(length(MODEL_MATRIX[0].xyz),length(MODEL_MATRIX[1].xyz),length(MODEL_MATRIX[2].xyz));
    place=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    side=normalize(NORMAL/size);
    normal=normalize(mat3(MODEL_MATRIX)*(NORMAL/(size*size)));
    own=INSTANCE_CUSTOM;
    spot=VERTEX*size+vec3(37.,19.,53.)*own.z;
}
vec2 scatter(vec2 cell){
    vec3 p=fract(vec3(cell.xyx)*vec3(.1031,.1030,.0973));
    p+=dot(p,p.yzx+33.33);
    return fract((p.xx+p.yz)*p.zy);
}
// Distance to the nearest of one jittered dot per cell, with its own radius.
float dots(vec2 p){
    vec2 cell=floor(p),f=p-cell;
    float near=1.;
    for(int y=-1;y<=1;y++)
    for(int x=-1;x<=1;x++){
        vec2 o=vec2(float(x),float(y));
        vec2 r=scatter(cell+o);
        near=min(near,length(o+.15+.7*r-f)/(.26+.34*r.y));
    }
    return near;
}
void fragment(){
    vec3 n=abs(side);
    vec2 uv=n.y>.62?spot.xz:n.x>n.z?spot.zy:spot.xy;
    float steep=1.-smoothstep(.5,.75,n.y);
    vec3 grain=texture(strata,uv*.43).rgb;
    // Stains and growth carry on around the corners.
    vec3 broad=texture(strata,(spot.xz+spot.y*vec2(.572,-.393))*.19).rgb;
    // Thin beds follow the rock around its sides.
    float bed=texture(strata,vec2((spot.x+spot.z)*.07,spot.y*.83)).g;
    float seam=smoothstep(.06,.0,abs(fract(spot.y*3.1+.5*broad.g+.23*bed)-.5)-.015)*steep;
    float sun=sunlight(canopy(place));

    vec3 c=COLOR.rgb*mix(vec3(.94,1.,1.07),vec3(1.07,.985,.88),own.x)*(.84+.28*own.w);
    c*=.70+.36*grain.g+.24*(broad.b-.4)+.20*(bed-.45)*steep;
    c=mix(c,c*vec3(.60,.56,.56),seam*.45);
    c+=vec3(.085,.07,.045)*smoothstep(.60,.66,grain.g);
    c=mix(c,vec3(.50,.335,.215),smoothstep(.55,.68,broad.r)*.42);

    // Pits and lichen fade before they become smaller than a pixel.
    float close=1.-smoothstep(.03,.10,length(fwidth(uv)));
    if(close>0.){
        float pit=dots(uv*17.+11.);
        float worn=smoothstep(.52,.64,broad.g+.3*(grain.b-.5));
        c*=1.-.34*close*worn*smoothstep(.95,.60,pit);
        c+=.06*close*worn*smoothstep(.95,1.02,pit)*smoothstep(1.3,1.05,pit);
        float crust=dots(uv*11.7);
        float colony=smoothstep(.60-.13*own.y,.66-.13*own.y,broad.b*.7+.3*grain.r);
        float disc=smoothstep(1.,.86,crust);
        vec3 pale=mix(vec3(.80,.81,.70),vec3(.66,.74,.66),grain.b);
        pale*=.80+.28*smoothstep(.30,.72,crust);
        c=mix(c,pale,disc*colony*close*.88);
    }
    float moss=smoothstep(.70,.78,broad.r+.27*normal.y+.12*(grain.g-.6)-.13*own.x);
    c=mix(c,vec3(.36,.43,.19)*(.55+.8*grain.g),moss*.66);

    c*=planes(normal)*mix(.42,1.,COLOR.a);
    c=mix(c*vec3(.74,.86,.98)+vec3(.012,.022,.046),c*vec3(1.30,1.13,.92)+vec3(.035,.018,.0),sun);
    ALBEDO=OUTPUT_IS_SRGB?c:pow(max(c,vec3(0.)),vec3(2.2));
}
