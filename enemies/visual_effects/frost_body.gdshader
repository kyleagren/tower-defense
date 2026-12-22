shader_type spatial;
render_mode blend_mix, cull_back, depth_draw_never, shadows_disabled;

// Drawn as a material_overlay on a chilled enemy: patches of frost, thickest where the surface turns
// away from the camera. Sampled in each mesh's own space, so the frost stays put as the enemy walks.
uniform sampler2D noise : repeat_enable, filter_linear;
uniform vec4 frost_color : source_color = vec4(0.85, 0.95, 1.0, 1.0);
uniform float coverage : hint_range(0.0, 1.0) = 0.55;
uniform float edge = 0.12;
uniform float opacity : hint_range(0.0, 1.0) = 0.85;
uniform float rim_strength = 0.7;
uniform float glow = 0.15;
uniform float noise_scale = 1.2;
// Pushes the overlay just off the surface it covers, so it never fights that surface for depth.
uniform float grow = 0.012;

varying vec3 local_position;

void vertex() {
    local_position = VERTEX;
    VERTEX += NORMAL * grow;
}

void fragment() {
    vec2 uv = vec2(local_position.x + local_position.z, local_position.y) * noise_scale;
    float n = texture(noise, uv).r * 0.7 + texture(noise, uv * 3.1 + vec2(0.37)).r * 0.3;
    float patches = smoothstep(1.0 - coverage, 1.0 - coverage + edge, n);
    float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.0) * rim_strength;

    ALBEDO = frost_color.rgb;
    EMISSION = frost_color.rgb * glow;
    ROUGHNESS = 0.4;
    ALPHA = clamp(max(patches, rim), 0.0, 1.0) * opacity;
}
