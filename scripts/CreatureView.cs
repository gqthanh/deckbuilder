using Deckbuilder.Core;
using Godot;

namespace Deckbuilder;

/// <summary>Le héros ou un ennemi : portrait, PV, armure, états et intention.</summary>
public partial class CreatureView : Control
{
    private ProgressBar _hpBar = null!;
    private Label _hpText = null!;
    private Control _blockBadge = null!;
    private Label _blockText = null!;
    private Container _statuses = null!;
    private Container _intent = null!;
    private Panel _highlight = null!;
    private Color _color = Colors.White;
    
    /// <summary>Coché dans l'inspecteur : le portrait est déjà peint dans la scène, on n'y touche pas.</summary>
    [Export] public bool Painted { get; set; }
    
    protected TextureRect Portrait { get; private set; } = null!;
    protected Vector2 PortraitHome { get; private set; }

    public Creature Creature { get; private set; } = null!;
    
    /// <summary>Le centre du portrait à l'écran : ce que visent les effets.</summary>
    public Vector2 Center => Portrait.GetGlobalRect().GetCenter();

    public bool Highlighted { set => _highlight.Visible = value; }
    
    /// <summary>La zone de clic est le cadre orange : une scène l'agrandit pour un grand ennemi.</summary>
    public bool Contains(Vector2 point) => _highlight.GetGlobalRect().HasPoint(point);

    public override void _Ready()
    {
        Portrait = GetNode<TextureRect>("%Portrait");
        _hpBar = GetNode<ProgressBar>("%HpBar");
        _hpText = GetNode<Label>("%HpText");
        _blockBadge = GetNode<Control>("%BlockBadge");
        _blockText = GetNode<Label>("%BlockText");
        _statuses = GetNode<Container>("%Statuses");
        _intent = GetNode<Container>("%Intent");
        _highlight = GetNode<Panel>("%Highlight");
        PortraitHome = Portrait.Position;
    }

    public void Setup(Creature creature, string icon, Color color)
    {
        _color = color;
        Creature = creature;
        GetNode<Label>("%CreatureName").Text = creature.Name;
        if (!Painted)
        {
            Portrait.Texture = Icons.Load(icon);
            Portrait.SelfModulate = color;
        }
        // Portrait.Modulate = color;
        Show(creature.Snapshot(), animate: false);
    }

    /// <summary>Affiche un état précis, qui n'est pas forcément l'état final du combat.</summary>
    public void Show(CreatureState state, bool animate = true)
    {
        _hpBar.MaxValue = state.MaxHp;
        if (animate) CreateTween().TweenProperty(_hpBar, "value", state.Hp, 0.2);
        else _hpBar.Value = state.Hp;
        _hpText.Text = $"{state.Hp} / {state.MaxHp}";

        _blockBadge.Visible = state.Block > 0;
        _blockText.Text = state.Block.ToString();

        if (Creature is Enemy)
        {
            var frozen = state.Statuses.ContainsKey(Status.Frost);
            if (Painted) ((ShaderMaterial)Portrait.Material).SetShaderParameter("frost", frozen ? 1f : 0f);
            else Portrait.SelfModulate = frozen ? Icons.Frost : _color;
        }
        Empty(_statuses);
        foreach (var (status, amount) in state.Statuses)
        {
            var (icon, color) = Icons.Of(status);
            _statuses.AddChild(Icons.Badge(icon, color, amount.ToString(), $"{status.Name()} : {status.Help()}"));
        }
    }

    /// <summary>Annonce la prochaine action, avec les dégâts réellement prévus contre le joueur.</summary>
    public void ShowIntent(Enemy enemy, Creature player)
    {
        Empty(_intent);
        foreach (var effect in enemy.NextMove.Effects)
        {
            var (icon, color, text) = effect switch
            {
                DamageEffect d => ("crossed-swords", Icons.Pain,
                    DamageRules.Compute(d.Amount, enemy, player) + (d.Times > 1 ? $" × {d.Times}" : "")),
                BlockEffect => ("shield", Icons.Steel, ""),
                StatusEffect s => (Icons.Of(s.Status).Icon, Icons.Of(s.Status).Color, ""),
                HealEffect => ("healing", Icons.Heal, ""),
                _ => ("perspective-dice-six-faces-random", Colors.White, ""),
            };
            _intent.AddChild(Icons.Badge(icon, color, text, $"{enemy.NextMove.Name} : {effect.Describe(enemy)}", size: 30));
        }
    }

    public void HideIntent() => Empty(_intent);

    /// <summary>Petit bond vers l'adversaire au moment d'agir.</summary>
    public async Task Lunge(float direction)
    {
        var tween = CreateTween().SetTrans(Tween.TransitionType.Quad);
        tween.TweenProperty(Portrait, "position", PortraitHome + new Vector2(28 * direction, 0), 0.1);
        tween.TweenProperty(Portrait, "position", PortraitHome, 0.16);
        // Un signal Godot s'attend avec await : ici, la fin de l'animation.
        await ToSignal(tween, Tween.SignalName.Finished);
    }

    public void Flash(Color color)
    {
        Portrait.Modulate = color.Lightened(0.4f) * 1.6f;
        CreateTween().TweenProperty(Portrait, "modulate", Colors.White, 0.3);
    }

    public void FloatText(string text, Color color)
    {
        var label = new Label { Text = text, ThemeTypeVariation = "NumberLabel", ZIndex = 20 };
        label.AddThemeFontSizeOverride("font_size", 34);
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeColorOverride("font_outline_color", new Color("1a1014"));
        label.AddThemeConstantOverride("outline_size", 10);
        AddChild(label);
        label.ResetSize();
        label.Position = new Vector2((Size.X - label.Size.X) / 2 + GD.RandRange(-30, 30), 100);

        var tween = label.CreateTween().SetParallel();
        tween.TweenProperty(label, "position:y", 40f, 0.8).SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Cubic);
        tween.TweenProperty(label, "modulate:a", 0f, 0.35).SetDelay(0.45);
        tween.Chain().TweenCallback(Callable.From(label.QueueFree));
    }

    public async Task Die()
    {
        HideIntent();
        var tween = CreateTween();
        tween.TweenProperty(this, "modulate:a", 0f, 0.35);
        await ToSignal(tween, Tween.SignalName.Finished);
        // On garde sa place dans le conteneur : les autres ennemis ne bougent pas sous la souris.
        MouseFilter = MouseFilterEnum.Ignore;
    }

    private static void Empty(Node container)
    {
        foreach (var child in container.GetChildren())
        {
            container.RemoveChild(child);
            child.QueueFree();
        }
    }
}
