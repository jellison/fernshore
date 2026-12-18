shader_type spatial;
render_mode cull_disabled, specular_disabled;

// The same coastal breeze as the ground cover, with stiffer upper stems.
void vertex() {
    vec3 root = MODEL_MATRIX[3].xyz;
    float gust = sin(root.x * .86 + root.z * .47 + TIME * 1.8);
    float wind = gust * .047 + sin(root.z * 2.7 + TIME * 2.9) * .024;
    VERTEX.xz += vec2(1.0, .6) * wind * smoothstep(0., 1.4, VERTEX.y);
}

void fragment() {
    vec3 up = (VIEW_MATRIX * vec4(0., 1., 0., 0.)).xyz;
    NORMAL = normalize(.62 * up + .38 * NORMAL);
    ALBEDO = OUTPUT_IS_SRGB ? COLOR.rgb : pow(COLOR.rgb, vec3(2.2));
    ROUGHNESS = 1.;
}
