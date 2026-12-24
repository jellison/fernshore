shader_type spatial;
render_mode unshaded, cull_disabled;
global uniform vec3 evening;

// Corner pigment is linear in the GLB. Match the three planes of light on
// Finch, preserving the deep trim even against a sunlit ridge.
void fragment() {
    vec3 base = pow(max(COLOR.rgb, vec3(0.)), vec3(.454545));
    vec3 n = normalize(NORMAL);
    if (dot(n,VIEW)<0.) n=-n;
    float key=dot(n,normalize(vec3(-.47,.79,.56)));
    float back=dot(n,normalize(vec3(-.54,.72,-.4)));
    float soft=smoothstep(-.38,.58,key);
    vec3 lit=base*mix(vec3(.56,.5,.62),vec3(.97,.90,.93),soft);
    lit+=base*(.09*smoothstep(-.18,-.14,key)+.092*smoothstep(.53,.57,key));
    lit+=vec3(.11,.055,.017)*smoothstep(.86,.89,key);
    float edge=1.-max(dot(n,VIEW),0.);
    lit=mix(lit,vec3(1.,.79,.40),.45*smoothstep(.45,.52,back)*edge);
    lit*=1.-.32*smoothstep(.70,.93,edge);
    ALBEDO=OUTPUT_IS_SRGB?lit:pow(max(lit,vec3(.0)),vec3(2.2));
    ALBEDO*=evening;
}
