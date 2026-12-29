shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;

// A curtain of light standing on a rune circle's edge, fading out toward the top.
uniform float idle_opacity = 0.4;
uniform float charged_opacity = 0.9;

instance uniform vec4 rune_color : source_color = vec4(1.0);
instance uniform float drawn = 1.0;
instance uniform float charge = 0.0;

varying vec3 local;

void vertex() {
    local = VERTEX;
}

void fragment() {
    float fade = pow(clamp(0.5 - local.y, 0.0, 1.0), 2.0);
    float reached = step(fract(atan(local.x, -local.z) / TAU), drawn);

    ALBEDO = rune_color.rgb * mix(1.0, 2.0, charge);
    ALPHA = fade * mix(idle_opacity, charged_opacity, charge) * reached;
}
