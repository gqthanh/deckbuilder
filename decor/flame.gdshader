shader_type canvas_item;
render_mode blend_add;
// Une flamme calculée : du bruit qui monte, découpé par une silhouette en goutte.
uniform float speed = 1.0;
uniform float offset = 0.0; // Décale le temps, pour que deux torches ne bougent pas ensemble.

float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }

float noise(vec2 p) {
  vec2 i = floor(p), f = fract(p);
  f = f * f * (3.0 - 2.0 * f);
  return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x),
    mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y);
}

void fragment() {
  float t = mod(TIME * speed + offset, 200.0);
  float h = 1.0 - UV.y; // 0 à la base, 1 à la pointe
  float x = (UV.x - 0.5) * 2.0;
  // Plus on monte, plus la flamme ondule.
  x += (noise(vec2(UV.x * 2.0, UV.y * 2.5 + t * 2.2)) - 0.5) * 1.5 * h;
  float width = 0.62 * pow(1.0 - h, 0.65) * smoothstep(-0.12, 0.16, h);
  float licks = noise(vec2(x * 4.0, UV.y * 5.0 + t * 3.6)) * 0.6 + noise(vec2(x * 9.0, UV.y * 9.0 + t * 5.0)) * 0.4;
  float body = smoothstep(0.0, 0.32, width - abs(x) - licks * h * 0.45);
  float heart = smoothstep(0.15, 0.6, width - abs(x) - h * 0.35);
  vec3 color = mix(vec3(0.85, 0.16, 0.02), vec3(1.0, 0.52, 0.10), body);
  color = mix(color, vec3(1.0, 0.88, 0.52), heart);
  COLOR = vec4(color, body * smoothstep(1.0, 0.6, h));
}
