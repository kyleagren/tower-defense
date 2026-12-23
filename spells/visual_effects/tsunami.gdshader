shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled;

// Bends a flat plane into a wave with a curling crest, rolling toward -Z.
uniform sampler2D noise : repeat_enable;
uniform vec4 deep_color : source_color = vec4(0.05, 0.28, 0.6, 0.8);
uniform vec4 crest_color : source_color = vec4(0.25, 0.7, 0.95, 0.7);
uniform vec4 foam_color : source_color = vec4(0.9, 0.97, 1.0, 0.95);
uniform float wave_height = 2.0;
uniform float flow_speed = 0.9;

// Meters from the wave's left end to this strip's left and right edges.
instance uniform vec2 span = vec2(0.0, 0.5);
instance uniform float rise : hint_range(0.0, 1.0) = 1.0;
// Left and right, in meters.
instance uniform vec2 ground = vec2(0.0);
// 1 on a side with no neighbor.
instance uniform vec2 open = vec2(0.0);
instance uniform float crash : hint_range(0.0, 1.0) = 0.0;

varying float along;
varying float place;
varying float lift;

vec2 bezier(vec2 a, vec2 b, vec2 c, vec2 d, float t) {
    float u = 1.0 - t;
    return a * u * u * u + b * 3.0 * u * u * t + c * 3.0 * u * t * t + d * t * t * t;
}

// From the back of the wave, over the crest, to the foot of its hollow front. X is forward.
vec2 profile(float t) {
    if (t < 0.5) {
        return bezier(vec2(-1.8, 0.0), vec2(-0.9, 0.1), vec2(-0.5, 1.0), vec2(0.1, 1.0), t / 0.5);
    }
    if (t < 0.7) {
        return bezier(vec2(0.1, 1.0), vec2(0.4, 1.0), vec2(0.65, 0.85), vec2(0.6, 0.65), (t - 0.5) / 0.2);
    }
    return bezier(vec2(0.6, 0.65), vec2(0.4, 0.85), vec2(0.0, 0.6), vec2(0.1, 0.0), (t - 0.7) / 0.3);
}

void vertex() {
    float across = VERTEX.x + 0.5;
    along = 0.5 - VERTEX.z;
    place = mix(span.x, span.y, across);

    vec2 curve = profile(along);
    float fallen = smoothstep(0.0, 0.2, crash);
    float left_slope = mix(1.0, smoothstep(0.0, 1.0, across), open.x);
    float right_slope = mix(1.0, smoothstep(0.0, 1.0, 1.0 - across), open.y);
    float swell = 1.0 + 0.08 * sin(place * 1.7 + TIME * 3.0);

    lift = curve.y;
    float height = curve.y * wave_height * swell * rise * left_slope * right_slope * (1.0 - fallen);
    float forward = curve.x * mix(1.0, 1.6, fallen);
    VERTEX = vec3(VERTEX.x, height + mix(ground.x, ground.y, across) + 0.04, -forward);
}

void fragment() {
    float n = texture(noise, vec2(place * 0.25, along * 1.2 + TIME * flow_speed)).r;
    float crest = 0.35 * exp(-pow((along - 0.65) / 0.1, 2.0));
    float foam = smoothstep(0.6, 0.72, n + crest);
    vec4 color = mix(mix(deep_color, crest_color, lift), foam_color, foam);

    ALBEDO = color.rgb;
    ALPHA = color.a * smoothstep(0.0, 0.3, rise) * (1.0 - smoothstep(0.35, 1.0, crash));
}
