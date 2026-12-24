shader_type canvas_item;
render_mode blend_add;
// Une boule de feu tournée vers la droite, avec une queue de flammes qui défile vers la gauche.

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
	// Le centre de la boule est aux trois quarts du rectangle, deux fois plus large que haut.
	vec2 p = (UV - vec2(0.75, 0.5)) * vec2(4.0, 2.0);
	float behind = max(-p.x, 0.0);
	vec2 flow = vec2(p.x * 2.2 + TIME * 14.0, p.y * 4.0);
	float n = noise(flow) * 0.65 + noise(flow * 2.3) * 0.35;

	// À l'avant, un disque. À l'arrière, la distance s'étire et le bruit la déchire en flammes.
	float d = length(vec2(max(p.x, 0.0) + behind * 0.36, p.y * (1.0 + behind * 0.35)));
	d += (n - 0.45) * (0.25 + behind * 0.45);

	float heat = smoothstep(0.9, 0.05, d);
	vec3 color = mix(vec3(0.75, 0.08, 0.02), vec3(1.0, 0.45, 0.08), smoothstep(0.1, 0.5, heat));
	color = mix(color, vec3(1.0, 0.93, 0.65), smoothstep(0.55, 0.95, heat));
	// Rien ne doit toucher le bord du rectangle.
	float border = smoothstep(0.0, 0.12, UV.x) * smoothstep(1.0, 0.94, UV.x) * smoothstep(0.0, 0.08, UV.y) * smoothstep(1.0, 0.92, UV.y);
	COLOR = vec4(color, smoothstep(0.0, 0.35, heat) * border);
}
