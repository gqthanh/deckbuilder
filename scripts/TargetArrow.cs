using Godot;

namespace Deckbuilder;

/// <summary>La flèche entre la carte et la souris, dessinée à la main dans _Draw.</summary>
public partial class TargetArrow : Control
{
    private const int Dots = 18;

    private Vector2 _from, _to;
    private bool _onTarget;

    public void Point(Vector2 from, Vector2 to, bool onTarget)
    {
        (_from, _to, _onTarget) = (from, to, onTarget);
        Show();
        QueueRedraw(); // _Draw n'est rappelé que si on le demande.
    }

    public override void _Draw()
    {
        var color = _onTarget ? Icons.Ember : new Color(0.8f, 0.75f, 0.72f);
        var control = new Vector2(_from.X, Mathf.Min(_from.Y, _to.Y) - 60);
        for (var i = 1; i < Dots; i++)
            DrawCircle(Curve(i / (float)Dots), 3 + i * 0.25f, color);

        var direction = (_to - Curve(0.93f)).Normalized();
        var side = direction.Orthogonal() * 13;
        DrawColoredPolygon([_to, _to - direction * 26 + side, _to - direction * 26 - side], color);

        Vector2 Curve(float t) => _from.Lerp(control, t).Lerp(control.Lerp(_to, t), t);
    }
}
