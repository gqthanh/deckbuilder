shader_type canvas_item;
render_mode blend_add;
// Un filet d'eau : les gouttes peintes de l'image, qui défilent vers le bas en deux couches.
uniform sampler2D drops : repeat_enable, filter_linear;
uniform vec4 tint : source_color = vec4(0.62, 0.8, 0.95, 1.0);
uniform float speed = 0.32;
uniform float strength = 0.8;
uniform float repeat = 1.6; // Combien de fois la bande de gouttes tient dans la hauteur.

void fragment() {
	// Le filet ondule un peu en descendant, comme s'il suivait la pierre.
	float x = UV.x + sin(UV.y * 17.0) * 0.06 + sin(UV.y * 41.0 + 1.0) * 0.03;
	float inside = step(0.0, x) * step(x, 1.0);
	float fast = texture(drops, vec2(x, UV.y * repeat - TIME * speed)).a;
	float slow = texture(drops, vec2(1.0 - x, UV.y * repeat * 0.8 - TIME * speed * 0.6 + 0.37)).a;
	// Le débit change : par moments, l'eau ne fait presque que suinter.
	float flow = 0.7 + 0.3 * sin(UV.y * 5.0 - TIME * 1.3);
	float ends = smoothstep(1.0, 0.85, UV.y);
	COLOR = vec4(tint.rgb, (fast * 0.8 + slow * 0.45) * flow * ends * strength * inside);
}
