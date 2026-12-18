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
    vec3 sun = normalize(vec3(-.68,.29,-.88));
    float light = clamp(dot(d,sun),0.,1.);
    vec3 blue = mix(vec3(.86,.844,.78),vec3(.45,.591,.681),smoothstep(.02,.485,h));
    blue=mix(blue,vec3(.188,.32,.46),smoothstep(.44,1.,h));
    vec2 p = d.xz / (h+.105) * vec2(1.8,2.1);
    float n = .48*hills(p)+.27*hills(p*2.1+5.)+.14*hills(p*4.17)+.07*hills(p*9.)+.04*hills(p*19.);
    float cloud=smoothstep(.41,.66,n)*smoothstep(.025,.17,h);
    vec3 color=mix(blue, mix(vec3(.63,.683,.699),vec3(.975,.936,.837),smoothstep(.48,.76,n)),cloud*.87);
    color+= vec3(.14,.118,.084)*pow(light,11.)+vec3(.18,.114,.019)*pow(light,118.);
    color=mix(color,vec3(1.0,1.0,.977),smoothstep(.99921,.99939,light));
    COLOR=color;
}
