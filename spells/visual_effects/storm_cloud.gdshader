shader_type spatial;
render_mode unshaded, cull_back, depth_draw_never, shadows_disabled;

// Tempest's cloud: a ring of slowly turning billows, open in the middle.
uniform sampler2D noise : repeat_enable, filter_linear_mipmap;
uniform vec4 dark_color : source_color = vec4(0.1, 0.17, 0.15, 1.0);
uniform vec4 light_color : source_color = vec4(0.38, 0.52, 0.45, 1.0);
uniform float opacity = 0.92;
uniform float spin = 0.35;
uniform float billow_scale = 0.45;
uniform float infusion_depth = 1.5;
uniform float infusion_glow = 1.8;

instance uniform float gathered = 1.0;
instance uniform float loosened = 0.0;
instance uniform float infused = 0.0;
instance uniform vec4 infusion_color : source_color = vec4(1.0);

varying vec3 shape;
varying float upward;

// Samples as if the noise had turned by angle.
float billow(vec2 at, float angle) {
    float c = cos(angle);
    float s = sin(angle);
    return texture(noise, mat2(vec2(c, -s), vec2(s, c)) * at).r;
}

void vertex() {
    shape = VERTEX;
    upward = NORMAL.y;
}

void fragment() {
    // Height shifts the sample, so the sides billow instead of smearing.
    vec2 at = shape.xz * billow_scale + shape.y * 0.3;
    float density = (billow(at, TIME * spin) + billow(at * 1.9 + 0.37, TIME * spin * 1.6)) * 0.5;

    vec3 color = mix(dark_color.rgb, light_color.rgb, clamp(density + upward * 0.35 - 0.15, 0.0, 1.0));

    // Lit from inside: brightest where the cloud is thin.
    float lit = smoothstep(0.0, 0.3, infused);
    float thin = 1.0 - smoothstep(0.3, 0.65, density);
    vec3 glow = pow(infusion_color.rgb, vec3(infusion_depth)) * infusion_glow;
    color = mix(color, glow, lit * mix(0.25, 1.0, thin));

    // Formed before the wind drops out of it.
    float formed = clamp(gathered / 0.6, 0.0, 1.0);
    float threshold = mix(0.8, 0.2, formed);
    float soft_edge = smoothstep(0.0, 0.5, dot(NORMAL, VIEW));

    ALBEDO = color;
    ALPHA = opacity * smoothstep(threshold, threshold + 0.2, density) * soft_edge * (1.0 - loosened);
}
