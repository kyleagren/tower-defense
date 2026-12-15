shader_type spatial;

// Earth Wall's stone: darker at the foot and lighter toward the top, each column a touch brighter or
// darker than its neighbours, and darker again as a broken shell.
uniform vec3 base_color : source_color = vec3(0.75, 0.6, 0.42);
instance uniform float brightness = 1.0;
instance uniform float column_height = 4.0;
instance uniform float shell = 0.0;

varying float height_fraction;

void vertex() {
	// Meshes here are centred on their origin.
	height_fraction = clamp(VERTEX.y / column_height + 0.5, 0.0, 1.0);
}

void fragment() {
	float shade = mix(0.6, 1.05, height_fraction) * brightness * mix(1.0, 0.55, shell);
	ALBEDO = base_color * shade;
	ROUGHNESS = 1.0;
}
