shader_type spatial;
render_mode diffuse_burley, cull_disabled;

// The mesh stores its bind-space coordinates across the UV channels. Grain
// stays on the fabric through every pose, including a full draw of the pipe.
varying vec3 cloth;
varying float surface;
void vertex(){
    cloth=vec3(UV.x,1.0-UV.y,UV2.x);
    surface=1.0-UV2.y;
}
float hash3(vec3 p){
    p=fract(p*vec3(.113,.107,.101));
    p+=dot(p,p.zxy+23.67);
    return fract((p.x+p.y)*p.z);
}
float mottling(vec3 p){
    vec3 q=floor(p),w=fract(p);
    w=w*w*(3.0-2.0*w);
    float a=mix(hash3(q),hash3(q+vec3(1,0,0)),w.x);
    float b=mix(hash3(q+vec3(0,1,0)),hash3(q+vec3(1,1,0)),w.x);
    float c=mix(hash3(q+vec3(0,0,1)),hash3(q+vec3(1,0,1)),w.x);
    float d=mix(hash3(q+vec3(0,1,1)),hash3(q+vec3(1)),w.x);
    return mix(mix(a,b,w.y),mix(c,d,w.y),w.z)-.5;
}
void fragment(){
    vec3 c=COLOR.rgb;
    vec3 dye=OUTPUT_IS_SRGB?mix(12.92*c,1.055*pow(max(c,vec3(.0001)),vec3(1./2.4))-.055,step(.0031308,c)):c;
    float wool=1.-step(.12,abs(surface-.50));
    float leather=1.-step(.09,abs(surface-.20));
    float bronze=step(.925,surface);
    float fiber=1.-smoothstep(.0018,.009,length(fwidth(cloth)));
    vec2 weft=vec2(cloth.x+.55*cloth.z,cloth.y+.36*cloth.z);
    float twill=sin(dot(weft,vec2(997.,398.)))*cos(dot(weft,vec2(-415.,1100.)));
    float grain=mottling(cloth*43.);
    float fleck=hash3(floor(cloth*240.))-.5;
    float tint=1.+(.045+.094*leather+.089*wool)*grain+
               fiber*((.037+.13*leather)*fleck+.074*wool*twill);
    ALBEDO=dye*tint;
    ROUGHNESS=.73+.18*wool-.075*leather-.36*bronze+.06*grain;
    SPECULAR=.18+.11*leather+.24*bronze;
    METALLIC=.55*bronze;
    if(!FRONT_FACING)NORMAL=-NORMAL;
}
