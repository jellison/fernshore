shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

// Positions are relative to RiderSpine. Seat and neck are independent
// anchors. The lower sleeves follow the saddle as the rider leans.
uniform mat4 seat;
uniform mat3 neck;
uniform float wind;
uniform float clock;
void vertex() {
    vec3 p = VERTEX;
    float grip = smoothstep(.11,.345,-p.z)*(1.-smoothstep(.12,.31,p.y));
    float elbows = smoothstep(.175,.25,abs(p.x))*(1.-smoothstep(.105,.34,p.y))*(1.-smoothstep(-.10,.02,p.z));
    grip = max(grip,.46*elbows);
    VERTEX = mix(p,(seat*vec4(p,1.)).xyz,grip);
    NORMAL = normalize(mix(NORMAL,mat3(seat)*NORMAL,grip));
    float skull = smoothstep(.482,.522,p.y);
    vec3 pivot = vec3(.0,.48,-.061);
    VERTEX = mix(VERTEX,pivot+neck*(p-pivot),skull);
    NORMAL = normalize(mix(NORMAL,neck*NORMAL,skull));
    float hem = smoothstep(.116,.325,p.z) * wind;
    float ripple = .022*sin(15.*clock+9.*p.x)+.011*sin(23.*clock-5.*p.x);
    VERTEX.yz += hem*vec2(.134+ripple,.086+.43*ripple);
}
void fragment() {
    vec3 c = COLOR.rgb;
    ALBEDO = OUTPUT_IS_SRGB ? pow(c,vec3(.681)) : c;
    ROUGHNESS = .84;
    SPECULAR = .20;
}
