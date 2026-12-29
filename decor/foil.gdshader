shader_type canvas_item;
render_mode blend_add; // On ajoute de la lumière : le reflet n'assombrit jamais la carte.
// Le reflet irisé des cartes légendaires.

uniform float strength : hint_range(0.0, 1.0) = 0.4;
uniform float speed : hint_range(0.0, 2.0) = 1.0;
// Le reflet dans le panneau de texte, par rapport au reste : il doit rester lisible.
uniform float text_strength : hint_range(0.0, 1.0) = 0.3;

// Le reflet sur le cadre : trop fort, il cacherait la couleur du type de carte.
uniform float border_strength : hint_range(0.0, 1.0) = 0.45;

// La teinte que Godot donne à la carte : une carte injouable est assombrie, son reflet aussi.
varying vec4 tint;

void vertex() {
	tint = COLOR;
}

// Une teinte de l'arc-en-ciel, de 0 à 1, puis ça recommence.
vec3 rainbow(float hue) {
	return 0.5 + 0.5 * cos(TAU * (hue + vec3(0.0, 0.33, 0.67)));
}

void fragment() {
	vec4 card = texture(TEXTURE, UV);
	float relief = dot(card.rgb, vec3(0.299, 0.587, 0.114));

	// La place sur l'écran compte autant que la place sur la carte :
	// le reflet glisse quand la carte bouge, comme si on l'inclinait.
	float diagonal = UV.x * 0.6 + UV.y * 0.9;
	float tilt = SCREEN_UV.x * 1.3 - SCREEN_UV.y * 0.8;

	// Les couleurs : de larges bandes, cassées par le relief de la pierre.
	vec3 colors = rainbow(diagonal + tilt + relief * 0.8 + TIME * 0.06 * speed);

	// L'éclat : une bande claire qui traverse la carte, puis attend avant de revenir.
	float sweep = fract(TIME * 0.22 * speed + tilt * 0.5) * 4.0 - 0.5;
	float shine = smoothstep(0.22, 0.0, abs(diagonal - sweep));

	// Le panneau de texte occupe la moitié basse de la carte.
	float area = mix(1.0, text_strength, smoothstep(0.485, 0.50, UV.y) * step(UV.y, 0.93));
	vec2 from_edge = min(UV, 1.0 - UV) * vec2(156.0, 218.0); // En pixels de carte.
	area *= mix(border_strength, 1.0, step(9.0, min(from_edge.x, from_edge.y)));
	float light = (0.45 + relief * 1.2 + shine * 0.9) * strength * area;
	COLOR = vec4(mix(colors, vec3(1.0), shine * 0.45) * light * tint.rgb, card.a * tint.a);
}
