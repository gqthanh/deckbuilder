using Godot;

namespace Deckbuilder;

/// <summary>Vole jusqu'à la cible, puis éclate. Son apparence est entièrement dans la scène.</summary>
public partial class Projectile : AttackEffect
{
    /// <summary>En secondes, quelle que soit la distance.</summary>
    [Export] public float FlightTime { get; set; } = 0.28f;

    public override async Task Play(Vector2 from, Vector2 to)
    {
        GlobalPosition = from;
        Rotation = from.AngleToPoint(to); // La scène est dessinée tournée vers la droite.

        var body = GetNode<Node2D>("Body");
        body.Scale = Vector2.One * 0.3f;
        var tween = CreateTween().SetParallel();
        tween.TweenProperty(body, "scale", Vector2.One, FlightTime * 0.4);
        tween.TweenProperty(this, "global_position", to, FlightTime)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        await ToSignal(tween, Tween.SignalName.Finished);

        body.Hide();
        GetNode<CpuParticles2D>("Trail").Emitting = false;
        var burst = GetNode<CpuParticles2D>("Burst");
        burst.Emitting = true;

        var flash = GetNode<Sprite2D>("Flash");
        flash.Show();
        var fade = CreateTween().SetParallel();
        fade.TweenProperty(flash, "scale", flash.Scale * 1.8f, 0.25);
        fade.TweenProperty(flash, "modulate:a", 0f, 0.25);

        // L'effet se supprime quand ses dernières particules sont mortes.
        burst.Finished += QueueFree;
    }
}
