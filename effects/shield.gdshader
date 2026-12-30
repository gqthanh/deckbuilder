shader_type canvas_item;
// Une bulle de lumière qui s'allume d'un coup et s'efface : la parade.
uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform vec3 edge_color : source_color = vec3(0.35, 0.7, 1.0);

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float d = length(p) / mix(0.8, 0.95, progress);
	// Presque vide au centre, vive au bord : une bulle, pas un disque.
	float bubble = pow(clamp(d, 0.0, 1.0), 4.0) * smoothstep(1.0, 0.94, d);
	// Un reflet oblique qui traverse la bulle.
	float shine = smoothstep(0.22, 0.0, abs(p.x + p.y * 0.5 - mix(-1.2, 1.4, progress))) * step(d, 0.97) * 0.45;
	float fade = smoothstep(0.0, 0.08, progress) * (1.0 - smoothstep(0.35, 1.0, progress));
	COLOR = vec4(mix(edge_color, vec3(1.0), bubble * 0.5 + shine), (bubble * 0.9 + shine + 0.08 * step(d, 0.97)) * fade);
}
