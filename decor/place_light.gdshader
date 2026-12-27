shader_type canvas_item;
// Fait vivre la lumière déjà peinte dans un fond : il n'y a ni masque ni image en plus.
// Le shader cherche les pixels proches d'une couleur (« key ») et les fait respirer.
// Braises : key orange. Glace : key bleu pâle.
uniform vec3 key = vec3(1.0, -0.6, -0.6);
uniform float from : hint_range(0.0, 1.0) = 0.25;
uniform float to : hint_range(0.0, 1.0) = 0.6;
uniform float strength : hint_range(0.0, 1.0) = 0.35;
uniform float speed : hint_range(0.0, 3.0) = 0.8;
// Petites étincelles sur les zones les plus claires (la glace).
uniform float glints : hint_range(0.0, 1.0) = 0.0;
// Air chaud : la zone où l'image tremble, en UV (x, y, largeur, hauteur).
uniform vec4 heat_zone = vec4(0.0, 0.0, 1.0, 1.0);
uniform float heat : hint_range(0.0, 0.01) = 0.0;

// La teinte du nœud (Modulate) : sans elle, régler Modulate n'aurait aucun effet.
varying vec4 tint;

void vertex() { tint = COLOR; }

// Un hasard en nombres entiers : sin() perd en précision sur certaines cartes graphiques.
float hash(vec2 p) {
	uvec2 q = uvec2(ivec2(floor(p)) + 32768) * uvec2(1597334677u, 3812015801u);
	return float(((q.x ^ q.y) * 1597334677u) >> 8u) / 16777215.0;
}

float noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x),
		mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y);
}

void fragment() {
	vec2 zone = (UV - heat_zone.xy) / heat_zone.zw;
	vec2 border = smoothstep(0.0, 0.25, zone) * smoothstep(1.0, 0.75, zone);
	float shake = (noise(vec2(UV.x * 40.0, UV.y * 30.0 + TIME * 2.5)) - 0.5) * heat * border.x * border.y;
	vec3 color = texture(TEXTURE, UV + vec2(shake, 0.0)).rgb;

	float amount = smoothstep(from, to, dot(color, key));
	// Le bruit glisse lentement : toutes les fissures ne s'allument pas ensemble.
	float pulse = noise(UV * vec2(7.0, 4.0) + vec2(TIME * 0.15, -TIME * 0.4) * speed) * 2.0 - 1.0;
	color *= 1.0 + amount * pulse * strength;

	// Un point par case de la grille, qui s'allume à son propre moment.
	vec2 grid = UV * vec2(96.0, 54.0);
	float seed = hash(grid);
	float spot = smoothstep(0.28, 0.0, length(fract(grid) - 0.5));
	float flash = pow(max(sin(TIME * speed * (0.6 + seed) + seed * 60.0), 0.0), 14.0) * step(0.8, seed);
	color += spot * flash * amount * glints * vec3(0.7, 0.9, 1.0);

	COLOR = vec4(color, 1.0) * tint;
}
