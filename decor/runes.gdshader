shader_type canvas_item;
render_mode blend_add;
// Les runes s'allument l'une après l'autre autour de l'arche.
uniform vec4 tint : source_color = vec4(0.35, 0.95, 1.0, 1.0);

void fragment() {
  float around = atan(1.0 - UV.y, UV.x - 0.5);
  float wave = 0.5 + 0.5 * sin(around * 2.5 - TIME * 1.1);
  COLOR = vec4(tint.rgb, texture(TEXTURE, UV).a * mix(0.22, 0.95, pow(wave, 2.0)));
}
