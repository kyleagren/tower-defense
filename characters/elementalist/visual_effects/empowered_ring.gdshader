shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, shadows_disabled;

// A ring of light with bright streaks running around it.
uniform float streaks = 3.0;
uniform float turns_per_second = 0.8;

instance uniform vec4 glow_color : source_color = vec4(1.0);

varying vec3 local_position;

void vertex() {
    local_position = VERTEX;
}

void fragment() {
    float around = atan(local_position.x, local_position.z) / TAU;
    float streak = fract(around * streaks - TIME * turns_per_second * streaks);
    ALBEDO = glow_color.rgb * mix(0.8, 2.5, streak * streak);
    ALPHA = mix(0.45, 1.0, streak);
}
