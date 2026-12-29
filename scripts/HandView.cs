using Deckbuilder.Core;
using Godot;

namespace Deckbuilder;

/// <summary>La main du joueur : crée les cartes, les dispose en éventail et les fait partir.</summary>
public partial class HandView : Control
{
    private const float MaxSpacing = 150;

    [Export] public PackedScene CardScene { get; set; } = null!;

    [Signal] public delegate void CardGrabbedEventHandler(CardView view);

    private readonly List<CardView> _cards = [];

    public void Add(Card card, Creature owner, Vector2 from)
    {
        var view = CardScene.Instantiate<CardView>();
        AddChild(view);
        view.Setup(card, owner);
        view.GlobalPosition = from;
        view.Scale = Vector2.One * 0.2f;
        view.Grabbed += v => EmitSignal(SignalName.CardGrabbed, v);
        _cards.Add(view);
        Arrange();
    }

    public void Remove(Card card, Vector2 to)
    {
        var view = _cards.First(v => v.Card == card);
        _cards.Remove(view);
        FlyAway(view, to);
        Arrange();
    }

    public void Clear(Vector2 to)
    {
        foreach (var view in _cards) FlyAway(view, to);
        _cards.Clear();
    }

    public void Refresh(Combat combat, bool canAct)
    {
        foreach (var view in _cards)
            view.Refresh(combat.Player, canAct && view.Card.Data.Cost <= combat.Energy);
    }

    private void Arrange()
    {
        if (_cards.Count == 0) return;

        var cardSize = _cards[0].Size;
        var spacing = _cards.Count > 1
            ? Mathf.Min(MaxSpacing, (Size.X - cardSize.X) / (_cards.Count - 1))
            : 0;

        for (var i = 0; i < _cards.Count; i++)
        {
            // -1 pour la carte la plus à gauche, 0 au centre, +1 à droite.
            var offset = i - (_cards.Count - 1) / 2f;
            var position = new Vector2(
                (Size.X - cardSize.X) / 2 + offset * spacing,
                offset * offset * 2.5f);

            // Le tween appartient à la carte : il s'arrête tout seul si elle est supprimée.
            var tween = _cards[i].CreateTween().SetParallel()
                .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
            tween.TweenProperty(_cards[i], "position", position, 0.25);
            tween.TweenProperty(_cards[i], "rotation", offset * 0.025f, 0.25);
            tween.TweenProperty(_cards[i], "scale", Vector2.One, 0.25);
            MoveChild(_cards[i], i);
        }
    }

    private static void FlyAway(CardView view, Vector2 to)
    {
        view.MouseFilter = MouseFilterEnum.Ignore;
        var tween = view.CreateTween().SetParallel()
            .SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
        tween.TweenProperty(view, "global_position", to, 0.25);
        tween.TweenProperty(view, "scale", Vector2.One * 0.1f, 0.25);
        tween.TweenProperty(view, "modulate:a", 0f, 0.25);
        tween.Chain().TweenCallback(Callable.From(view.QueueFree));
    }
    
    /// <summary>Fait se dissoudre une carte qui quitte le combat.</summary>
    public void Dissolve(Card card)
    {
        var view = _cards.First(v => v.Card == card);
        _cards.Remove(view);
        view.MouseFilter = MouseFilterEnum.Ignore;
        view.Position += Vector2.Up * 190; // Au-dessus de la main.

        view.GetNode<Control>("%Foil").Hide(); // Il a déjà son shader, que la dissolution remplacerait.
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://decor/dissolve.gdshader") };
        material.SetShaderParameter("progress", 0f); // Sans valeur de départ, le tween échoue.
        view.Material = material;
        InheritMaterial(view);

        var tween = view.CreateTween();
        tween.TweenProperty(material, "shader_parameter/progress", 1f, 0.7);
        tween.TweenCallback(Callable.From(view.QueueFree));
        Arrange();
    }

    // Un shader ne touche que son propre nœud : les enfants doivent reprendre celui de la carte.
    private static void InheritMaterial(Node parent)
    {
        foreach (var child in parent.GetChildren())
        {
            if (child is CanvasItem item) item.UseParentMaterial = true;
            InheritMaterial(child);
        }
    }
}
