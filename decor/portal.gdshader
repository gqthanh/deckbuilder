shader_type canvas_item;
render_mode blend_add;
// La brume magique qui tourne dans l'ouverture de l'arche.
uniform vec4 tint : source_color = vec4(0.15, 0.75, 0.85, 1.0);
uniform float strength = 0.55;

float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }

float noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x),
		mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y);
}

void fragment() {
	vec2 p = (UV - vec2(0.5, 0.45)) * vec2(1.0, 1.6);
	float d = length(p);
	float a = TIME * 0.12 + d * 4.0;
	vec2 q = mat2(vec2(cos(a), sin(a)), vec2(-sin(a), cos(a))) * p;
	float mist = noise(q * 5.0 + 3.0) * 0.6 + noise(q * 11.0 - TIME * 0.15) * 0.4;
	float edge = smoothstep(0.0, 0.18, UV.x) * smoothstep(1.0, 0.82, UV.x) * smoothstep(0.0, 0.2, UV.y) * smoothstep(1.0, 0.7, UV.y);
	float breath = 0.85 + 0.15 * sin(TIME * 0.9);
	COLOR = vec4(tint.rgb, pow(mist, 1.8) * edge * strength * breath);
}
