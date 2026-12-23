shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled;

// A short curved stroke on a flat card, drawn from one end (UV.x 0) to the other and bowed across the
// card (UV.y), tapering to a point at each end of what's showing so far. UV2 holds when it starts and
// how long it takes to draw, as shares of the swirl's life; it fades over as long again.
// Bow, as a share of the card's width. Flip the sign if the strokes curve the wrong way around the
// vortex.
uniform float bend = 0.3;
uniform float thickness = 0.08;
// Above 1 lets the level's glow bloom the strokes.
uniform float glow = 1.5;

// How far through its life the whole swirl is.
instance uniform float age : hint_range(0.0, 1.0) = 0.5;
instance uniform vec4 element_color : source_color = vec4(1.0);

varying flat float head;
varying flat float opacity;

void vertex() {
    float strokes_drawn = (age - UV2.x) / UV2.y;
    head = clamp(strokes_drawn, 0.0, 1.0);
    opacity = 1.0 - clamp(strokes_drawn - 1.0, 0.0, 1.0);
}

void fragment() {
    if (head <= 0.0 || UV.x > head) {
        discard;
    }

    // The bow follows the whole stroke, so its shape holds steady while it draws.
    float centre = 0.5 + bend * (0.5 - sin(UV.x * PI));
    float taper = sin(UV.x / head * PI);

    if (abs(UV.y - centre) > thickness * taper) {
        discard;
    }

    ALBEDO = element_color.rgb * glow;
    ALPHA = opacity;
}
