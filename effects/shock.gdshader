shader_type canvas_item;
// Une onde de choc vue de côté : un anneau aplati qui s'élargit au ras du sol.
uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform vec3 edge_color : source_color = vec3(0.75, 0.6, 0.45);

void fragment() {
	// Le rectangle est plus large que haut : le cercle calculé ici devient une ellipse à l'écran.
	vec2 p = UV * 2.0 - 1.0;
	float radius = mix(0.1, 0.92, 1.0 - pow(1.0 - progress, 3.0));
	float width = mix(0.35, 0.05, progress);
	// Un bord irrégulier : de la poussière, pas un cercle parfait.
	float angle = atan(p.y, p.x);
	float d = length(p) + 0.03 * sin(angle * 9.0) + 0.02 * sin(angle * 23.0 + 1.0);
	float ring = smoothstep(width, 0.0, abs(d - radius));
	float fade = 1.0 - smoothstep(0.45, 1.0, progress);
	COLOR = vec4(mix(edge_color, vec3(1.0, 0.95, 0.85), ring * ring), ring * fade * step(0.001, progress));
}
