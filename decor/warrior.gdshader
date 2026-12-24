shader_type canvas_item;
// Anime un personnage peint à partir d'une seule image.
// Le masque dit où agir : rouge = tissu libre, vert = braises, bleu = yeux.
uniform sampler2D mask : filter_linear_mipmap;
uniform float breath : hint_range(0.0, 0.03) = 0.011;
uniform float cape : hint_range(0.0, 0.04) = 0.016;
uniform float embers : hint_range(0.0, 1.5) = 0.8;
uniform float speed : hint_range(0.0, 3.0) = 1.0;
uniform vec3 glow_color : source_color = vec3(1.0, 0.45, 0.1);
uniform vec3 eye_color : source_color = vec3(0.9, 0.2, 0.08);

// Zone des yeux, en fraction de l'image : tout ce qui y brille bat au rythme des yeux. 0 = désactivé.
uniform vec2 eyes_center = vec2(0.5, 0.15);
uniform float eyes_radius : hint_range(0.0, 0.2) = 0.0;

// La teinte que Godot donne au nœud (Modulate) : le flash des dégâts et la disparition en dépendent.
varying vec4 tint;

void vertex() {
	tint = COLOR;
}

void fragment() {
	float t = TIME * speed;

	// Respiration : rien sous les genoux, le maximum aux épaules. UV.y = 0 en haut.
	float height = smoothstep(0.72, 0.3, UV.y);
	vec2 offset = vec2(0.25, 1.0) * sin(t * 1.8) * breath * height;

	// Cape : une onde qui part du corps vers les pointes, plus une seconde pour casser la régularité.
	float loose = texture(mask, UV).r;
	float along = (1.0 - UV.x) * 7.0 + UV.y * 5.0;
	offset.y += sin(t * 2.3 - along) * cape * loose;
	offset.x += sin(t * 1.5 - along * 0.8) * cape * 0.7 * loose;

	// On déplace le point où on LIT l'image : le dessin semble bouger dans l'autre sens.
	vec2 uv = UV + offset;
	vec4 color = texture(TEXTURE, uv);
	vec2 glow = texture(mask, uv).gb;

	// Braises : chaque fissure a son propre décalage. Yeux : un battement plus lent.
	float beat = sin(t * 1.3);
	float pulse = sin(t * 2.1 + uv.x * 9.0 + uv.y * 5.0) * 0.7 + sin(t * 5.3 + uv.x * 14.0) * 0.3;
	if (distance(uv, eyes_center) < eyes_radius) {
		pulse = beat;
	}
	color.rgb += glow_color * glow.x * pulse * embers * 0.6;
	color.rgb += eye_color * glow.y * beat * embers * 0.5;

	COLOR = vec4(clamp(color.rgb, 0.0, 1.0), color.a) * tint;
}
