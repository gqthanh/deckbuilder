using Godot;

namespace Deckbuilder;

/// <summary>Les orbes de glace et de feu qui tournent au-dessus de la main libre.</summary>
public partial class HandOrbs : Node2D
{
    /// <summary>Durée d'un tour complet, en secondes.</summary>
    [Export] public float OrbitTime { get; set; } = 5f;

    /// <summary>Taille de l'ellipse. Aplatie, elle donne l'impression d'un cercle vu de côté.</summary>
    [Export] public Vector2 OrbitRadius { get; set; } = new(19, 5);

    /// <summary>Où va l'orbe qui n'est pas lancée pendant l'attaque, par rapport à ce nœud.</summary>
    [Export] public Vector2 WaitingPoint { get; set; }

    private Orb _ice = null!;
    private Orb _fire = null!;
    private float _angle;
    private Tween? _tween;

    public override void _Ready()
    {
        _ice = new Orb(GetNode<Node2D>("Ice"));
        _fire = new Orb(GetNode<Node2D>("Fire"));
        Place();
    }

    public override void _Process(double delta)
    {
        _angle += (float)delta * Mathf.Tau / OrbitTime;
        Place();
    }

    /// <summary>
    /// Les orbes lancées filent vers <paramref name="origin"/> (position globale) et y disparaissent :
    /// le projectile prend le relais. L'autre ne bouge pas encore.
    /// </summary>
    public void Cast(Elements elements, Vector2 origin, float duration)
    {
        // Une attaque rapide peut couper le retour de la précédente : on repart toujours de la main.
        _tween?.Kill();
        _tween = CreateTween().SetParallel();
        _ice.Reset(elements.HasFlag(Elements.Ice));
        _fire.Reset(elements.HasFlag(Elements.Fire));

        foreach (var orb in new[] { _ice, _fire }.Where(orb => orb.IsThrown))
        {
            orb.Target = ToLocal(origin);
            _tween.TweenMethod(Callable.From<float>(away => orb.Away = away), 0f, 1f, duration)
                .SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.InOut);
            // Un court recouvrement : le projectile naît dans l'orbe, sans image vide entre les deux.
            _tween.TweenCallback(Callable.From(orb.Node.Hide)).SetDelay(duration + 0.06);
        }
    }

    /// <summary>
    /// À appeler quand la pose d'attaque apparaît : l'orbe qui reste saute vers l'autre main,
    /// dans la même image que le dessin. Un trajet la ferait passer devant le visage.
    /// </summary>
    public void Wait()
    {
        foreach (var orb in new[] { _ice, _fire }.Where(orb => !orb.IsThrown))
        {
            orb.Target = WaitingPoint;
            orb.Away = 1;
        }
        Place(); // Tout de suite : _Process ne passera qu'à l'image suivante.
    }

    /// <summary>À appeler au retour de la pose de repos : l'orbe lancée renaît au-dessus de la main.</summary>
    public void Gather()
    {
        _tween?.Kill();
        // Après un pouvoir ou une parade, aucune orbe n'est partie : Godot refuse un tween vide.
        var reborn = new[] { _ice, _fire }.Where(orb => orb.IsThrown).ToList();
        _ice.Reset(false);
        _fire.Reset(false);
        if (reborn.Count > 0) _tween = CreateTween().SetParallel();
        foreach (var orb in reborn)
        {
            orb.Node.Scale = Vector2.Zero;
            _tween.TweenProperty(orb.Node, "scale", Vector2.One, 0.45)
                .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        }
        Place();
    }

    /// <summary>Les deux orbes sont toujours face à face. Away les écarte de leur orbite.</summary>
    private void Place()
    {
        var orbit = new Vector2(Mathf.Cos(_angle), Mathf.Sin(_angle)) * OrbitRadius;
        _ice.Node.Position = (-orbit).Lerp(_ice.Target, _ice.Away);
        _fire.Node.Position = orbit.Lerp(_fire.Target, _fire.Away);
        // La plus basse est la plus proche de nous : elle passe devant.
        MoveChild(orbit.Y > 0 ? _fire.Node : _ice.Node, -1);
    }

    /// <summary>Une orbe : son nœud, et le chemin parcouru vers sa cible (0 = sur l'orbite, 1 = arrivée).</summary>
    private sealed class Orb(Node2D node)
    {
        public Node2D Node { get; } = node;
        public bool IsThrown { get; private set; }
        public Vector2 Target { get; set; }
        public float Away { get; set; }

        /// <summary>Remet l'orbe sur son orbite, entière et visible.</summary>
        public void Reset(bool isThrown)
        {
            IsThrown = isThrown;
            Away = 0;
            Node.Scale = Vector2.One;
            Node.Show();
        }
    }
}
