shader_type spatial;
render_mode unshaded, fog_disabled, cull_disabled, shadows_disabled;
// Trees beyond the detailed tiles, turned to the eye. See FarTrees.cs.
#include "res://World/Woodland.gdshaderinc"
#include "res://World/Haze.gdshaderinc"
#include "res://World/FarTiles.gdshaderinc"
uniform bool among_tiles=false;
varying vec3 place;
varying vec3 facing;
varying vec3 tint;
varying float bark;
// Dark color, bright color, height and width of every kind. See CreateLibrary and
// FloraShape.
const vec3 DARK[5]={vec3(.086,.235,.220),vec3(.078,.200,.220),vec3(.129,.239,.216),vec3(.090,.239,.216),vec3(.149,.243,.192)};
const vec3 BRIGHT[5]={vec3(.278,.455,.282),vec3(.224,.392,.286),vec3(.396,.475,.251),vec3(.369,.522,.243),vec3(.612,.592,.290)};
const vec2 SHAPE[5]={vec2(1.80,9.7),vec2(1.68,11.8),vec2(1.57,7.8),vec2(3.9,10.2),vec2(3.9,10.2)};
void vertex(){
    vec3 root=MODEL_MATRIX[3].xyz;
    float size=length(MODEL_MATRIX[1].xyz);
    int kind=int(INSTANCE_CUSTOM.x+.5);
    // Across, up, shade and turn. See TreeOf.
    vec4 corner=kind<3?vec4(VERTEX.xy,UV):CUSTOM0;
    float d=distance(root.xz,CAMERA_POSITION_WORLD.xz);
    // Farther out the ground alone shows the woods.
    float here=1.-smoothstep(1500.+400.*INSTANCE_CUSTOM.z,1640.+400.*INSTANCE_CUSTOM.z,d);
    if(among_tiles && tile_at(root.xz).g>.5)here=0.;
    vec3 right=normalize(vec3(INV_VIEW_MATRIX[0].x,0.,INV_VIEW_MATRIX[0].z));
    vec3 back=vec3(-right.z,0.,right.x);
    vec3 up=normalize(vec3(0.,1.,0.)+.35*INV_VIEW_MATRIX[1].xyz);
    // No two trees next to each other lean the same way.
    float lean=.05*sin(INSTANCE_CUSTOM.y*3.)*corner.y;
    // Thin trees would flicker once they are narrower than a pixel or two.
    vec2 shape=SHAPE[kind]*vec2(1.+.35*smoothstep(700.,1300.,d),1.);
    // A mirrored tree is another tree.
    float side=INSTANCE_CUSTOM.y>3.1416?-1.:1.;
    place=root+(right*(corner.x*side+lean)*shape.x+up*corner.y*shape.y)*size*here;
    float turn=corner.w*side;
    facing=normalize(right*turn*.85+vec3(0.,.55,0.)+back*.45);
    tint=mix(DARK[kind],BRIGHT[kind],corner.z);
    bark=kind<3?UV2.x:UV2.y;
    // Place is in the world already.
    POSITION=PROJECTION_MATRIX*VIEW_MATRIX*vec4(place,1.);
}
void fragment(){
    float sun=sunlight(canopy(place));
    // The middle of a pixel can lie outside a thin triangle that only grazes it.
    vec3 c=leaf_light(clamp(tint,.05,.62)*planes(normalize(facing))*.93,sun);
    c=mix(c,vec3(.30,.21,.17)*(.55+.6*sun),clamp(bark,0.,1.));
    vec4 air_here=veil(CAMERA_POSITION_WORLD,place);
    vec3 shown=mix(linear(c),linear(air_here.rgb),air_here.a);
    ALBEDO=OUTPUT_IS_SRGB?pow(shown,vec3(1./2.2)):shown;
}
