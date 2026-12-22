// Strata packs moss, fractured stone and grit. UVs project along the sunlight
// so the color break continues from a trunk across rocks, grass and soil.
uniform sampler2D strata : filter_linear_mipmap, repeat_enable;

vec3 canopy(vec3 p){
    return texture(strata, (p.xz+p.y*vec2(.572,.293))*.094).rgb;
}
float sunlight(vec3 leaf){
    float beam=smoothstep(.48,.57,leaf.r*.82+.18*leaf.g);
    return clamp(.15+.59*beam+.37*(leaf.r-.27),0.,1.1);
}
vec3 leaf_light(vec3 c,float sun){
    return mix(c*vec3(.67,.824,.937),c*vec3(1.23,1.12,.87)+vec3(.078,.037,.004),sun)
        + vec3(.012,.022,.039)*(1.-sun);
}
float planes(vec3 normal){
    float t=dot(normal,vec3(-.572,.764,-.296));
    return .56+.206*step(-.4,t)+.234*step(.16,t)+.15*step(.71,t);
}
