shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled;
global uniform vec3 evening;
uniform sampler2D spray : filter_linear_mipmap, repeat_disable;
void vertex(){
    vec3 p=(MODEL_MATRIX*vec4(VERTEX,1.)).xyz;
    VERTEX.xz+=UV.y*vec2(.066,.039)*sin(TIME*1.68+dot(p.xz,vec2(.62,.38)));
}
void fragment(){
    vec2 leaf=texture(spray,UV).rg;
    if(leaf.r<.47)discard;
    vec3 c=COLOR.rgb*(.285+leaf.g*.967)+vec3(.014,.026,.035);
    c+=vec3(.162,.105,.041)*smoothstep(.67,.91,leaf.g)*UV.y;
    ALBEDO=OUTPUT_IS_SRGB?c:pow(c,vec3(2.2));
    ALBEDO*=evening;
}
