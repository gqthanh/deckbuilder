shader_type canvas_item;
// Anime un ennemi peint à partir d'une seule image. Chaque ennemi règle ces valeurs dans sa scène.
// Le masque dit où agir : rouge = partie qui se balance, vert = braises, bleu = yeux.
uniform sampler2D mask : filter_linear_mipmap;
uniform float speed : hint_range(0.0, 3.0) = 1.0;
uniform float breath : hint_range(0.0, 0.03) = 0.014;
// La respiration commence à cette hauteur : en dessous, les pattes restent posées. 0 = haut de l'image, 1 = bas.
// 1.5 : plus rien n'est posé, tout le corps monte et descend, comme en vol.
uniform float still_below : hint_range(0.0, 1.5) = 0.7;
uniform float sway : hint_range(0.0, 0.1) = 0.03;
uniform float sway_speed : hint_range(0.0, 8.0) = 1.4;
// Balancement de gauche à droite, pour ce qui pend au bout d'une chaîne.
uniform float swing : hint_range(0.0, 0.1) = 0.0;
uniform float ripple : hint_range(0.0, 0.03) = 0.006;
uniform float embers : hint_range(0.0, 1.5) = 0.9;
// Réglé par CreatureView : 1 quand l'ennemi porte du Gel.
uniform float frost : hint_range(0.0, 1.0) = 0.0;
// Réglé par EnemyView à la mort : 0 = intact, 1 = parti en cendres.
uniform float dissolve : hint_range(0.0, 1.0) = 0.0;
uniform vec3 glow_color : source_color = vec3(1.0, 0.45, 0.1);
uniform vec3 eye_color : source_color = vec3(1.0, 0.5, 0.1);

// La teinte que Godot donne au nœud (Modulate) : le flash et la disparition en dépendent.
varying vec4 tint;
// Décalage tiré de la position à l'écran : deux loups côte à côte ne bougent pas en même temps.
varying flat float phase;

// Éclaircir ajoute de la lumière ; assombrir multiplie, sinon le jaune des braises virerait au vert.
vec3 shine(vec3 color, vec3 glow, float amount) {
	return (color + glow * max(amount, 0.0) * 0.6) * (1.0 + min(amount, 0.0) * 0.4);
}

float hash(vec2 p) {
	return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453);
}

// Des taches aléatoires aux bords doux, entre 0 et 1. Le même bruit que pour les cartes qui se dissolvent.
float noise(vec2 p) {
	vec2 cell = floor(p);
	vec2 f = smoothstep(0.0, 1.0, fract(p));
	return mix(
		mix(hash(cell), hash(cell + vec2(1.0, 0.0)), f.x),
		mix(hash(cell + vec2(0.0, 1.0)), hash(cell + vec2(1.0, 1.0)), f.x), f.y);
}

void vertex() {
	tint = COLOR;
	phase = MODEL_MATRIX[3].x * 0.013;
}

void fragment() {
	float t = TIME * speed + phase;

	// Respiration : rien sous le ventre, le maximum en haut du dos.
	float height = smoothstep(still_below, still_below - 0.45, UV.y);
	vec2 offset = vec2(0.2, 1.0) * sin(t * 2.0) * breath * height;

	// Balancement : le masque rouge grandit de la base vers la pointe, donc la pointe bouge le plus.
	float loose = texture(mask, UV).r;
	offset.y += sin(t * sway_speed) * sway * loose;
	offset.x += sin(t * sway_speed) * swing * loose;
	// Frémissement des poils : une petite onde qui court le long du corps.
	offset += vec2(0.6, 1.0) * sin(t * 3.1 - UV.x * 16.0) * ripple * loose;

	// On déplace le point où on LIT l'image : le dessin semble bouger dans l'autre sens.
	vec2 uv = UV + offset;
	vec4 color = texture(TEXTURE, uv);
	vec2 glow = texture(mask, uv).gb;

	// Braises : chaque fissure a son propre décalage. Yeux : un battement plus lent.
	float pulse = sin(t * 2.1 + uv.x * 9.0 + uv.y * 5.0) * 0.7 + sin(t * 5.3 + uv.x * 14.0) * 0.3;
	color.rgb = shine(color.rgb, glow_color, glow.x * pulse * embers * (1.0 - 0.6 * frost));
	color.rgb = shine(color.rgb, eye_color, glow.y * sin(t * 1.3) * embers * 0.6);

	// Gel : on garde les ombres et les lumières du dessin, on remplace ses couleurs par des bleus.
	float light = dot(color.rgb, vec3(0.35, 0.5, 0.15));
	color.rgb = mix(color.rgb, light * vec3(0.55, 1.15, 1.7) + vec3(0.0, 0.02, 0.06), frost * 0.85);

	// Mort : le corps brûle de la tête vers les pieds, avec un liseré de la couleur de ses braises.
	if (dissolve > 0.0) {
		float burn = UV.y * 0.6 + noise(UV * 26.0) * 0.4;
		float edge = mix(-0.12, 1.02, dissolve);
		color.rgb = mix(glow_color * 1.6, color.rgb, smoothstep(edge, edge + 0.07, burn));
		color.a *= step(edge, burn);
	}

	COLOR = vec4(clamp(color.rgb, 0.0, 1.0), color.a) * tint;
}
