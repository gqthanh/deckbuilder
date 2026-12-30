using Godot;

namespace Deckbuilder;

/// <summary>Les éléments d'une carte. Des drapeaux : une carte peut porter les deux.</summary>
[Flags]
public enum Elements { None = 0, Fire = 1, Ice = 2 }

/// <summary>Un héros : une créature qui a, en plus, des poses et un effet d'attaque.</summary>
public partial class HeroView : CreatureView
{
    /// <summary>L'effet joué par défaut : trait de glace ou coup d'épée.</summary>
    [Export] public PackedScene AttackEffect { get; set; } = null!;

    /// <summary>L'effet des cartes qui brûlent. Vide : le même que les autres.</summary>
    [Export] public PackedScene? FireEffect { get; set; }

    /// <summary>Coché : les compétences qui visent un ennemi sont lancées comme des attaques.</summary>
    [Export] public bool CastsSkills { get; set; }

    /// <summary>Durée de l'élan, en secondes. Plus long, le coup paraît plus lourd.</summary>
    [Export] public float WindUpTime { get; set; } = 0.12f;

    /// <summary>Taille du portrait en combat, à l'échelle des ennemis. Les menus le montrent en gros plan, à 1.</summary>
    [Export] public float CombatScale { get; set; } = 1f;

    /// <summary>Durée du bond vers l'avant, juste après l'élan.</summary>
    private const float LungeTime = 0.06f;

    /// <summary>Durée de la pose accroupie, avant que le pouvoir jaillisse.</summary>
    private const float ChargeTime = 0.3f;

    private CanvasItem? _windUpPose;
    private CanvasItem _attackPose = null!;
    private CanvasItem? _chargePose;
    private CanvasItem? _releasePose;
    private CanvasItem? _guardPose;

    /// <summary>La pose affichée à la place du portrait. Vide : le héros est au repos.</summary>
    private CanvasItem? _pose;
    private Node2D _effectOrigin = null!;
    private HandOrbs? _handOrbs;
    private Vector2 _orbsHome;

    public override void _Ready()
    {
        base._Ready();
        _windUpPose = GetNodeOrNull<CanvasItem>("%WindUpPose"); // Facultative : la magicienne n'en a pas.
        _attackPose = GetNode<CanvasItem>("%AttackPose");
        // Facultatives aussi : sans elles, on garde les mouvements communs à toutes les créatures.
        _chargePose = GetNodeOrNull<CanvasItem>("%ChargePose");
        _releasePose = GetNodeOrNull<CanvasItem>("%ReleasePose");
        _guardPose = GetNodeOrNull<CanvasItem>("%GuardPose");
        _effectOrigin = GetNode<Node2D>("%EffectOrigin");
        _handOrbs = GetNodeOrNull<HandOrbs>("%HandOrbs"); // Facultatif : le guerrier n'en a pas.
        _orbsHome = _handOrbs?.Position ?? Vector2.Zero;
    }
    
    /// <summary>Passe du gros plan des menus à la taille de combat.</summary>
    public void EnterCombat() => Resize(CombatScale);

    /// <summary>Attise ou calme les braises peintes sur le héros.</summary>
    public void SetGlow(bool strong, float seconds)
    {
        // Chaque pose a son propre matériau : on les règle tous, sinon la lueur changerait avec la pose.
        CanvasItem?[] images = [Portrait, _windUpPose, _attackPose, _chargePose, _releasePose, _guardPose];
        var materials = images.Select(image => image?.Material).OfType<ShaderMaterial>().ToList();
        var (from, to) = strong ? (0.8f, 1.5f) : (1.5f, 0.8f);
        CreateTween().TweenMethod(Callable.From<float>(value =>
        {
            foreach (var material in materials) material.SetShaderParameter("embers", value);
        }), from, to, seconds);
    }

    /// <summary>Joue l'attaque et rend la main à l'impact. Le retour au repos continue tout seul.</summary>
    public async Task Attack(IReadOnlyList<CreatureView> targets, Elements elements)
    {
        // 1. Élan : un léger recul, l'arme levée si le héros a une pose pour ça.
        ShowPose(_windUpPose);
        // Une carte sans élément lance l'effet par défaut : pour la magicienne, la glace.
        _handOrbs?.Cast(elements == Elements.None ? Elements.Ice : elements, _effectOrigin.GlobalPosition, WindUpTime + LungeTime);
        var tween = RestartMotion();
        TweenPose(tween, new Pose(new Vector2(-14, 0), -0.05f, new Vector2(1.02f, 0.97f)), WindUpTime, Tween.TransitionType.Quad, Tween.EaseType.Out);
        await ToSignal(tween, Tween.SignalName.Finished);

        // 2. Coup : la pose change d'un seul coup, et le corps part vers l'avant.
        ShowPose(_attackPose);
        _handOrbs?.Wait();
        tween = RestartMotion();
        TweenPose(tween, new Pose(new Vector2(30, 0), 0.04f, new Vector2(1.02f, 0.99f)), LungeTime, Tween.TransitionType.Quad, Tween.EaseType.Out);
        await ToSignal(tween, Tween.SignalName.Finished);

        // 3. Un effet par cible, tous en même temps. Le dernier arrivé donne l'impact.
        await Task.WhenAll(targets.SelectMany(target => PlayEffects(target, elements)));

        // 4. Retour au repos, sans await : les dégâts s'affichent pendant ce temps.
        Stand(RestartMotion(), delay: 0.22, seconds: 0.18);
    }

