shader_type spatial;
render_mode unshaded, fog_disabled, cull_disabled;
#include "res://World/Woodland.gdshaderinc"
#include "res://World/Haze.gdshaderinc"
// PROTOTYPE. One flat, eye-facing silhouette for each tree.
uniform vec4 detailed;
uniform vec2 eye_at;
uniform float ranges[5];
uniform float tree_line=165.;
uniform float snow_line=225.;
uniform bool woody=false;
varying vec3 place;
varying float across;
void vertex(){
    vec3 root=VERTEX;
    float d=distance(root.xz,eye_at);
    vec2 out_by=max(detailed.xy-root.xz,root.xz-detailed.zw);
    float here=step(0.,max(out_by.x,out_by.y));
    // Some give way before the coarser square, then all.
    if(!woody)here*=1.-step(.62,UV2.x)*smoothstep(760.,985.,d);
    here*=1.-smoothstep(1500.+400.*UV2.x,1640.+400.*UV2.x,d);
    vec3 right=normalize(vec3(INV_VIEW_MATRIX[0].x,0.,INV_VIEW_MATRIX[0].z));
    vec3 up=normalize(vec3(0.,1.,0.)+.35*INV_VIEW_MATRIX[1].xyz);
    VERTEX=root+(right*UV.x*(1.+.45*smoothstep(700.,1300.,d))+up*UV.y)*here;
    place=VERTEX;
    across=UV.x;
}
void fragment(){
    vec3 eye=CAMERA_POSITION_WORLD-place;
    float d=length(eye);
    float sun=sunlight(canopy(place*.6));
    float side=clamp(.5+.22*across*sign(dot(INV_VIEW_MATRIX[0].xyz,vec3(-.72,0.,-.46))),0.,1.);
    float day=clamp(.18+.55*side+.45*(sun-.4),0.,1.);
    vec3 c=COLOR.rgb*mix(mix(vec3(.62,.80,.90),vec3(.42,.42,.62),dusk),mix(vec3(1.22,1.12,.86),vec3(1.05,.70,.50),dusk),day)*(.72+.45*COLOR.a);
    c+=vec3(.010,.020,.036);
    vec3 shown=mix(linear(c),linear(air(-eye/d,d)),thickness(d,place.y));
    ALBEDO=OUTPUT_IS_SRGB?pow(shown,vec3(1./2.2)):shown;
}
