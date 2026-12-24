using Godot;

namespace Deckbuilder;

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

    private CanvasItem? _windUpPose;
    private CanvasItem _attackPose = null!;
    private Node2D _effectOrigin = null!;
    private Tween? _attackTween;

    public override void _Ready()
    {
        base._Ready();
        _windUpPose = GetNodeOrNull<CanvasItem>("%WindUpPose"); // Facultative : la magicienne n'en a pas.
        _attackPose = GetNode<CanvasItem>("%AttackPose");
        _effectOrigin = GetNode<Node2D>("%EffectOrigin");
    }

    /// <summary>Joue l'attaque et rend la main à l'impact. Le retour au repos continue tout seul.</summary>
    public async Task Attack(IReadOnlyList<CreatureView> targets, bool isFire)
    {
        // 1. Élan : un léger recul, l'arme levée si le héros a une pose pour ça.
        ShowPose(_windUpPose);
        var tween = RestartTween();
        tween.TweenProperty(Portrait, "position", PortraitHome + new Vector2(-14, 0), WindUpTime)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        await ToSignal(tween, Tween.SignalName.Finished);

        // 2. Coup : la pose change d'un seul coup, et le corps part vers l'avant.
        ShowPose(_attackPose);
        tween = RestartTween();
        tween.TweenProperty(Portrait, "position", PortraitHome + new Vector2(30, 0), 0.06)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
        await ToSignal(tween, Tween.SignalName.Finished);

        // 3. Un effet par cible, tous en même temps. Le dernier arrivé donne l'impact.
        await Task.WhenAll(targets.Select(target => PlayEffect(target, isFire)));

        // 4. Retour au repos, sans await : les dégâts s'affichent pendant ce temps.
        tween = RestartTween();
        tween.TweenInterval(0.22);
        tween.TweenCallback(Callable.From(() => ShowPose(null)));
        tween.TweenProperty(Portrait, "position", PortraitHome, 0.18)
            .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
    }

    private Task PlayEffect(CreatureView target, bool isFire)
    {
        var scene = isFire && FireEffect is not null ? FireEffect : AttackEffect;
        var effect = scene.Instantiate<AttackEffect>();
        AddChild(effect);
        return effect.Play(_effectOrigin.GlobalPosition, target.Center);
    }

    /// <summary>Montre une pose d'attaque à la place du portrait, ou le portrait si elle est nulle.</summary>
    private void ShowPose(CanvasItem? pose)
    {
        if (_windUpPose is not null) _windUpPose.Visible = _windUpPose == pose;
        _attackPose.Visible = _attackPose == pose;
        // Les poses sont des enfants du portrait : Hide() les cacherait aussi. SelfModulate ne touche que lui.
        Portrait.SelfModulate = pose is null ? Colors.White : Colors.Transparent;
    }

    /// <summary>Un seul tween à la fois : une attaque rapide coupe le retour au repos de la précédente.</summary>
    private Tween RestartTween()
    {
        _attackTween?.Kill();
        return _attackTween = CreateTween();
    }
}