    /// <summary>Se cache derrière son bouclier : armure gagnée, ou coup entièrement paré.</summary>
    public override void Guard()
    {
        if (_guardPose is null) { base.Guard(); return; }
        _ = PlayEffect(ShieldEffect, Center, Center);
        ResetPose();
        ShowPose(_guardPose);
        var tween = RestartMotion();
        // Il encaisse vers l'arrière, puis tient bon.
        TweenPose(tween, new Pose(new Vector2(-8, 0), -0.03f, new Vector2(1.03f, 0.96f)), 0.07, Tween.TransitionType.Quad, Tween.EaseType.Out);
        TweenPose(tween, Pose.Rest, 0.16, Tween.TransitionType.Back, Tween.EaseType.Out);
        Stand(tween, delay: 0.3, seconds: 0.12);
    }

    /// <summary>Joue un pouvoir : il se ramasse, puis se redresse d'un coup, l'arme levée.</summary>
    public override void Gather()
    {
        if (_chargePose is null || _releasePose is null) { base.Gather(); return; }
        ResetPose();
        ShowPose(_chargePose);
        var tween = RestartMotion();
        TweenPose(tween, new Pose(Vector2.Zero, 0, new Vector2(1.03f, 0.95f)), ChargeTime, Tween.TransitionType.Quad, Tween.EaseType.Out);
        tween.TweenCallback(Callable.From(() =>
        {
            ShowPose(_releasePose);
            Glow(new Color(1.7f, 1.5f, 1.25f), 0.5);
        }));
        TweenPose(tween, new Pose(new Vector2(0, -5), 0, new Vector2(0.98f, 1.05f)), 0.08, Tween.TransitionType.Quad, Tween.EaseType.Out);
        TweenPose(tween, Pose.Rest, 0.16, Tween.TransitionType.Back, Tween.EaseType.Out);
        Stand(tween, delay: 0.35, seconds: 0.12);
    }

    /// <summary>Un coup reçu pendant l'attaque passe aussi par ici : le héros ne reste pas figé dans sa pose.</summary>
    protected override void ResetPose()
    {
        base.ResetPose();
        if (_pose is null) return;
        ShowPose(null);
        _handOrbs?.Gather();
    }

    /// <summary>Le héros ne part pas en cendres : ses genoux cèdent, puis il tombe en arrière.</summary>
    public override void Die()
    {
        ResetPose();
        _handOrbs?.Hide();
        var tween = RestartMotion();
        TweenPose(tween, new Pose(new Vector2(-6, 0), 0.06f, new Vector2(1.04f, 0.86f)), DeathTime * 0.4, Tween.TransitionType.Quad, Tween.EaseType.Out);
        TweenPose(tween, new Pose(new Vector2(36, -34), -1.45f, new Vector2(0.62f, 0.95f)), DeathTime * 0.5, Tween.TransitionType.Quad, Tween.EaseType.In);
        CreateTween().TweenProperty(Portrait, "modulate", new Color(0.42f, 0.42f, 0.5f), DeathTime);
    }

    /// <summary>Un effet par cible, ou deux côte à côte si la carte mêle le feu et la glace.</summary>
    private IEnumerable<Task> PlayEffects(CreatureView target, Elements elements)
    {
        var hasFire = elements.HasFlag(Elements.Fire) && FireEffect is not null;
        if (hasFire && elements.HasFlag(Elements.Ice))
            return [PlayOn(FireEffect!, target, new Vector2(0, -26)), PlayOn(AttackEffect, target, new Vector2(0, 26))];
        return [PlayOn(hasFire ? FireEffect! : AttackEffect, target, Vector2.Zero)];
    }

    private Task PlayOn(PackedScene scene, CreatureView target, Vector2 offset) =>
        PlayEffect(scene, _effectOrigin.GlobalPosition + offset, target.Center + offset);

    /// <summary>Montre une pose à la place du portrait, ou le portrait si elle est nulle.</summary>
    private void ShowPose(CanvasItem? pose)
    {
        _pose?.Hide();
        _pose = pose;
        _pose?.Show();
        // Les poses sont des enfants du portrait : Hide() les cacherait aussi. SelfModulate ne touche que lui.
        Portrait.SelfModulate = pose is null ? Colors.White : Colors.Transparent;
        PlaceOrbs();
    }

    /// <summary>La main libre change de place avec la pose : son repère « Orbs » dit où les orbes flottent.</summary>
    private void PlaceOrbs()
    {
        if (_handOrbs is null) return;
        if (_pose?.GetNodeOrNull<Node2D>("Orbs") is { } hand) _handOrbs.GlobalPosition = hand.GlobalPosition;
        else _handOrbs.Position = _orbsHome;
    }
}
