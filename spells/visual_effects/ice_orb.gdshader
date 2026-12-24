shader_type spatial;
render_mode unshaded;

// Deep blue ice shot through with bright cracks, with a cold rim.
uniform sampler2D noise : repeat_enable, filter_linear;
uniform vec4 deep_color : source_color = vec4(0.08, 0.3, 0.6, 1.0);
uniform vec4 ice_color : source_color = vec4(0.45, 0.78, 1.0, 1.0);
uniform vec4 crack_color : source_color = vec4(0.88, 0.98, 1.0, 1.0);
// Above 1 lets the level's glow bloom the cracks.
uniform float crack_boost = 1.6;
uniform float lumpiness = 0.15;

void vertex() {
    float n = texture(noise, UV * 2.0).r;
    VERTEX += NORMAL * (n - 0.5) * lumpiness;
}

void fragment() {
    float cloud = texture(noise, UV * 2.0).r;
    float n = texture(noise, UV * 3.0 + vec2(0.4, 0.1)).r;
    float crack = 1.0 - smoothstep(0.0, 0.035, abs(n - 0.5));
    float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.5);

    vec3 color = mix(deep_color.rgb, ice_color.rgb, smoothstep(0.3, 0.7, cloud));
    color = mix(color, crack_color.rgb * crack_boost, crack);

    ALBEDO = color + ice_color.rgb * rim * 0.8;
}
