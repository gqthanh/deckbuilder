using Deckbuilder.Core;
using Godot;

namespace Deckbuilder;

/// <summary>
/// Une carte à l'écran. La racine reste à sa place dans la main et reçoit la souris ;
/// seul l'enfant « Visual » se soulève. Sans cela, la carte s'échapperait de sous le
/// curseur en montant et le survol clignoterait.
/// </summary>
public partial class CardView : Control
{
    /// <summary>Émis quand le joueur appuie sur la carte.</summary>
    [Signal] public delegate void GrabbedEventHandler(CardView view);

    private Control _visual = null!;
    private Label _description = null!;
    private Label _cost = null!;
    private Tween? _tween;
    private bool _lifted;

    public Card Card { get; private set; } = null!;

    /// <summary>Le point d'où part la flèche de visée.</summary>
    public Vector2 ArrowOrigin => _visual.GetGlobalTransform() * new Vector2(Size.X / 2, 0);

    public override void _Ready()
    {
        _visual = GetNode<Control>("%Visual");
        _description = GetNode<Label>("%Description");
        _cost = GetNode<Label>("%Cost");
        MouseEntered += () => { if (!_lifted) Raise(true); };
        MouseExited += () => { if (!_lifted) Raise(false); };
    }

    /// <summary>À appeler une fois la carte ajoutée à la scène : avant, _Ready n'a pas eu lieu.</summary>
    public void Setup(Card card, Creature owner)
    {
        Card = card;
        GetNode<Label>("%Title").Text = card.Data.Name;
        _cost.Text = card.Data.Cost.ToString();

        var color = card.Data.Type switch
        {
            CardType.Attack => new Color("c8553d"),
            CardType.Skill => new Color("4f8fa8"),
            _ => new Color("d1a63f"),
        };
        var (rarityName, rarityColor) = card.Data.Rarity switch
        {
            Rarity.Rare => ("Rare", new Color("4a90e2")),
            Rarity.Epic => ("Épique", new Color("a855f7")),
            Rarity.Legendary => ("Légendaire", new Color("ff9f1c")),
            _ => ("Commune", new Color("9aa0a6")),
        };
        ((StyleBoxFlat)GetNode<Panel>("%RarityGem").GetThemeStylebox("panel")).BgColor = rarityColor;
        
        var icon = GetNode<TextureRect>("%Icon");
        icon.Texture = Icons.Load(card.Data.Icon);
        icon.SelfModulate = color.Lightened(0.35f);
        ((StyleBoxFlat)GetNode<Panel>("%Frame").GetThemeStylebox("panel")).BorderColor = color;

        TooltipText = string.Join("\n", card.Data.Effects.OfType<StatusEffect>()
            .Select(e => $"{e.Status.Name()} : {e.Status.Help()}").Prepend(rarityName));
        Refresh(owner, playable: true);
    }

    /// <summary>La Force ou la Faiblesse changent les nombres écrits sur la carte.</summary>
    public void Refresh(Creature owner, bool playable)
    {
        _description.Text = Card.Data.Describe(owner);
        _visual.Modulate = playable ? Colors.White : new Color(0.6f, 0.6f, 0.65f);
    }

    /// <summary>Maintient la carte soulevée pendant que le joueur choisit quoi en faire.</summary>
    public void SetLifted(bool lifted)
    {
        _lifted = lifted;
        Raise(lifted);
    }

    /// <summary>Fait suivre la souris à la carte.</summary>
    public void Follow(Vector2 mouse)
    {
        _tween?.Kill();
        _visual.GlobalPosition = mouse - Size / 2;
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
            EmitSignal(SignalName.Grabbed, this);
    }

    private void Raise(bool up)
    {
        ZIndex = up ? 10 : 0;
        _tween?.Kill();
        _tween = CreateTween().SetParallel().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        _tween.TweenProperty(_visual, "position", up ? new Vector2(0, -14) : Vector2.Zero, 0.12);
        _tween.TweenProperty(_visual, "scale", up ? Vector2.One * 1.18f : Vector2.One, 0.12);
        // Redresse la carte, que la main incline en éventail.
        _tween.TweenProperty(_visual, "rotation", up ? -Rotation : 0f, 0.12);
    }
}
