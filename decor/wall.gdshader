shader_type canvas_item;
// Le mur, éclairé par la torche. On multiplie l'image : ce qui est noir reste noir, donc la
// lumière n'entre jamais dans les trous.
uniform float fire = 0.5; // Réglé par Wall.cs, de 0 (presque éteinte) à 1.
uniform vec2 torch = vec2(0.557, 0.27);
uniform vec4 tint : source_color = vec4(1.0, 0.5, 0.2, 1.0);

void fragment() {
	vec2 d = (UV - torch) * vec2(1.777, 1.0);
	float near = exp(-dot(d, d) * 9.0);
	float far = exp(-dot(d, d) * 1.6);
	COLOR.rgb *= 0.8 + tint.rgb * fire * (near * 2.0 + far * 0.9);
}
