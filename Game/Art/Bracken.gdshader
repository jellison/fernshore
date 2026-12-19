shader_type spatial;
render_mode diffuse_burley;
varying vec3 hide;
void vertex(){hide=vec3(UV,UV2.x);}
vec3 rnd(vec3 x){
    vec3 q=fract(x * vec3(.121,.113,.109));
    q+=dot(q,q.yzx+32.47);
    return fract((q.xxy+q.yxx)*q.zyx);
}
float noise3(vec3 p){
    vec3 grid=floor(p),v=fract(p);
    v=v*v*(3.-2.*v);
    return mix(mix(mix(rnd(grid).x,rnd(grid+vec3(1,0,0)).x,v.x),mix(rnd(grid+vec3(0,1,0)).x,rnd(grid+vec3(1,1,0)).x,v.x),v.y),mix(mix(rnd(grid+vec3(0,0,1)).x,rnd(grid+vec3(1,0,1)).x,v.x),mix(rnd(grid+vec3(0,1,1)).x,rnd(grid+vec3(1)).x,v.x),v.y),v.z);
}
float pebble(vec3 p){
    vec3 k=floor(p), q=fract(p)-.5;
    float best=3.;
    vec3 cell=sign(q);
    for(int i=0;i<8;i++){
        vec3 id=vec3(float(i&1),float((i>>1)&1),float((i>>2)&1))*cell;
        vec3 d=q-id-.6*(rnd(k+id)-.5);
        best=min(best,dot(d,d));
    }
    return 1.-smoothstep(.06,.46,best);
}
void fragment() {
    vec3 c=COLOR.rgb;
    vec3 base=OUTPUT_IS_SRGB?mix(c*12.92,1.055*pow(max(c,vec3(.0001)),vec3(1./2.4))-.055,step(.0031308,c)):c;
    float w=pebble(hide*47.);
    float fine=noise3(hide*27.);
    float a=(1.-smoothstep(.006,.022,length(fwidth(hide))))*.75;
    float tint=1.+.11*(fine-.5)+.18*a*(w-.56);
    ALBEDO=.802*tint*mix(base,vec3(dot(base,vec3(.2126,.7152,.0722))),.156);
    ROUGHNESS=.77+.05*(fine-.5);
    SPECULAR=.17;
}
