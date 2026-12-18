shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;
varying vec3 coat;
void vertex(){
    coat=UV2.y > .5 ? vec3(UV,UV2.x) : VERTEX;
}
// Feather grain follows local geometry through all joint rotations.
// Fade it before it can shimmer at a distance.
float grain(vec3 p){
    p=fract(p*vec3(.1331,.11369,.13787));
    p+=dot(p,p.zyx+19.19);
    return fract((p.x+p.y)*p.z);
}
void fragment(){
    vec3 p=coat*vec3(92.,93.,33.);
    p.y+=p.z*.64+sin(5.*coat.y+15.*coat.z);
    float detail=1.-smoothstep(.21,1.2,length(fwidth(p)));
    vec3 base=COLOR.rgb;
    float value=dot(base,vec3(.32,.54,.14));
    base=mix(base,value*vec3(1.01,1.,.98),.38);
    vec3 tint=OUTPUT_IS_SRGB?pow(base,vec3(.692)):base;
    float light=1.;
    if(detail>.001){
        float vane=grain(floor(p));
        float fiber=grain(floor(p*vec3(1.71,1.71,.52)));
        light+=detail*(.21*(vane-.5)+.14*(fiber-.5));
    }
    ALBEDO=tint*.847*light;
    ROUGHNESS=.874;
    SPECULAR=.14;
}
