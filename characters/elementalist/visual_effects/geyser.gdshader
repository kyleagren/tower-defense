shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled;

// Bands of foam wound around a column of water, turning as they climb. Drawn on a unit cylinder.
uniform sampler2D noise : repeat_enable;
uniform vec4 water_color : source_color = vec4(0.1, 0.4, 0.95, 0.6);
uniform vec4 foam_color : source_color = vec4(0.85, 0.95, 1.0, 0.95);
uniform float bands = 3.0;
uniform float twist = 1.5;
uniform float turns_per_second = 2.0;
uniform float climb_speed = 1.5;
uniform float flare = 0.6;

instance uniform float fade = 0.0;

varying vec3 local_position;

void vertex() {
    local_position = VERTEX;
    float height = VERTEX.y + 0.5;
    // Narrow at the waist, flaring where it breaks at the top.
    VERTEX.xz *= mix(0.9, 0.6, smoothstep(0.0, 0.4, height)) + flare * height * height;
}

void fragment() {
    float height = local_position.y + 0.5;
    float around = atan(local_position.x, local_position.z) / TAU;
    float wound = around - height * twist + TIME * turns_per_second;
    float n = texture(noise, vec2(around * 2.0 + TIME, height - TIME * climb_speed)).r;
    float band = 0.5 + 0.5 * sin(wound * TAU * bands);
    float foam = smoothstep(0.55, 0.85, band * 0.7 + n * 0.5);
    vec4 color = mix(water_color, foam_color, foam);

    // Breaks up toward the top.
    float ragged = 1.0 - smoothstep(0.7, 1.0, height + (n - 0.5) * 0.4);
    ALBEDO = color.rgb;
    ALPHA = color.a * ragged * (1.0 - fade);
}
