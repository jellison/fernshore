shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;
varying vec3 coat;

// UVs carry undeformed coordinates, so both the feather grain and the
// fine scales around the snout stay attached to the moving skeleton.
void vertex(){
    coat=vec3(UV,UV2.x);
}

float grain(vec3 p){
    p=fract(p*vec3(.1331,.11369,.13787));
    p+=dot(p,p.zyx+19.19);
    return fract((p.x+p.y)*p.z);
}

float down(vec3 p){
    vec3 i=floor(p), u=smoothstep(vec3(0.),vec3(1.),fract(p));
    vec3 x=vec3(1.,0.,0.), y=x.zxy, z=x.yzx;
    return mix(mix(mix(grain(i),grain(i+x),u.x),mix(grain(i+y),grain(i+x+y),u.x),u.y),
               mix(mix(grain(i+z),grain(i+x+z),u.x),mix(grain(i+y+z),grain(i+1.),u.x),u.y),u.z);
}

float scale_pattern(vec3 p){
    vec3 i=floor(p), q=fract(p)-.5;
    float r=.6;
    for(int k=0;k<8;k++){
        vec3 v=sign(q)*vec3(float(k&1),float((k>>1)&1),float((k>>2)&1));
        vec3 cell=i+v;
        vec3 d=q-v-.41*(vec3(grain(cell),grain(cell+43.),grain(cell+78.))-.5);
        r=min(r,dot(d,d));
    }
    return 1.-smoothstep(.105,.416,r);
}

void fragment(){
    vec3 c=COLOR.rgb;
    vec3 base=OUTPUT_IS_SRGB?mix(c*12.92,1.055*pow(max(c,vec3(.0001)),vec3(1./2.4))-.055,step(.0031308,c)):c;
    float visible=1.-smoothstep(.003,.016,length(fwidth(coat)));
    float scales=max(smoothstep(1.39,1.55,coat.z),1.-smoothstep(.41,.58,coat.y));
    float variety=0.;
    if(visible>.001){
        vec3 p=coat*vec3(139.,138.,37.);
        p.y+=p.z*.64+sin(5.*coat.y+15.*coat.z);
        float fleck=down(p);
        if(scales>.001)fleck=mix(fleck,scale_pattern(coat*76.)-.11,scales);
        variety=visible*(fleck-.5);
    }
    ALBEDO=base*(.93+.187*variety);
    ROUGHNESS=.863-.187*scales+.043*variety;
    SPECULAR=.133+.091*scales;
}
