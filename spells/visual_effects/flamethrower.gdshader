shader_type spatial;
render_mode blend_add, unshaded, cull_disabled, depth_draw_never, shadows_disabled;

// Fire rushing along an open unit cylinder that runs out from the Ritual, narrow where it leaves and
// widening as it goes. The mesh's local +Y end is the Ritual's.
uniform sampler2D noise : repeat_enable, filter_linear;
uniform vec4 edge_color : source_color = vec4(0.95, 0.22, 0.02, 1.0);
uniform vec4 core_color : source_color = vec4(1.0, 0.75, 0.25, 1.0);
uniform float strength = 1.3;
// Metres per second.
uniform float flow_speed = 9.0;
// Metres of flame each repeat of the noise covers.
uniform float noise_length = 3.0;
// Whole numbers keep the seam invisible.
uniform float tongues = 2.0;
// Width at the Ritual, as a share of the full width.
uniform float nozzle = 0.15;
// This shell's share of the flame's width.
uniform float girth = 1.0;

instance uniform float flame_length = 6.0;
// How far out the fire has reached, 0 to 1.
instance uniform float front : hint_range(0.0, 1.0) = 0.0;
// How far out it has already gone out, 0 to 1.
instance uniform float tail : hint_range(0.0, 1.0) = 0.0;

varying float along;

void vertex() {
    along = 0.5 - VERTEX.y;

    float metres = along * flame_length;
    float angle = UV.x * TAU;
    float billow = sin(metres * 2.5 - TIME * 14.0 + angle * 2.0) * 0.6
        + sin(metres * 4.1 - TIME * 19.0 - angle * 3.0) * 0.4;
    float spread = mix(nozzle, 1.0, smoothstep(0.0, 0.8, along));

    VERTEX.xz *= girth * spread * (1.0 + billow * 0.18 * along);
}

void fragment() {
    float metres = along * flame_length;
    float n = texture(noise, vec2(UV.x * tongues, (metres - TIME * flow_speed) / noise_length)).r;
    float detail = texture(noise, vec2(UV.x * tongues * 2.0 + 0.3, (metres - TIME * flow_speed * 1.5) / (noise_length * 0.6))).r;
    float flame = n * 0.6 + detail * 0.5;

    // Solid near the Ritual, breaking into tongues toward the front.
    float climb = along / max(front, 0.001);
    float threshold = mix(0.15, 0.7, climb * climb);
    float body = smoothstep(threshold, threshold + 0.1, flame)
        * smoothstep(tail * 1.2 - 0.2, tail * 1.2, along);

    if (body <= 0.0 || climb > 1.0) {
        discard;
    }

    float core = smoothstep(threshold + 0.05, threshold + 0.3, flame) * (1.0 - climb * 0.7);
    // Softer where the surface turns away from the camera, so it doesn't read as a tube.
    float facing = mix(0.35, 1.0, smoothstep(0.0, 0.6, abs(dot(NORMAL, VIEW))));

    ALBEDO = mix(edge_color.rgb, core_color.rgb, core) * strength;
    ALPHA = body * facing * (1.0 - climb * 0.4);
}
