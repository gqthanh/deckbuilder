shader_type canvas_item;
// L'orbe de mana : une bille bleue dont l'intérieur tourbillonne lentement.
uniform vec4 deep : source_color = vec4(0.02, 0.07, 0.22, 1.0);
uniform vec4 bright : source_color = vec4(0.18, 0.52, 0.95, 1.0);

float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }

float noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x),
		mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y);
}

void fragment() {
	vec2 p = (UV - 0.5) * 2.0;
	float d = length(p);
	float a = TIME * 0.25 + (1.0 - d) * 2.2; // Le centre tourne plus que le bord.
	vec2 q = mat2(vec2(cos(a), sin(a)), vec2(-sin(a), cos(a))) * p;
	float swirl = noise(q * 2.6 + 7.0) * 0.65 + noise(q * 6.0 - TIME * 0.2) * 0.35;
	vec3 color = mix(deep.rgb, bright.rgb, smoothstep(0.25, 0.8, swirl) * (1.0 - d * 0.45));
	color *= 1.0 - smoothstep(0.55, 1.0, d) * 0.6;
	color += bright.rgb * smoothstep(0.75, 0.97, d) * smoothstep(-0.2, 1.0, p.y) * 0.7; // Lumière du bas
	color += vec3(0.85, 0.95, 1.0) * smoothstep(0.34, 0.0, length((p - vec2(-0.32, -0.52)) * vec2(0.8, 1.4))) * 0.75; // Reflet
	float px = fwidth(d);
	COLOR = vec4(color, 1.0 - smoothstep(1.0 - px * 1.5, 1.0, d));
}
