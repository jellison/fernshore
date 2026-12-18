shader_type spatial;
render_mode cull_disabled, specular_disabled;
varying vec3 anchor;
void vertex(){
    anchor=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
}

float grain(vec2 p){
    vec3 v=fract(p.xyx*vec3(.1074,.1131,.0994));
    v+=dot(v,v.zxy+37.42);
    return fract((v.x+v.y)*v.z);
}

float wash(vec2 p){
    vec2 b=floor(p), t=fract(p);
    t=t*t*(3.-2.*t);
    return mix(mix(grain(b),grain(b+vec2(1,0)),t.x),
               mix(grain(b+vec2(0,1)),grain(b+vec2(1,1)),t.x),t.y);
}

void fragment(){
    // Shallow slabs of differently weathered rock. A small vertical shear
    // prevents strata on neighbouring rocks from lining up perfectly.
    vec2 p=vec2(anchor.x-.415*anchor.z, anchor.y+.18*anchor.z+.10*anchor.x);
    float stain=wash(p*1.3);
    float fracture=wash(p*vec2(3.1,6.4)+stain*.48);
    float fine=wash(vec2(anchor.x+anchor.z*.45,anchor.y-anchor.z*.25)*19.+stain);
    float fade=1.-smoothstep(10.,32.,length(VERTEX));
    float layer=p.y*.97+stain*.19+.056*fracture;
    float seam=smoothstep(.82,.99,fract(layer));
    float flecks=(.20*(fracture-.5)+.27*(fine-.5))*fade;
    vec3 color=COLOR.rgb*(1.+.32*(stain-.5)+flecks-.19*seam);
    float wet=1.-smoothstep(.01,.37,anchor.y-.1*stain);
    color*=mix(vec3(1.),vec3(.64,.73,.78),wet);
    ALBEDO=OUTPUT_IS_SRGB ? color : pow(color,vec3(2.2));
    ROUGHNESS=1.;
}
