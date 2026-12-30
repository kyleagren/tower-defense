shader_type spatial;
render_mode unshaded, cull_disabled, depth_test_disabled, depth_draw_never, shadows_disabled;

// An enemy's Status as its element's symbol, outlined in black and always facing the camera. Shapes
// are in a square from -1 to 1, as distances from their edge: negative inside.
uniform float outline = 0.13;

// In ElementTags' order: Fire, Water, Cold, Lightning. Wind never becomes a Status.
instance uniform int element = 0;
instance uniform vec4 symbol_color : source_color = vec4(1.0);

const vec2 FLAME[9] = {
    vec2(-0.28, -0.66), vec2(0.28, -0.66), vec2(0.5, -0.32), vec2(0.44, 0.3), vec2(0.24, 0.08),
    vec2(0.08, 0.76), vec2(-0.26, 0.06), vec2(-0.44, 0.34), vec2(-0.54, -0.28)
};
const vec2 BOLT[6] = {
    vec2(0.2, 0.78), vec2(-0.46, -0.1), vec2(-0.06, -0.1),
    vec2(-0.2, -0.78), vec2(0.46, 0.14), vec2(0.06, 0.14)
};

float to_segment(vec2 p, vec2 a, vec2 b) {
    vec2 along = b - a;
    return length(p - a - along * clamp(dot(p - a, along) / dot(along, along), 0.0, 1.0));
}

// Whether a line out from p crosses this edge. An odd number of crossings means p is inside.
bool crosses(vec2 p, vec2 a, vec2 b) {
    return (a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x;
}

float fire(vec2 p) {
    float d = 2.0;
    bool inside = false;

    for (int i = 0; i < 9; i++) {
        vec2 a = FLAME[i];
        vec2 b = FLAME[(i + 1) % 9];
        d = min(d, to_segment(p, a, b));
        inside = crosses(p, a, b) ? !inside : inside;
    }

    // Slightly fattened, which rounds its corners.
    return (inside ? -d : d) - 0.04;
}

float lightning(vec2 p) {
    float d = 2.0;
    bool inside = false;

    for (int i = 0; i < 6; i++) {
        vec2 a = BOLT[i];
        vec2 b = BOLT[(i + 1) % 6];
        d = min(d, to_segment(p, a, b));
        inside = crosses(p, a, b) ? !inside : inside;
    }

    return inside ? -d : d;
}

// A round bottom narrowing to a point.
float water(vec2 p) {
    const float BOTTOM = 0.42;
    const float TIP = 0.03;
    p = vec2(abs(p.x), p.y + 0.28);

    float slope = BOTTOM - TIP;
    float across = sqrt(1.0 - slope * slope);
    float along = dot(p, vec2(-slope, across));

    if (along < 0.0) {
        return length(p) - BOTTOM;
    }

    if (along > across) {
        return length(p - vec2(0.0, 1.0)) - TIP;
    }

    return dot(p, vec2(across, slope)) - BOTTOM;
}

float cold(vec2 p) {
    float sector = TAU / 6.0;
    float angle = mod(atan(p.x, p.y) + sector * 0.5, sector) - sector * 0.5;
    vec2 arm = length(p) * vec2(abs(sin(angle)), cos(angle));
    float d = to_segment(arm, vec2(0.0), vec2(0.0, 0.72));
    return min(d, to_segment(arm, vec2(0.0, 0.38), vec2(0.2, 0.58))) - 0.075;
}

void vertex() {
    MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], MODEL_MATRIX[3]);
}

void fragment() {
    vec2 p = vec2(UV.x * 2.0 - 1.0, 1.0 - UV.y * 2.0);
    float d;

    if (element == 0) {
        d = fire(p);
    } else if (element == 1) {
        d = water(p);
    } else if (element == 2) {
        d = cold(p);
    } else {
        d = lightning(p);
    }

    float soft = fwidth(p.x);
    ALBEDO = symbol_color.rgb * (1.0 - smoothstep(-soft, soft, d));
    ALPHA = 1.0 - smoothstep(outline - soft, outline + soft, d);
}
