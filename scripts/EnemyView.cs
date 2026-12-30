using Deckbuilder.Core;
using Godot;

namespace Deckbuilder;

/// <summary>La façon de frapper au corps à corps. Chaque scène d'ennemi choisit la sienne.</summary>
public enum AttackStyle
{
    /// <summary>Se ramasse puis bondit : loup, gargouille, dragons.</summary>
    Leap,
    /// <summary>Prend de la hauteur puis pique : chauve-souris, spectre.</summary>
    Dive,
    /// <summary>Se dresse lentement puis s'abat : golems, ogre.</summary>
    Slam,
    /// <summary>Arme son coup puis tranche : chevalier, roi, reine.</summary>
    Swing,
}

/// <summary>Un ennemi : une créature qui choisit son animation d'après l'action qu'elle joue.</summary>
public partial class EnemyView : CreatureView
{
    [Export] public AttackStyle Style { get; set; }

    /// <summary>Part du chemin parcourue vers la cible : 1 = au contact, 0 = sur place.</summary>
    [Export(PropertyHint.Range, "0,1")] public float Reach { get; set; } = 1f;

    /// <summary>Durée de l'élan, en secondes. Plus long, le coup paraît plus lourd.</summary>
    [Export] public float WindUpTime { get; set; } = 0.24f;

    /// <summary>L'élément de ses attaques, même quand elles ne posent ni Brûlure ni Gel. None : il frappe.</summary>
    [Export] public Elements Element { get; set; }

    /// <summary>L'effet du corps à corps, joué sur la cible.</summary>
    [Export] public PackedScene ImpactEffect { get; set; } = null!;
    [Export] public PackedScene FireEffect { get; set; } = null!;
    [Export] public PackedScene IceEffect { get; set; } = null!;

    /// <summary>Espace laissé entre les deux centres au contact, pour ne pas recouvrir la cible.</summary>
    private const float ContactGap = 130;

    private Node2D _spellOrigin = null!;
    private Elements _spell;
    private int _hits;

    public override void _Ready()
    {
        base._Ready();
        _spellOrigin = GetNode<Node2D>("%SpellOrigin");
    }

    /// <summary>Joue l'action et rend la main à l'impact. Le retour en place continue tout seul.</summary>
    public async Task Act(EnemyMove move, CreatureView target)
    {
        _hits = 0;
        _spell = SpellOf(move);
        if (_spell != Elements.None) await Cast(target);
        else if (move.Effects.Any(effect => effect.IsAttack)) await Strike(target, StrikePoses().WindUp, WindUpTime);
        else
        {
            Gather();
            await Pause(0.25);
        }
    }

    /// <summary>
    /// À appeler à chaque coup encaissé par la cible. Act a déjà montré le premier ;
    /// pour « 4 × 3 dégâts », les deux suivants repartent d'ici, plus vite.
    /// </summary>
    public async Task NextHit(CreatureView target)
    {
        if (_hits++ == 0) return;
        if (_spell != Elements.None) await Throw(target);
        else await Strike(target, Run(target) with { Offset = Run(target).Offset + new Vector2(60, 0), Lean = -0.06f }, 0.09);
    }

    public override void Die()
    {
        base.Die();
        if (!Painted) return;
        // Un matériau par ennemi (« local to scene ») : celui-ci brûle seul.
        var material = (ShaderMaterial)Portrait.Material;
        CreateTween().TweenMethod(Callable.From<float>(value => material.SetShaderParameter("dissolve", value)), 0f, 1f, DeathTime);
    }

    /// <summary>Une action qui met le feu ou qui gèle le joueur part de loin. Les autres vont au contact.</summary>
    private Elements SpellOf(EnemyMove move)
    {
        foreach (var effect in move.Effects)
            switch (effect)
            {
                case StatusEffect { Status: Status.Burn, Scope: Scope.Target }: return Elements.Fire;
                case StatusEffect { Status: Status.Frost, Scope: Scope.Target }: return Elements.Ice;
            }
        return move.Effects.Any(effect => effect.IsAttack) ? Element : Elements.None;
    }

    private async Task Strike(CreatureView target, Pose windUp, double windUpTime)
    {
        // Devant les autres ennemis, le temps du coup. Stand le remet à sa place.
        Portrait.ZIndex = 2;
        var hit = StrikePoses().Hit;
        hit = hit with { Offset = hit.Offset + Run(target).Offset };

        var tween = RestartMotion();
        TweenPose(tween, windUp, windUpTime, Tween.TransitionType.Quad, Tween.EaseType.Out);
        // Le même élan pour tous, mais une longue course prend un peu plus de temps.
        TweenPose(tween, hit, 0.08 + Mathf.Abs(hit.Offset.X) / 5000, Tween.TransitionType.Quad, Tween.EaseType.In);
        await ToSignal(tween, Tween.SignalName.Finished);

        ComeBack();
        await PlayEffect(ImpactEffect, target.Center, target.Center);
    }

    private async Task Cast(CreatureView target)
    {
        var tween = RestartMotion();
        TweenPose(tween, new Pose(new Vector2(12, 0), -0.08f, new Vector2(0.98f, 1.04f)), WindUpTime, Tween.TransitionType.Quad, Tween.EaseType.Out);
        await ToSignal(tween, Tween.SignalName.Finished);
        await Throw(target);
    }

    private async Task Throw(CreatureView target)
    {
        var tween = RestartMotion();
        TweenPose(tween, new Pose(new Vector2(-22, 0), 0.07f, new Vector2(1.03f, 0.98f)), 0.07, Tween.TransitionType.Quad, Tween.EaseType.Out);
        await ToSignal(tween, Tween.SignalName.Finished);

        ComeBack();
        await PlayEffect(_spell == Elements.Ice ? IceEffect : FireEffect, _spellOrigin.GlobalPosition, target.Center);
    }

    /// <summary>Sans await : les dégâts s'affichent pendant le retour. Un autre coup peut le couper.</summary>
    private void ComeBack() => Stand(RestartMotion(), delay: 0.24, seconds: 0.3);

    /// <summary>La course jusqu'à la cible, mesurée entre les deux places et non entre les portraits, qui bougent.</summary>
    private Pose Run(CreatureView target)
    {
        var distance = GlobalPosition.X + Size.X / 2 - (target.GlobalPosition.X + target.Size.X / 2) - ContactGap;
        return Pose.Rest with { Offset = new Vector2(-Mathf.Max(0, distance) * Reach, 0) };
    }

    /// <summary>L'élan, puis le coup. Le décalage du coup s'ajoute à la course.</summary>
    private (Pose WindUp, Pose Hit) StrikePoses() => Style switch
    {
        AttackStyle.Dive => (new(new(14, -46), -0.12f, new(0.94f, 1.06f)), new(new(0, 14), 0.2f, new(1.08f, 0.94f))),
        AttackStyle.Slam => (new(new(14, -6), -0.17f, new(0.96f, 1.08f)), new(new(0, 0), 0.2f, new(1.07f, 0.9f))),
        AttackStyle.Swing => (new(new(22, 0), -0.15f, new(0.98f, 1.02f)), new(new(0, 0), 0.17f, new(1.05f, 0.97f))),
        _ => (new(new(20, 0), -0.03f, new(1.07f, 0.86f)), new(new(0, -14), 0.08f, new(1.1f, 0.97f))),
    };
}
