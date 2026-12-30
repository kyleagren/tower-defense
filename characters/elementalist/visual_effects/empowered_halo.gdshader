shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, shadows_disabled;

// A pulsing glow around the staff's crystal while its next shot is empowered.
uniform float pulses_per_second = 1.5;

instance uniform vec4 glow_color : source_color = vec4(1.0);

void fragment() {
    float facing = clamp(dot(NORMAL, VIEW), 0.0, 1.0);
    float pulse = 0.5 + 0.5 * sin(TIME * TAU * pulses_per_second);
    ALBEDO = glow_color.rgb * 1.5;
    ALPHA = facing * facing * mix(0.35, 0.9, pulse);
}
