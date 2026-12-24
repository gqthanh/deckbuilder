shader_type canvas_item;
render_mode blend_add;
// Des filets d'eau qui descendent le long d'un mur. UV.y = 0 en haut.
uniform vec4 tint : source_color = vec4(0.45, 0.72, 0.85, 1.0);
uniform float strength = 0.55;
uniform float speed = 0.5;
uniform float columns = 14.0;

float hash(vec2 p) {
	uint n = (uint(int(p.x)) * 1597334677u) ^ (uint(int(p.y)) * 3812015801u);
	n = (n ^ (n >> 15u)) * 2246822519u;
	n ^= n >> 13u;
	return float(n & 65535u) / 65535.0;
}

float noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x),
		mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y);
}

void fragment() {
	float t = mod(TIME * speed, 500.0);
	// Le filet serpente un peu, comme s'il contournait les pierres.
	float x = UV.x + (noise(vec2(UV.y * 5.0, 3.0)) - 0.5) * 0.15;
	float streak = noise(vec2(x * columns, UV.y * 2.0 - t * 3.0));
	float fine = noise(vec2(x * columns * 2.6, UV.y * 7.0 - t * 7.0));
	float edge = smoothstep(0.0, 0.35, x) * smoothstep(1.0, 0.65, x);
	float glint = pow(streak, 2.0) * 0.6 + pow(fine, 5.0) * 1.3;
	float ends = smoothstep(0.0, 0.08, UV.y) * smoothstep(1.0, 0.85, UV.y);
	COLOR = vec4(tint.rgb, glint * edge * ends * strength);
}
