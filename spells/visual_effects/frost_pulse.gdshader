shader_type spatial;
render_mode unshaded, blend_mix, cull_front, depth_test_disabled, depth_draw_never, shadows_disabled;

// Draws a ring of frost onto whatever surfaces lie inside its box, so it follows slopes and dusts the
// enemies it passes over.
uniform sampler2D depth_texture : hint_depth_texture, filter_nearest;
uniform sampler2D noise : repeat_enable, filter_linear;
uniform vec4 ring_color : source_color = vec4(0.85, 0.96, 1.0, 0.9);
uniform vec4 frost_color : source_color = vec4(0.55, 0.82, 1.0, 0.45);
uniform float strength = 1.0;
// Metres each repeat of the noise covers.
uniform float scale = 3.0;
// Half the box's height.
uniform float reach = 1.5;

instance uniform float radius = 2.5;
instance uniform float progress : hint_range(0.0, 1.0) = 0.0;

void fragment() {
    float depth = texture(depth_texture, SCREEN_UV).r;

    // Nothing but sky behind it.
    if (depth <= 0.0) {
        discard;
    }

    vec4 world = INV_VIEW_MATRIX * INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, depth, 1.0);
    vec3 point = world.xyz / world.w;
    vec3 offset = point - NODE_POSITION_WORLD;
    float share = length(offset.xz) / radius;

    // Reaches the full radius halfway through, then fades where it lies.
    float spread = min(progress * 2.0, 1.0);
    float front = 1.0 - pow(1.0 - spread, 3.0);

    if (share > front || abs(offset.y) > reach) {
        discard;
    }

    float n = texture(noise, point.xz / scale).r;
    float vein = 1.0 - smoothstep(0.0, 0.06, abs(n - 0.5));
    float ring = smoothstep(front - 0.18, front, share);
    float fade = 1.0 - smoothstep(0.4, 1.0, progress);

    vec4 frost = mix(vec4(frost_color.rgb, frost_color.a * 0.4), frost_color, vein);
    vec4 color = mix(frost, ring_color, ring);

    ALBEDO = color.rgb * strength;
    ALPHA = color.a * fade;
}
