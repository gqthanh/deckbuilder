using Godot;

namespace Deckbuilder;

/// <summary>Une traînée devant l'épée, puis une entaille sur la cible.</summary>
public partial class Slash : AttackEffect
{
    public override async Task Play(Vector2 from, Vector2 to)
    {
        GlobalPosition = to;
        var trail = GetNode<Node2D>("Trail");
        trail.GlobalPosition = from;

        Sweep(trail.GetNode<ColorRect>("Arc"), 0.26);
        await ToSignal(GetTree().CreateTimer(0.1), SceneTreeTimer.SignalName.Timeout);

        var sparks = GetNode<CpuParticles2D>("Sparks");
        sparks.Emitting = true;
        sparks.Finished += QueueFree;
        Sweep(GetNode<ColorRect>("Cut"), 0.24);
    }

    private void Sweep(ColorRect arc, double duration)
    {
        arc.Show();
        // Le matériau est « local to scene » : chaque entaille a le sien, et sa propre progression.
        CreateTween().TweenProperty(arc.Material, "shader_parameter/progress", 1f, duration);
    }
}
