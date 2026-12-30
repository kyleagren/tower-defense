shader_type spatial;
render_mode unshaded, shadows_disabled;

// Every color at once, sliding over the crystal and washing out to white as it charges.
uniform float color_speed = 0.8;

instance uniform float charge = 0.0;

varying vec3 local_position;

void vertex() {
    local_position = VERTEX;
}

void fragment() {
    float facing = clamp(dot(NORMAL, VIEW), 0.0, 1.0);
    float hue = local_position.y * 6.0 + facing * 1.5 + TIME * color_speed;
    vec3 rainbow = 0.5 + 0.5 * cos(TAU * (hue + vec3(0.0, 0.33, 0.67)));
    float white = clamp(charge * 0.6, 0.0, 1.0);
    ALBEDO = mix(rainbow, vec3(1.0), white) * mix(1.2, 4.0, charge);
}
