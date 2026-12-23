shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled;

uniform vec4 wind_color : source_color = vec4(0.42, 0.8, 0.48, 0.85);
uniform vec4 highlight_color : source_color = vec4(0.82, 1.0, 0.85, 0.85);
// How far the top strays, in shares of the sweep's radius. Lean is toward where it's heading; negative
// trails behind.
uniform float sway = 0.15;
uniform float sway_speed = 2.5;
uniform float lean = -0.35;

// An element's color climbs from the ground, or pours down from the top.
uniform bool infuse_from_top = false;
// How far into the gathering this starts to appear.
uniform float gathers_from : hint_range(0.0, 0.9) = 0.0;

instance uniform float time_offset = 0.0;
// 0 to 1 as it forms, from the top down, and as it comes apart.
instance uniform float gathered = 1.0;
instance uniform float loosened = 0.0;
// How far an element it picked up has spread, from none to all of it.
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
    VERTEX.xz *= 1.0 + loosened * 0.3;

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

    float spread = infuse_from_top ? 1.0 - UV2.y : UV2.y;

    if (infused > 0.0 && spread <= infused) {
        vec3 deep = pow(infusion_color.rgb, vec3(infusion_depth));
        color.rgb = mix(deep, infusion_color.rgb, COLOR.r * 0.6) * infusion_glow;
        color.a = 1.0;
        opacity = is_core > 0.5 ? opacity * 3.0 : mix(opacity, 1.0, 0.5);
    }

    float formed = clamp((gathered - gathers_from) / (1.0 - gathers_from), 0.0, 1.0);
    opacity *= smoothstep(0.0, 0.15, formed * 1.15 - (1.0 - UV2.y)) * (1.0 - loosened);

    ALBEDO = color.rgb;
    ALPHA = color.a * opacity;
}
