shader_type spatial;
render_mode diffuse_lambert, specular_disabled;
varying vec2 soil;

float grain(vec2 p){
    vec3 v = fract(p.xyx * vec3(.1031,.1030,.0973));
    v += dot(v,v.yzx+33.33);
    return fract((v.x+v.y)*v.z);
}

float wash(vec2 p) {
    vec2 b=floor(p);
    vec2 t=fract(p);
    t=t*t*(3.-2.*t);
    return mix(mix(grain(b),grain(b+vec2(1,0)),t.x),
               mix(grain(b+vec2(0,1)),grain(b+vec2(1,1)),t.x),t.y);
}

void vertex(){
    soil = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz;
}

void fragment(){
    // Layer broad bands of pigment, dry brush marks and wind-blown grit.
    // Derivative filtering keeps the small details stable as the camera moves.
    mat2 turn=mat2(vec2(.866,.5),vec2(-.5,.866));
    vec2 p=turn*soil;
    float size=length(fwidth(soil));
    float close=1.-smoothstep(.05,.25,size);
    float fine=1.-smoothstep(.014,.092,size);
    float wash1=wash(p*vec2(.72,1.3));
    float wash2=wash(soil*vec2(2.96,3.7)+wash1*1.7);
    float brush=wash(p*vec2(8.7,16.4)+wash2*2.);
    float smudge=wash((turn*p)*vec2(17.7,45.5)+vec2(brush,wash1)*2.);
    float grit=grain(floor(p*73.));
    float trail=smoothstep(.035,.155,COLOR.r-COLOR.g);
    float lump=(.13*(wash1-.5)+.14*(wash2-.5))*close;
    float dirt=((.155*(brush-.5)+.13*(smudge-.5))+.082*(grit-.5))*fine;
    vec3 dye=COLOR.rgb*(.941+lump+dirt);
    float verge=smoothstep(.43,.74,wash2+.25*(brush-.5));
    dye=mix(dye,dye*vec3(.72,.87,1.02), .54*verge*(1.-trail)*close);
    float loose=smoothstep(.66,.82,mix(brush,smudge,.68));
    dye=mix(dye,dye*vec3(.69,.58,.51),loose*fine*trail*.66);
    dye+=vec3(.05,.033,.019)*fine*smoothstep(.69,.84,mix(smudge,grit,.36));
    ALBEDO=OUTPUT_IS_SRGB ? dye : pow(dye,vec3(2.2));
    vec3 face=normalize(cross(dFdy(VERTEX),dFdx(VERTEX)));
    NORMAL=normalize(mix(NORMAL,face*sign(dot(NORMAL,face)),.18));
    ROUGHNESS=1.0;
}
