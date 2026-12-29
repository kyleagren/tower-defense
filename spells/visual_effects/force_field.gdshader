shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;

// A faint dome, brighter at its silhouette and wherever it meets the ground or a body.
uniform sampler2D depth_texture : hint_depth_texture, filter_nearest;
uniform sampler2D noise : repeat_enable, filter_linear;
uniform vec4 field_color : source_color = vec4(0.6, 0.25, 1.0, 1.0);
uniform vec4 bright_color : source_color = vec4(0.85, 0.65, 1.0, 1.0);
uniform float strength = 1.6;
uniform float base_alpha = 0.04;
// Metres in front of a surface where the glow starts.
uniform float edge_width = 0.35;
// Radians the ripple covers each second.
uniform float ripple_speed = 3.5;
uniform float ripple_time = 0.7;
uniform float flash_alpha = 0.3;

instance uniform float charge : hint_range(0.0, 1.0) = 1.0;
instance uniform float burst : hint_range(0.0, 1.0) = 0.0;
instance uniform float flash : hint_range(0.0, 1.0) = 0.0;
instance uniform float ripple_age = 100.0;

void fragment() {
    vec3 world = (INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
    vec3 direction = normalize(world - NODE_POSITION_WORLD);

    // Sky has no surface to glow against.
    float depth = texture(depth_texture, SCREEN_UV).r;
    float edge = 0.0;

    if (depth > 0.0) {
        vec4 surface = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, depth, 1.0);
        edge = 1.0 - smoothstep(0.0, edge_width, VERTEX.z - surface.z / surface.w);
    }

    float rim = pow(1.0 - abs(dot(normalize(NORMAL), normalize(VIEW))), 3.0);

    // textureLod, since the angle's jump at the back of the dome would otherwise draw a seam.
    vec2 uv = vec2(atan(direction.z, direction.x) / TAU * 4.0, direction.y * 1.3);
    float n = textureLod(noise, uv + vec2(0.0, TIME * 0.05), 0.0).r;
    float crackle = 1.0 - smoothstep(0.0, 0.025, abs(n - 0.5));

    // Rolls from the crown down to the ground.
    float angle = acos(clamp(direction.y, -1.0, 1.0));
    float ripple = 1.0 - smoothstep(0.0, 0.18, abs(angle - ripple_age * ripple_speed));
    ripple *= 1.0 - smoothstep(0.0, ripple_time, ripple_age);

    // Breaks up through the noise as it bursts.
    if (n < burst * 0.9) {
        discard;
    }

    float glow = max(edge * 0.7, rim * 0.3) + crackle * 0.12;
    float alpha = (base_alpha + glow * (1.0 + flash)) * mix(0.35, 1.0, charge) + ripple * 0.7 + flash * flash_alpha;
    alpha = max(alpha, 0.5 * sin(burst * PI));

    ALBEDO = mix(field_color.rgb, bright_color.rgb, clamp(edge + ripple + crackle * 0.5 + flash * 0.4, 0.0, 1.0)) * strength;
    ALPHA = clamp(alpha, 0.0, 1.0) * (1.0 - burst);
}
