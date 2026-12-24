shader_type canvas_item;
render_mode blend_add;
// Des ronds dans l'eau, écrasés par la perspective : le rectangle est plus large que haut.
uniform vec4 tint : source_color = vec4(0.5, 0.75, 0.85, 1.0);
uniform float strength = 0.4;

void fragment() {
  float d = length((UV - 0.5) * 2.0);
  float rings = 0.0;
  for (int i = 0; i < 3; i++) {
    float age = fract(TIME * 0.45 + float(i) / 3.0);
    rings += smoothstep(0.07, 0.0, abs(d - age)) * (1.0 - age);
  }
  COLOR = vec4(tint.rgb, rings * strength * smoothstep(1.0, 0.7, d));
}
