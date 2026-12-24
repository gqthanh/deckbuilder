using Godot;

namespace Deckbuilder;

/// <summary>
/// Une torche : la flamme est un shader, ce script ne s'occupe que de la lumière,
/// qui vacille au hasard mais sans à-coups grâce à un bruit continu.
/// </summary>
public partial class Torch : Node2D
{
    [Export] public float Flicker { get; set; } = 0.35f;

    private readonly FastNoiseLite _noise = new() { Frequency = 1.6f };
    private Sprite2D _glow = null!;
    private Vector2 _glowScale;
    private float _glowAlpha;
    private double _time;

    public override void _Ready()
    {
        _glow = GetNode<Sprite2D>("Glow");
        _glowScale = _glow.Scale;
        _glowAlpha = _glow.Modulate.A;
        _time = GD.Randf() * 100;

        // Chaque torche a sa copie du matériau, sinon elles partageraient le même décalage.
        var flame = GetNode<ColorRect>("Flame");
        flame.Material = (Material)flame.Material.Duplicate();
        ((ShaderMaterial)flame.Material).SetShaderParameter("offset", GD.Randf() * 50);
    }

    public override void _Process(double delta)
    {
        _time += delta;
        // GetNoise1D varie entre -1 et 1 environ.
        var light = 1 + _noise.GetNoise1D((float)_time * 2.2f) * Flicker;
        _glow.Scale = _glowScale * (0.85f + 0.15f * light);
        _glow.Modulate = _glow.Modulate with { A = _glowAlpha * light };
    }
}
