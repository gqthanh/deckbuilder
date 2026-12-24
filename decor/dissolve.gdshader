shader_type canvas_item;
// 0 = carte intacte, 1 = carte disparue.
uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform vec4 edge_color : source_color = vec4(0.35, 0.95, 1.0, 1.0);

float hash(vec2 p) {
    return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453);
}

// Des taches aléatoires aux bords doux, entre 0 et 1.
float noise(vec2 p) {
    vec2 cell = floor(p);
    vec2 f = smoothstep(0.0, 1.0, fract(p));
    return mix(
        mix(hash(cell), hash(cell + vec2(1.0, 0.0)), f.x),
        mix(hash(cell + vec2(0.0, 1.0)), hash(cell + vec2(1.0, 1.0)), f.x), f.y);
}

void fragment() {
    float n = noise(FRAGCOORD.xy / 9.0);
    float edge = mix(-0.15, 1.01, progress);
    COLOR.rgb = mix(edge_color.rgb, COLOR.rgb, smoothstep(edge, edge + 0.15, n));
    COLOR.a *= step(edge, n);
}
