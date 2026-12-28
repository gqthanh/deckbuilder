using Godot;

namespace Deckbuilder;

/// <summary>
/// Le mur de la page d'accueil. Une seule valeur, la force de la torche, commande la flamme, la
/// lumière sur la pierre et l'audace des yeux : c'est ce qui donne l'impression d'une même scène.
/// </summary>
public partial class Wall : Control
{
    private readonly FastNoiseLite _noise = new() { Frequency = 1, Seed = (int)(GD.Randi() % 1000) };
    private ShaderMaterial _stones = null!;
    private Control _flame = null!;
    private CanvasItem _glow = null!;
    private List<Eyes> _eyes = [];
    private float _time;

    public override void _Ready()
    {
        _stones = (ShaderMaterial)GetNode<TextureRect>("Stones").Material;
        _flame = GetNode<Control>("Flame");
        _glow = GetNode<CanvasItem>("Glow");
        _eyes = GetNode("Eyes").GetChildren().OfType<Eyes>().ToList();
    }

    public override void _Process(double delta)
    {
        _time += (float)delta;
        // Une vague lente, où la flamme meurt puis renaît, et un tremblement rapide par-dessus.
        var slow = 0.45f + 0.75f * _noise.GetNoise1D(_time * 0.16f);
        var quick = 0.12f * _noise.GetNoise1D(500 + _time * 3.5f);
        var fire = Mathf.Clamp(slow + quick, 0.04f, 1);

        _stones.SetShaderParameter("fire", fire);
        _flame.Scale = new Vector2(0.55f + 0.45f * fire, 0.25f + 0.75f * fire);
        _flame.Modulate = _flame.Modulate with { A = Mathf.Min(1, 0.35f + fire) };
        _glow.Modulate = _glow.Modulate with { A = 0.05f + 0.3f * fire };
        foreach (var eyes in _eyes) eyes.Fire = fire;
    }
}
