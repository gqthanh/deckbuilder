shader_type canvas_item;
// Une bille de glace : des facettes qui tournent lentement, un bord givré et un reflet.

vec2 hash2(vec2 p) {
	return fract(sin(vec2(dot(p, vec2(127.1, 311.7)), dot(p, vec2(269.5, 183.3)))) * 43758.5453);
}

void fragment() {
	vec2 p = (UV - 0.5) * 2.2;
	float d = length(p);

	// La sphère : plus on approche du bord, plus le motif se resserre.
	float bulge = 1.0 + d * d * 0.6;
	float angle = TIME * 0.35;
	vec2 q = mat2(vec2(cos(angle), sin(angle)), vec2(-sin(angle), cos(angle))) * p * bulge * 1.7 + 20.0;

	// Facettes : chaque point prend la teinte du germe le plus proche.
	float nearest = 9.0;
	float second = 9.0;
	float shade = 0.0;
	for (int x = -1; x <= 1; x++) {
		for (int y = -1; y <= 1; y++) {
			vec2 cell = floor(q) + vec2(float(x), float(y));
			vec2 seed = hash2(cell);
			float distance_to_seed = length(cell + seed - q);
			if (distance_to_seed < nearest) {
				second = nearest;
				nearest = distance_to_seed;
				shade = seed.x;
			} else if (distance_to_seed < second) {
				second = distance_to_seed;
			}
		}
	}

	vec3 color = mix(vec3(0.05, 0.36, 0.78), vec3(0.42, 0.86, 1.0), shade);
	color += vec3(0.5, 0.75, 0.8) * (1.0 - smoothstep(0.0, 0.14, second - nearest)); // Arêtes
	color = mix(color, vec3(0.86, 0.98, 1.0), smoothstep(0.62, 1.0, d) * 0.8); // Givre du bord
	color += vec3(1.0) * smoothstep(0.34, 0.0, length((p - vec2(-0.34, -0.42)) * vec2(0.8, 1.2))) * 0.9; // Reflet

	float px = fwidth(d);
	COLOR = vec4(min(color, vec3(1.0)), 1.0 - smoothstep(1.0 - px * 1.5, 1.0, d)) * COLOR;
}
