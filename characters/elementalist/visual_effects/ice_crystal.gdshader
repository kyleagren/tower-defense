shader_type spatial;
render_mode unshaded, depth_draw_always, shadows_disabled;

// Cut ice: every face is flat and shaded on its own, so the edges between them stay sharp.
uniform vec4 deep_color : source_color = vec4(0.1, 0.4, 0.75, 1.0);
uniform vec4 ice_color : source_color = vec4(0.7, 0.92, 1.0, 1.0);
uniform float opacity : hint_range(0.0, 1.0) = 0.8;
uniform float glint_strength = 1.5;
uniform float rim_strength = 0.4;

void fragment() {
    // The face's own direction, ignoring the mesh's smoothed normals.
    vec3 facet = normalize(cross(dFdx(VERTEX), dFdy(VERTEX)));

    if (dot(facet, VIEW) < 0.0) {
        facet = -facet;
    }

    // Lit from above and to one side of the camera, so it reads the same in any level.
    float light = 0.5 + 0.5 * dot(facet, normalize(vec3(0.4, 0.8, 0.45)));
    float glint = pow(light, 12.0) * glint_strength;
    float rim = pow(1.0 - clamp(dot(facet, VIEW), 0.0, 1.0), 2.0);

    ALBEDO = mix(deep_color.rgb, ice_color.rgb, light) + vec3(glint) + ice_color.rgb * rim * rim_strength;
    ALPHA = mix(opacity, 1.0, rim);
}
