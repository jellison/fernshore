shader_type spatial;
render_mode unshaded, depth_draw_never;
uniform vec4 tint : source_color;

void fragment(){
    float edge=1.-smoothstep(.08,.42,abs(dot(normalize(NORMAL),VIEW)));
    float light=dot(normalize(NORMAL),normalize(vec3(-.52,.73,.43)));
    float grain=dot(COLOR.rgb,vec3(.21,.72,.07));
    float wash=.48+.36*grain+.15*step(-.24,light)+.11*step(.56,light);
    vec3 pale=vec3(1.,.86,.53);
    vec3 rim=OUTPUT_IS_SRGB?pale:pow(pale,vec3(2.2));
    ALBEDO=mix(tint.rgb*wash,rim,.52*edge);
    ALPHA=min(.76,tint.a*(.73+.18*grain+.47*edge));
}
