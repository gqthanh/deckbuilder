shader_type canvas_item;
// Un croissant de lumière qui balaie le rectangle de gauche à droite, puis s'efface.
uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform vec3 edge_color : source_color = vec3(1.0, 0.42, 0.12);
uniform float curve : hint_range(0.0, 1.0) = 0.5;

void fragment() {
	// x va de -1 à 1 le long du trait, y de -1 à 1 en travers.
	vec2 p = UV * 2.0 - 1.0;
	float middle = curve * (p.x * p.x - 0.5);
	// Épais au centre, nul aux deux bouts.
	float width = 0.34 * (1.0 - p.x * p.x);
	float d = abs(p.y - middle) / max(width, 0.001);

	// La tête part devant, la queue la rattrape : le trait apparaît puis se vide.
	float head = mix(-1.0, 1.6, smoothstep(0.0, 0.55, progress));
	float tail = mix(-1.8, 1.0, smoothstep(0.3, 1.0, progress));
	float visible_part = smoothstep(head, head - 0.25, p.x) * smoothstep(tail, tail + 0.8, p.x);

	// Mélange normal, pas additif : sur un ennemi clair, une lumière ajoutée ne se verrait pas.
	float glow = smoothstep(1.0, 0.35, d);
	float core = smoothstep(0.5, 0.2, d);
	COLOR = vec4(mix(edge_color, vec3(1.0, 0.95, 0.8), core), glow * visible_part);
}
