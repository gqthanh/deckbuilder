using Godot;

namespace Deckbuilder;

/// <summary>
/// Une araignée qui va de point en point sur le mur. Rien n'est animé à l'avance : chaque
/// patte reste plantée, puis fait un pas quand le corps s'est trop éloigné d'elle.
/// </summary>
public partial class Spider : Node2D
{
    /// <summary>Les étapes du trajet, dans le repère du parent. Elle choisit la suivante au hasard.</summary>
    [Export] public Vector2[] Path { get; set; } = [];
    [Export] public float Speed { get; set; } = 46;
    [Export] public Color Body { get; set; } = new(0.17f, 0.12f, 0.10f);
    [Export] public Color Rim { get; set; } = new(0.85f, 0.58f, 0.38f);

    private const float StepLength = 9;
    private static readonly Color Shadow = new(0, 0, 0, 0.45f);

    private sealed class Leg
    {
        public required Vector2 Hip, Rest; // Dans le repère du corps, tourné vers la droite
        public Vector2 Foot, From, To;     // Dans le repère du mur
        public float Progress = 1;         // 1 = posée
    }

    private readonly List<Leg> _legs = [];
    private int _target;
    private double _pause;

    public override void _Ready()
    {
        float[] reach = [21, 9, -7, -20];
        foreach (var side in new[] { -1, 1 })
            for (var i = 0; i < reach.Length; i++)
                _legs.Add(new Leg
                {
                    Hip = new Vector2(5 - i * 2.6f, side * 3),
                    Rest = new Vector2(reach[i], side * (i is 0 or 3 ? 15 : 20)),
                });
        foreach (var leg in _legs) leg.Foot = Position + leg.Rest.Rotated(Rotation) * Scale;
    }

    public override void _Process(double delta)
    {
        if (Path.Length > 1) Walk((float)delta);
        for (var i = 0; i < _legs.Count; i++) MoveLeg(i, (float)delta);
        QueueRedraw();
    }

    private void Walk(float delta)
    {
        if ((_pause -= delta) > 0) return;

        var toTarget = Path[_target] - Position;
        if (toTarget.Length() < 3)
        {
            _target = (_target + GD.RandRange(1, Path.Length - 1)) % Path.Length;
            _pause = GD.RandRange(0.6, 3.5);
            return;
        }

        Rotation = Mathf.RotateToward(Rotation, toTarget.Angle(), 3.5f * delta);
        // Elle ralentit quand elle n'est pas encore tournée vers son but.
        var facing = Mathf.Max(0, Vector2.FromAngle(Rotation).Dot(toTarget.Normalized()));
        Position += Vector2.FromAngle(Rotation) * Mathf.Min(Speed * facing * delta, toTarget.Length());
    }

    private void MoveLeg(int index, float delta)
    {
        var leg = _legs[index];
        var ideal = Position + leg.Rest.Rotated(Rotation) * Scale;

        if (leg.Progress >= 1)
        {
            // Une patte ne se lève que si ses voisines sont au sol.
            var neighbourUp = Lifted(index - 1) || Lifted(index + 1) || Lifted((index + 4) % 8);
            var tooFar = leg.Foot.DistanceTo(ideal) > StepLength * Scale.X;
            if (!tooFar || neighbourUp) return;
            leg.From = leg.Foot;
            leg.To = ideal + (ideal - leg.Foot) * 0.6f;
            leg.Progress = 0;
        }

        leg.Progress = Mathf.Min(1, leg.Progress + delta * 11);
        leg.Foot = leg.From.Lerp(leg.To, Mathf.SmoothStep(0, 1, leg.Progress));

        bool Lifted(int other) => other >= 0 && other < 8 && _legs[other].Progress < 1;
    }

    public override void _Draw()
    {
        foreach (var leg in _legs)
        {
            // Du repère du mur au repère du corps, puisque _Draw dessine dans ce dernier.
            var foot = (leg.Foot - Position).Rotated(-Rotation) / Scale;
            var knee = (leg.Hip + foot) / 2 + new Vector2((foot.X - leg.Hip.X) * 0.12f, Mathf.Sign(leg.Rest.Y) * 5);
            DrawPolyline([leg.Hip, knee, foot], Shadow, 4.5f, antialiased: true);
            DrawPolyline([leg.Hip, knee, foot], Body, 2.2f, antialiased: true);
            DrawLine(leg.Hip.Lerp(knee, 0.4f), knee, Rim with { A = 0.55f }, 0.8f, antialiased: true);
        }

        DrawSetTransform(new Vector2(-9, 0), 0, new Vector2(1.25f, 1));
        DrawCircle(Vector2.Zero, 10, Shadow, antialiased: true);
        DrawCircle(Vector2.Zero, 8, Body, antialiased: true);
        DrawArc(Vector2.Zero, 6.4f, 3.6f, 5.6f, 12, Rim with { A = 0.7f }, 1.2f, antialiased: true);
        DrawSetTransform(Vector2.Zero);
        DrawCircle(new Vector2(3, 0), 5, Body, antialiased: true);
        DrawCircle(new Vector2(6.4f, -1.6f), 0.9f, new Color(0.9f, 0.25f, 0.15f));
        DrawCircle(new Vector2(6.4f, 1.6f), 0.9f, new Color(0.9f, 0.25f, 0.15f));
    }
}
