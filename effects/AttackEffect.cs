using Godot;

namespace Deckbuilder;

/// <summary>Un effet d'attaque, posé dans la scène le temps d'un coup.</summary>
public abstract partial class AttackEffect : Node2D
{
    /// <summary>Joue l'effet entre deux points de l'écran. La tâche se termine à l'impact.</summary>
    public abstract Task Play(Vector2 from, Vector2 to);
}
