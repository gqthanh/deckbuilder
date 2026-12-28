using Godot;

namespace Deckbuilder;

/// <summary>Un coup d'épée qui traverse la cible, avec des étincelles.</summary>
public partial class Slash : AttackEffect
{
    /// <summary>Durée du trait, de son apparition à sa disparition, en secondes.</summary>
    [Export] public float SweepTime { get; set; } = 0.3f;

    public override async Task Play(Vector2 from, Vector2 to)
    {
        GlobalPosition = to; // Tout se passe sur la cible : le point de départ ne sert pas ici.

        // Le matériau est « local to scene » : chaque coup a le sien, et sa propre progression.
        var cut = GetNode<ColorRect>("Cut");
        CreateTween().TweenProperty(cut.Material, "shader_parameter/progress", 1f, SweepTime);

        // L'impact tombe quand la lame arrive au milieu de la cible.
        await ToSignal(GetTree().CreateTimer(SweepTime * 0.3, processAlways: false), SceneTreeTimer.SignalName.Timeout);
        
        var sparks = GetNode<CpuParticles2D>("Sparks");
        sparks.Emitting = true;
        sparks.Finished += QueueFree;
    }
}
