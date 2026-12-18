shader_type sky;

float hash(vec2 p){
    vec3 v = fract(p.xyx*vec3(.213, .307, .103));
    v += dot(v,v.yzx+19.19);
    return fract((v.x+v.y)*v.z);
}

float hills(vec2 p){
    vec2 i=floor(p);
    vec2 f=fract(p);
    f=f*f*(3.0-2.0*f);
    return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+1.0),f.x),f.y);
}

void sky(){
    vec3 d = EYEDIR;
    float h = max(d.y,0.);
    vec3 sun = normalize(vec3(-.67,.36,-.82));
    float light = clamp(dot(d,sun),0.,1.);
    vec3 blue = mix(vec3(.99,.845,.68),vec3(.365,.68,.835),smoothstep(.02,.485,h));
    blue=mix(blue,vec3(.16,.417,.63),smoothstep(.44,1.,h));
    vec2 p = d.xz / (h+.105) * vec2(1.8,2.1);
    float n = .53*hills(p)+.28*hills(p*2.1+5.)+.14*hills(p*4.17)+.05*hills(p*9.);
    float cloud=smoothstep(.515,.65,n)*smoothstep(.025,.17,h);
    vec3 color=mix(blue, mix(vec3(.92,.833,.76),vec3(1.,.988,.906),smoothstep(.48,.76,n)),cloud*.87);
    color+= vec3(.22,.145,.072)*pow(light,11.)+vec3(.55,.375,.158)*pow(light,118.);
    color=mix(color,vec3(1.,.995,.892),smoothstep(.99935,.99955,light));
    COLOR=color;
}
