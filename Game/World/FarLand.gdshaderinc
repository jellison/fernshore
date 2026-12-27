// The ground beyond the detailed tiles. See FarLand.cs.
#include "res://World/Heath.gdshaderinc"
#include "res://World/Haze.gdshaderinc"
#include "res://World/Sea.gdshaderinc"
// Where squares of this spacing give way to coarser ones. They take on the coarser shape
// a little before that.
uniform float reach=1e9;
// Whether single trees stand here. Otherwise the ground has to show the woods.
uniform bool planted=false;
varying vec3 ground;
varying vec3 smooth_up;
varying vec4 mark;
// How far grass holds on a face, mountain, bareness, and how thick the woods are.
varying vec4 detail;
varying float hollow;
void vertex(){
    vec3 p=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    float bend=smoothstep(.83*reach,reach,distance(p.xz,CAMERA_POSITION_WORLD.xz));
    p.y=mix(p.y,CUSTOM0.x,bend);
    vec2 slope=mix(-NORMAL.xz/max(NORMAL.y,.05),CUSTOM0.yz,bend);
    smooth_up=vec3(-slope.x,1.,-slope.y);
    ground=p;
    mark=COLOR;
    detail=vec4(UV,UV2);
    hollow=CUSTOM0.w;
    VERTEX.y=max(0.,p.y)-MODEL_MATRIX[3].y;
    NORMAL=normalize(smooth_up);
}
void paint(vec3 at,vec3 rough_up,vec4 tint,vec4 cover,vec3 eye,inout vec3 color,inout vec3 glow,inout vec4 fog){
    float d=distance(at,eye);
    vec3 up=normalize(rough_up),stone=vec3(0.),c=vec3(0.);
    float dry=smoothstep(-.12,.10,at.y);
    if(dry>0.){
        c=ground_cover(at,up,dFdx(at),dFdy(at),cover.xy,vec2(cover.z,0.),tint,d,stone);
        // It is darker between trees than in the open.
        c*=mix(vec3(1.),vec3(.66,.71,.80),clamp(cover.w*1.2,0.,1.)*smoothstep(110.,420.,d));
        // Where no single trees stand, the ground has the color of their crowns. They
        // thin out at the same distance. See FarTrees.gdshader.
        float woods=cover.w*(planted?smoothstep(1450.,2050.,d):1.);
        if(woods>0.){
            vec3 broad=texture(strata,at.xz*.0063+at.y*vec2(.004,.002)).rgb,fine=texture(strata,at.xz*.041+at.y*vec2(.013,.021)).rgb;
            float share=.92*smoothstep(.02,.80,woods+.34*(fine.g-.5)+.16*(broad.r-.5));
            vec3 crowns=mix(vec3(.10,.235,.195),vec3(.25,.37,.215),clamp(.30+.7*(fine.g-.45)+.8*(broad.g-.5),0.,1.));
            crowns*=mix(.72,1.12,planes(up));
            c*=1.-share;
            stone=mix(stone,crowns,share);
        }
    }
    if(dry<1.){
        // The sea as the detailed tiles show it. Farther out it takes on the sky's light.
        vec3 look=(eye-at)/d;
        float sheen=pow(1.-clamp(look.y,0.,1.),3.),light=pow(max(dot(look,normalize(vec3(.61,.05,.79))),0.),18.);
        vec3 swell=texture(strata,at.xz*vec2(.054,.023)-vec2(.029,-.009)*TIME*.48).rgb;
        vec3 sea=sea_color(-at.y,-at.y+.21*(swell.r-.5),swell);
        sea=mix(sea_light(sea,vec3(.49,.654,.714),sheen,light,swell),
                sea_light(sea,air(-look,4200.),sheen,light,swell),smoothstep(120.,1500.,d));
        c*=dry;
        stone=mix(sea,stone,dry);
    }
    color=OUTPUT_IS_SRGB?c:linear(c);
    glow=OUTPUT_IS_SRGB?stone:linear(stone);
    fog=veil(eye,at);
    fog.rgb=linear(fog.rgb);
}
