using Godot;

namespace Deckbuilder;

/// <summary>
/// Des yeux dans un trou du mur. Ils s'ouvrent, suivent la souris, clignent, puis disparaissent.
/// Le shader les dessine ; ce script ne décide que de l'ouverture et de la direction du regard.
/// </summary>
public partial class Eyes : ColorRect
{
    /// <summary>Les secondes passées caché, au plus. Deux fois moins, au moins.</summary>
    [Export] public float HiddenTime { get; set; } = 8;

    /// <summary>Les secondes passées à observer, au plus.</summary>
    [Export] public float WatchTime { get; set; } = 7;

    /// <summary>Se cache quand la souris approche.</summary>
    [Export] public bool Shy { get; set; } = true;

    private const float ShyDistance = 90;

    private ShaderMaterial _material = null!;
    private bool _watching;
    private float _timeLeft;
    private float _blinkIn;
    private float _open;
    private Vector2 _look;

    /// <summary>La force de la torche, de 0 à 1. Donnée par Wall à chaque image.</summary>
    public float Fire { get; set; } = 1;

    public override void _Ready()
    {
        // Chaque paire a sa copie du matériau, sinon elles cligneraient toutes ensemble.
        _material = (ShaderMaterial)Material.Duplicate();
        Material = _material;
        _material.SetShaderParameter("aspect", Size.X / Size.Y);
        _timeLeft = (float)GD.RandRange(0.5, HiddenTime);
    }

    public override void _Process(double delta)
    {
        var elapsed = (float)delta;
        var mouse = GetGlobalMousePosition() - GetGlobalRect().GetCenter();

        // Dans le noir, ils sortent trois fois plus vite.
        _timeLeft -= !_watching && Fire < 0.35f ? elapsed * 3 : elapsed;
        if (_watching && Shy && mouse.Length() < ShyDistance) _timeLeft = 0;
        if (_timeLeft <= 0) Switch();

        // Un clignement : fermés pendant le dernier dixième de seconde du compte à rebours.
        _blinkIn -= elapsed;
        if (_blinkIn <= 0) _blinkIn = (float)GD.RandRange(1.5, 5.0);
        var target = _watching && _blinkIn > 0.12f ? 1f : 0f;

        // Ils s'ouvrent lentement et se ferment d'un coup.
        _open = Mathf.MoveToward(_open, target, elapsed * (target > _open ? 2.5f : 11f));
        _look = _look.Lerp((mouse / 350).LimitLength(), 1 - Mathf.Exp(-elapsed * 4));

        _material.SetShaderParameter("open", _open);
        _material.SetShaderParameter("look", _look);
    }

    private void Switch()
    {
        _watching = !_watching;
        var longest = _watching ? WatchTime : HiddenTime;
        _timeLeft = (float)GD.RandRange(longest / 2, longest);
    }
}
