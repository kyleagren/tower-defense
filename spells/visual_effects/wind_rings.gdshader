shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled;

uniform vec4 wind_color : source_color = vec4(0.42, 0.8, 0.48, 0.85);
uniform vec4 highlight_color : source_color = vec4(0.82, 1.0, 0.85, 0.85);
// How far the top strays, in shares of the sweep's radius. Lean is toward where it's heading; negative
// trails behind.
uniform float sway = 0.15;
uniform float sway_speed = 2.5;
uniform float lean = -0.35;

instance uniform float time_offset = 0.0;
// How far up an element it picked up has spread, from none to all of it.
instance uniform float infused = 0.0;
instance uniform vec4 infusion_color : source_color = vec4(1.0);

// Above 1 deepens the element's color, since the palette's are pale.
uniform float infusion_depth = 1.5;
uniform float infusion_glow = 1.3;

varying float is_core;

void vertex() {
    float time = TIME + time_offset;
    float angle = time * UV2.x;
    float rise = UV2.y;
    float c = cos(angle);
    float s = sin(angle);

    VERTEX.xz = mat2(vec2(c, s), vec2(-s, c)) * VERTEX.xz;

    // Each height lags the one below, so it bends like a rope rather than tipping like a pole.
    float bend = time * sway_speed - rise * 2.5;
    VERTEX.xz += vec2(sin(bend), cos(bend * 0.8)) * sway * rise;
    VERTEX.z -= lean * rise * rise;

    // Only the core doesn't spin.
    is_core = UV2.x == 0.0 ? 1.0 : 0.0;
}

void fragment() {
    vec4 color = mix(wind_color, highlight_color, COLOR.r);
    float opacity = COLOR.a;

    if (infused > 0.0 && UV2.y <= infused) {
        vec3 deep = pow(infusion_color.rgb, vec3(infusion_depth));
        color.rgb = mix(deep, infusion_color.rgb, COLOR.r * 0.6) * infusion_glow;
        color.a = 1.0;
        opacity = is_core > 0.5 ? opacity * 3.0 : mix(opacity, 1.0, 0.5);
    }

    ALBEDO = color.rgb;
    ALPHA = color.a * opacity;
}
