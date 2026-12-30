using Deckbuilder.Core;
using Godot;

namespace Deckbuilder;

/// <summary>
/// Une attitude du portrait, par rapport au repos. Offset en pixels, Lean en radians (positif : penché
/// vers l'adversaire), Stretch en proportion : (1.1, 0.9) élargit et tasse.
/// </summary>
public readonly record struct Pose(Vector2 Offset, float Lean, Vector2 Stretch)
{
    public static readonly Pose Rest = new(Vector2.Zero, 0, Vector2.One);
}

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
    
    /// <summary>La bulle montrée quand la créature se protège ou pare un coup.</summary>
    [Export] public PackedScene ShieldEffect { get; set; } = null!;

    /// <summary>Durée de la disparition d'un ennemi, ou de la chute du héros.</summary>
    protected const double DeathTime = 0.7;

    private Vector2 _portraitScale;
    private Control _shadow = null!;
    private float _shadowHome;
    private Tween? _motion;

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
        _portraitScale = Portrait.Scale;
        _shadow = GetNode<Control>("Shadow");
        _shadowHome = _shadow.Position.X;
    }

    /// <summary>Change la taille au repos. Le pivot du portrait est à ses pieds : ils restent au sol.</summary>
    protected void Resize(float scale)
    {
        _portraitScale = Vector2.One * scale;
        Portrait.Scale = _portraitScale;
        _shadow.PivotOffset = _shadow.Size / 2;
        _shadow.Scale = _portraitScale;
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

    // ---- Mouvements ---------------------------------------------------------------------

    /// <summary>Un seul mouvement à la fois : le nouveau coupe le précédent, d'où qu'il en soit.</summary>
    protected Tween RestartMotion()
    {
        _motion?.Kill();
        return _motion = CreateTween();
    }

    /// <summary>Ajoute une étape à la suite : position, inclinaison et taille y vont ensemble.</summary>
    protected void TweenPose(Tween tween, Pose pose, double seconds, Tween.TransitionType transition, Tween.EaseType ease)
    {
        // Un ennemi regarde à gauche : pour lui, se pencher en avant, c'est tourner dans l'autre sens.
        var lean = Creature is Enemy ? -pose.Lean : pose.Lean;
        tween.TweenProperty(Portrait, "position", PortraitHome + pose.Offset, seconds).SetTrans(transition).SetEase(ease);
        tween.Parallel().TweenProperty(Portrait, "rotation", lean, seconds).SetTrans(transition).SetEase(ease);
        tween.Parallel().TweenProperty(Portrait, "scale", _portraitScale * pose.Stretch, seconds).SetTrans(transition).SetEase(ease);
        // L'ombre suit au sol : elle glisse, mais ne saute pas.
        tween.Parallel().TweenProperty(_shadow, "position:x", _shadowHome + pose.Offset.X, seconds).SetTrans(transition).SetEase(ease);
    }

    /// <summary>Dernière étape de tous les mouvements : attendre un peu, puis reprendre sa place.</summary>
    protected void Stand(Tween tween, double delay, double seconds)
    {
        if (delay > 0) tween.TweenInterval(delay);
        tween.TweenCallback(Callable.From(ResetPose));
        TweenPose(tween, Pose.Rest, seconds, Tween.TransitionType.Quad, Tween.EaseType.Out);
    }

    /// <summary>Ce qui doit redevenir normal dès qu'une attaque se termine ou qu'un coup l'interrompt.</summary>
    protected virtual void ResetPose() => Portrait.ZIndex = 0;

    /// <summary>Encaisse un coup. Plus il coûte de PV, plus la créature recule.</summary>
    public void Recoil(int hpLost)
    {
        // Un quart de la vie en un coup donne le recul maximal ; un petit coup se voit quand même.
        var force = Mathf.Clamp(hpLost / (Creature.MaxHp * 0.25f), 0.4f, 1f);
        var away = Creature is Enemy ? 1 : -1;
        ResetPose();
        var tween = RestartMotion();
        TweenPose(tween, new Pose(new Vector2(26 * away, 0) * force, -0.13f * force, new Vector2(0.96f, 1.02f)), 0.05, Tween.TransitionType.Quad, Tween.EaseType.Out);
        TweenPose(tween, Pose.Rest, 0.32, Tween.TransitionType.Back, Tween.EaseType.Out);
    }

    /// <summary>Se ramasse derrière sa garde : armure gagnée, ou coup entièrement paré.</summary>
    public virtual void Guard()
    {
        // Sans await : la bulle s'efface pendant que le combat continue.
        _ = PlayEffect(ShieldEffect, Center, Center);
        ResetPose();
        var tween = RestartMotion();
        TweenPose(tween, new Pose(Vector2.Zero, -0.03f, new Vector2(1.04f, 0.94f)), 0.08, Tween.TransitionType.Quad, Tween.EaseType.Out);
        Stand(tween, delay: 0.1, seconds: 0.22);
    }

    /// <summary>Rassemble ses forces : hurlement, prière, carte de pouvoir.</summary>
    public virtual void Gather()
    {
        ResetPose();
        var tween = RestartMotion();
        TweenPose(tween, new Pose(Vector2.Zero, 0, new Vector2(1.05f, 0.92f)), 0.12, Tween.TransitionType.Quad, Tween.EaseType.Out);
        TweenPose(tween, new Pose(new Vector2(0, -4), 0.02f, new Vector2(0.98f, 1.08f)), 0.14, Tween.TransitionType.Back, Tween.EaseType.Out);
        tween.TweenCallback(Callable.From(() => Glow(new Color(1.5f, 1.45f, 1.3f), 0.45)));
        Stand(tween, delay: 0.12, seconds: 0.25);
    }

    /// <summary>Pose un effet dans la scène. La tâche se termine à l'impact, l'effet se supprime tout seul.</summary>
    protected Task PlayEffect(PackedScene scene, Vector2 from, Vector2 to)
    {
        var effect = scene.Instantiate<AttackEffect>();
        AddChild(effect);
        return effect.Play(from, to);
    }

    /// <summary>Une minuterie ignore la pause, sauf si on lui dit le contraire.</summary>
    protected SignalAwaiter Pause(double seconds) =>
        ToSignal(GetTree().CreateTimer(seconds, processAlways: false), SceneTreeTimer.SignalName.Timeout);

    protected void Glow(Color color, double seconds)
    {
        Portrait.Modulate = color;
        CreateTween().TweenProperty(Portrait, "modulate", Colors.White, seconds);
    }

    public void Flash(Color color) => Glow(color.Lightened(0.4f) * 1.6f, 0.3);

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

    /// <summary>Lance la disparition et rend la main tout de suite : deux ennemis peuvent tomber ensemble.</summary>
    public virtual void Die()
    {
        HideIntent();
        // On garde sa place dans le conteneur : les autres ennemis ne bougent pas sous la souris.
        MouseFilter = MouseFilterEnum.Ignore;
        CreateTween().TweenProperty(this, "modulate:a", 0f, DeathTime * 0.4).SetDelay(DeathTime * 0.6);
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
