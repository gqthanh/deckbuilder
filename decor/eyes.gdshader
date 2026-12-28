shader_type canvas_item;
render_mode blend_add;
// Une paire d'yeux dans le noir. Tout est calculé : la forme, la pupille et la lueur.
uniform vec4 tint : source_color = vec4(1.0, 0.45, 0.08, 1.0);
uniform float open = 1.0;       // 0 : fermés. Réglé par Eyes.cs.
uniform vec2 look = vec2(0.0);  // Où ils regardent, de -1 à 1. Réglé par Eyes.cs.
uniform float aspect = 2.4;     // Largeur / hauteur du rectangle. Réglé par Eyes.cs.
uniform float spacing = 0.62;   // Du centre à chaque œil. 0 : un seul œil.
uniform float size = 0.42;      // La moitié de la largeur d'un œil.
uniform float tilt = 0.35;      // Plus c'est grand, plus ils ont l'air en colère.
uniform float slit = 0.13;      // La largeur de la pupille.

vec4 eye(vec2 p, float side) {
	// side vaut -1 à gauche et 1 à droite : les deux yeux penchent vers le milieu.
	float a = tilt * side;
	p = mat2(vec2(cos(a), sin(a)), vec2(-sin(a), cos(a))) * p / size;
	float bend = 1.0 - p.x * p.x; // 1 au milieu, 0 aux coins.
	float top = bend * 0.42 * open; // La paupière du haut, plus plate : c'est elle qui rend le regard dur.
	float bottom = bend * 0.62 * open;
	float inside = min(top + p.y, bottom - p.y);
	float shape = smoothstep(0.0, 0.09, inside) * step(abs(p.x), 1.0);

	vec2 iris = p - vec2(look.x * 0.4, 0.08 + look.y * 0.1);
	float pupil = smoothstep(slit, slit * 0.45, abs(iris.x) + iris.y * iris.y * 0.35);
	float glow = exp(-dot(iris, iris) * 2.2);
	// Des fibres qui partent de la pupille, et un bord sombre : sans eux, l'œil paraît plat.
	float angle = atan(iris.y, iris.x);
	float fibers = 0.8 + 0.2 * sin(angle * 23.0 + sin(angle * 7.0) * 2.0);
	float rim = smoothstep(0.0, 0.3, inside);
	vec3 color = mix(tint.rgb * 0.3, tint.rgb * 1.2 + vec3(0.25, 0.2, 0.05), glow * glow) * fibers * (0.35 + 0.65 * rim);
	float halo = exp(-dot(p, p) * 1.6) * 0.22 * open;
	return vec4(color, max(shape * (1.0 - pupil * 0.96), halo * (1.0 - shape)));
}

void fragment() {
	vec2 p = (UV - 0.5) * vec2(aspect, 1.0) * 2.0;
	vec4 result;
	if (spacing == 0.0) result = eye(p, 0.0);
	else {
		float side = p.x < 0.0 ? -1.0 : 1.0;
		result = eye(p - vec2(spacing * side, 0.0), side);
	}
	// La lueur s'efface avant les bords du rectangle.
	vec2 edge = smoothstep(vec2(0.5), vec2(0.36), abs(UV - 0.5));
	COLOR = vec4(result.rgb, result.a * edge.x * edge.y * smoothstep(0.0, 0.25, open));
}
