shader_type spatial;
render_mode unshaded, cull_front, shadows_disabled;
uniform float weight=.035;
void vertex(){
 VERTEX+=NORMAL*(weight*UV2.x);
}
void fragment(){
 ALBEDO=OUTPUT_IS_SRGB?vec3(.067,.044,.086):vec3(.0056,.0034,.0082);
}
