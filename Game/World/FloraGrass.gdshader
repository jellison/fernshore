shader_type spatial;
render_mode cull_disabled, specular_disabled;

void vertex() {
    vec3 root = MODEL_MATRIX[3].xyz;
    float gust = sin(root.x * 0.86 + root.z * 0.47 + TIME * 1.8);
    float breeze = gust * 0.047 + sin(root.z * 2.7 + TIME * 2.9) * 0.024;
    VERTEX.xz += vec2(breeze, breeze * 0.6) * max(0.0, VERTEX.y);
}

void fragment() {
    // Tip color carries the shape, so thin blades catch the same light on both sides.
    vec3 sunward = (VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz;
    NORMAL = normalize(sunward + NORMAL * 0.12);
    ALBEDO = OUTPUT_IS_SRGB ? COLOR.rgb : pow(COLOR.rgb, vec3(2.2));
    ROUGHNESS = 1.0;
}
