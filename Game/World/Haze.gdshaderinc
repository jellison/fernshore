// PROTOTYPE. One haze for the distant land, its trees and the foot of the sky.
global uniform float dusk;
vec3 linear(vec3 c){ return pow(max(c,vec3(0.)),vec3(2.2)); }
float sunward(vec3 dir){ return clamp(dot(normalize(vec3(dir.x,.001,dir.z)),normalize(vec3(-.68,0.,-.88))),0.,1.); }
// Air color by distance. Near air is cool and dark, far air takes on the sky.
vec3 air(vec3 dir,float d){
    float s=pow(sunward(dir),5.);
    vec3 near=mix(vec3(.462,.612,.606),vec3(.270,.275,.385),dusk);
    vec3 mid=mix(vec3(.505,.640,.720),vec3(.400,.350,.505),dusk);
    vec3 far=mix(vec3(.775,.820,.830),vec3(.790,.560,.540),dusk);
    mid+=mix(vec3(.10,.06,.0),vec3(.30,.10,.0),dusk)*s;
    far=mix(far,mix(vec3(.945,.880,.760),vec3(1.,.690,.410),dusk),s);
    return mix(mix(near,mid,smoothstep(100.,1300.,d)),far,smoothstep(1100.,5600.,d));
}
// How much of it lies in between. Valleys hold more than summits do.
float thickness(float d,float height){
    return 1.-exp(-d/mix(1250.,2500.,smoothstep(20.,330.,height)));
}
