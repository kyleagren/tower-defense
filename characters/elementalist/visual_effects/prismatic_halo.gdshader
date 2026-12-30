shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, shadows_disabled;

// The glow around the charging crystal, white in the middle and rainbow toward the rim.
uniform float color_speed = 0.5;

instance uniform float charge = 0.0;

void fragment() {
    float facing = clamp(dot(NORMAL, VIEW), 0.0, 1.0);
    float around = atan(NORMAL.y, NORMAL.x) / TAU;
    vec3 rainbow = 0.5 + 0.5 * cos(TAU * (around + TIME * color_speed + vec3(0.0, 0.33, 0.67)));
    ALBEDO = mix(rainbow, vec3(1.0), facing * facing) * 1.5;
    ALPHA = clamp(facing * facing * charge, 0.0, 1.0);
}
