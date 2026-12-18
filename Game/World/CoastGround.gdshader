shader_type spatial;
render_mode diffuse_lambert, specular_disabled;
varying vec2 soil;

float grain(vec2 p){
    vec3 v = fract(p.xyx * vec3(.1031,.1030,.0973));
    v += dot(v,v.yzx+33.33);
    return fract((v.x+v.y)*v.z);
}

void vertex(){
    soil = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz;
}

void fragment(){
    // Short broken dabs give the near surface a painterly texture. Fade out
    // minuscule marks before they can shimmer across distant slopes.
    vec2 p=mat2(vec2(.866,.5),vec2(-.5,.866))*soil;
    float close=1.0-smoothstep(7.0,30.0,length(VERTEX));
    vec2 cell=p*vec2(5.5,11.4);
    vec2 id=floor(cell);
    float speck=grain(id);
    vec2 jitter=vec2(grain(id+vec2(2,1)),grain(id+vec2(3,7)))-.5;
    float fleck=1.0-smoothstep(.045,.34,length(fract(cell)-.5-jitter*.42));
    float streak=grain(floor(p*vec2(2.3,4.7)))-.5;
    vec3 dye=COLOR.rgb*(1.0+(.05*streak+(speck-.5)*fleck*.20)*close);
    ALBEDO=OUTPUT_IS_SRGB ? dye : pow(dye,vec3(2.2));
    vec3 face=normalize(cross(dFdy(VERTEX),dFdx(VERTEX)));
    NORMAL=normalize(mix(NORMAL,face*sign(dot(NORMAL,face)),.32));
    ROUGHNESS=1.0;
}
