// The air between the eye and everything far away. The distant ground, its trees and the
// foot of the sky all take it from here, so none of them shows where it ends. Haze.cs
// gives the engine the same air for what stands on the detailed tiles.
vec3 linear(vec3 c){ return pow(max(c,vec3(0.)),vec3(2.2)); }
float sunward(vec3 dir){ return clamp(dot(normalize(vec3(dir.x,.001,dir.z)),normalize(vec3(-.68,0.,-.88))),0.,1.); }
// Near air is cool and dark, far air takes on the colors of the sky.
vec3 air(vec3 dir,float d){
    float s=pow(sunward(dir),5.);
    vec3 mid=vec3(.505,.640,.720)+vec3(.10,.06,.0)*s;
    vec3 far=mix(vec3(.775,.820,.830),vec3(.945,.880,.760),s);
    return mix(mix(vec3(.462,.612,.606),mid,smoothstep(150.,1300.,d)),far,smoothstep(1100.,5600.,d));
}
// How far one can see at a height. Valleys hold more haze than summits do.
float clear_air(float height){ return mix(1250.,2500.,smoothstep(20.,330.,height)); }
// How much of what lies this far away is haze. Close by only the height of the eye counts,
// as it does for the engine.
float haze(float d,float eye,float height){
    return 1.-exp(-d/clear_air(mix(eye,height,smoothstep(150.,900.,d))));
}
// Nothing is drawn beyond this, so all of it is gone a little earlier.
const float FARTHEST=6200.;
vec4 veil(vec3 eye,vec3 place){
    vec3 to=place-eye;
    float d=length(to);
    float gone=smoothstep(.78*FARTHEST,.96*FARTHEST,length(to.xz));
    return vec4(air(to/d,d),max(haze(d,eye.y,place.y),gone));
}
