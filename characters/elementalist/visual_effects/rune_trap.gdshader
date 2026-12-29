shader_type spatial;
render_mode unshaded, cull_front, depth_test_disabled, depth_draw_never, shadows_disabled;

// Draws a rune circle onto whatever lies inside its box, so it follows slopes. Distances are in shares
// of the circle's radius.
uniform sampler2D depth_texture : hint_depth_texture, filter_nearest;
uniform float line_width = 0.016;
// Half the outer ring's thickness.
uniform float border_width = 0.025;
uniform float idle_opacity = 0.9;
uniform float idle_brightness = 1.7;
// Above 1 lets the level's glow bloom it.
uniform float charged_brightness = 2.5;

// In the element ring's order: Fire, Water, Cold, Lightning, Wind.
instance uniform int element = 0;
instance uniform vec4 rune_color : source_color = vec4(1.0);
instance uniform float drawn = 1.0;
instance uniform float charge = 0.0;
instance uniform float spin = 0.0;

const float INNER_RING = 0.74;
const float CURL = 4.0;
const float MARKS = 30.0;

float stroke(float distance_to_line, float width, float soft) {
    return 1.0 - smoothstep(width, width + soft, abs(distance_to_line));
}

float to_segment(vec2 p, vec2 a, vec2 b) {
    vec2 along = b - a;
    return length(p - a - along * clamp(dot(p - a, along) / dot(along, along), 0.0, 1.0));
}

float to_triangle(vec2 p) {
    vec2 top = vec2(0.0, INNER_RING);
    vec2 right = vec2(0.866, -0.5) * INNER_RING;
    vec2 left = vec2(-0.866, -0.5) * INNER_RING;
    return min(min(to_segment(p, top, right), to_segment(p, right, left)), to_segment(p, left, top));
}

float hash(float n) {
    return fract(sin(n * 78.233) * 43758.5453);
}

float fire(vec2 p, float soft) {
    float rise = (p.y + 0.3) / 0.68;
    float inside = step(0.0, rise) * step(rise, 1.0);
    float t = clamp(rise, 0.0, 1.0);
    float half_width = 0.5 * sqrt(t) * (1.0 - t);
    float edge = abs(p.x - 0.05 * sin(t * TAU)) - half_width;
    float flame = max(stroke(edge, line_width, soft), 0.45 * (1.0 - smoothstep(0.0, soft, edge))) * inside;
    return max(stroke(to_triangle(p), line_width, soft), flame);
}

float water(vec2 p, float soft) {
    float result = stroke(to_triangle(-p), line_width, soft);

    for (int i = 0; i < 3; i++) {
        float height = 0.18 - 0.19 * float(i);
        float half_length = 0.36 - 0.11 * float(i);
        float wave = p.y - height - 0.035 * sin(p.x * 26.0);
        result = max(result, stroke(wave, line_width, soft) * step(abs(p.x), half_length));
    }

    return result;
}

float cold(vec2 p, float soft) {
    float sector = TAU / 6.0;
    float angle = mod(atan(p.x, p.y) + sector * 0.5, sector) - sector * 0.5;
    vec2 arm = length(p) * vec2(abs(sin(angle)), cos(angle));

    float d = to_segment(arm, vec2(0.0), vec2(0.0, 0.66));
    d = min(d, to_segment(arm, vec2(0.0, 0.45), vec2(0.13, 0.58)));
    d = min(d, to_segment(arm, vec2(0.0, 0.26), vec2(0.1, 0.36)));
    return stroke(d, line_width, soft);
}

float lightning(vec2 p, float soft) {
    float diamond = (abs(p.x) + abs(p.y) - INNER_RING) * 0.707;
    vec2 bolt[6] = {
        vec2(0.09, 0.43), vec2(-0.21, -0.05), vec2(-0.02, -0.05),
        vec2(-0.1, -0.43), vec2(0.21, 0.09), vec2(0.02, 0.09)
    };

    float d = 1.0;
    bool inside = false;

    for (int i = 0; i < 6; i++) {
        vec2 a = bolt[i];
        vec2 b = bolt[(i + 1) % 6];
        d = min(d, to_segment(p, a, b));

        if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) {
            inside = !inside;
        }
    }

    float filled = inside ? 0.45 : 0.0;
    return max(stroke(diamond, line_width, soft), max(stroke(d, line_width, soft), filled));
}

float wind(vec2 p, float soft) {
    float r = length(p);
    float sector = TAU / 3.0;
    float angle = mod(atan(p.x, p.y) - r * CURL + sector * 0.5, sector) - sector * 0.5;
    float d = r * angle / sqrt(1.0 + r * r * CURL * CURL);
    float taper = 1.0 - smoothstep(0.35, 0.66, r);
    return stroke(d, line_width * (0.5 + 2.0 * taper), soft) * step(r, 0.66);
}

float band(vec2 p, float r, float turn, float soft) {
    float turned = fract((atan(p.x, p.y) + turn) / TAU) * MARKS;
    float mark = floor(turned);
    vec2 cell = vec2(fract(turned) - 0.5, (r - 0.855) / 0.075);

    if (abs(cell.y) > 1.0) {
        return 0.0;
    }

    float lean = hash(mark) - 0.5;
    float side = hash(mark + 7.0) > 0.5 ? 1.0 : -1.0;
    vec2 spot = vec2(cell.x * TAU * 0.855 / MARKS, cell.y * 0.075);
    float d = to_segment(spot, vec2(lean * 0.06, -0.05), vec2(lean * 0.06, 0.05));
    float branch = mix(-0.03, 0.03, hash(mark + 13.0));
    d = min(d, to_segment(spot, vec2(lean * 0.06, branch), vec2(lean * 0.06 + side * 0.04, branch + 0.03)));
    return stroke(d, line_width * 0.7, soft);
}

void fragment() {
    float depth = texture(depth_texture, SCREEN_UV).r;

    // Nothing but sky behind it.
    if (depth <= 0.0) {
        discard;
    }

    vec4 world = INV_VIEW_MATRIX * INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, depth, 1.0);
    vec3 local = (inverse(MODEL_MATRIX) * vec4(world.xyz / world.w, 1.0)).xyz * 2.0;
    vec2 p = vec2(local.x, -local.z);
    float r = length(p);
    float soft = clamp(fwidth(r) * 1.5, 0.004, 0.03);

    if (r > 1.0 || abs(local.y) > 1.0) {
        discard;
    }

    float symbol;

    if (element == 0) {
        symbol = fire(p, soft);
    } else if (element == 1) {
        symbol = water(p, soft);
    } else if (element == 2) {
        symbol = cold(p, soft);
    } else if (element == 3) {
        symbol = lightning(p, soft);
    } else {
        symbol = wind(p, soft);
    }

    float rings = max(stroke(r - 0.965, border_width, soft), stroke(r - INNER_RING, line_width, soft));
    float lines = max(max(rings, band(p, r, spin, soft)), symbol);

    // Drawn on clockwise from the front, then lit from the middle out.
    float reached = step(fract(atan(p.x, p.y) / TAU), drawn);
    float lit = charge > 0.0 ? 1.0 - smoothstep(charge * 1.2 - 0.2, charge * 1.2, r) : 0.0;
    float opacity = mix(idle_opacity, 1.0, lit);
    float wash = mix(0.14, 0.35, lit);

    ALBEDO = rune_color.rgb * mix(idle_brightness, charged_brightness, lit);
    ALPHA = max(lines * opacity, wash) * reached * (1.0 - smoothstep(0.6, 1.0, abs(local.y)));
}
