// The color of the sea, the same on the detailed tiles and beyond them.
vec3 sea_color(float depth,float lip,vec3 swell){
    vec3 tint=mix(vec3(.58,.70,.56),vec3(.097,.56,.52),smoothstep(-.14,1.45,lip));
    return mix(tint,vec3(.059,.236,.325),smoothstep(.87,6.4,depth+swell.r));
}
vec3 sea_light(vec3 tint,vec3 sky,float sheen,float light,vec3 swell){
    tint=mix(tint,sky,sheen*(.39+.34*swell.r));
    return mix(tint,vec3(1.,.747,.467),light*(.16+.37*swell.g));
}
