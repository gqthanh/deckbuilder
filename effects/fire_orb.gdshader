shader_type canvas_item;
// Une petite boule de feu qui flotte : un cœur clair, et des flammes qui montent.

float hash(vec2 p) {
	return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453);
}

float noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = smoothstep(0.0, 1.0, fract(p));
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x),
		mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
}

void fragment() {
	// La boule est sous le milieu du carré : il faut de la place pour les flammes.
	vec2 p = (UV - vec2(0.5, 0.64)) * 3.4;
	float above = max(-p.y, 0.0);
	float n = noise(vec2(p.x * 2.4, p.y * 1.8 + TIME * 3.2)) * 0.65
		+ noise(vec2(p.x * 5.0, p.y * 4.0 + TIME * 5.5)) * 0.35;

	// Au-dessus du centre, la distance s'étire vers le haut et le bruit la déchire.
	float d = length(vec2(p.x * (1.0 + above * 0.35), max(p.y, 0.0) + above * 0.76));
	d += (n - 0.5) * (0.24 + above * 0.45);

	float heat = 1.0 - smoothstep(0.1, 1.0, d);
	vec3 color = mix(vec3(0.62, 0.05, 0.02), vec3(1.0, 0.42, 0.06), smoothstep(0.05, 0.45, heat));
	color = mix(color, vec3(1.0, 0.92, 0.6), smoothstep(0.5, 0.95, heat));
	COLOR = vec4(color, smoothstep(0.0, 0.2, heat)) * COLOR;
}
