using Deckbuilder.Core;
using Godot;

namespace Deckbuilder;

/// <summary>Une relique en petit : son icône, un cadre de la couleur de sa rareté, et son compteur.</summary>
public partial class RelicIcon : PanelContainer
{
    private Tween? _tween;

    /// <summary>À appeler une fois le nœud ajouté à la scène.</summary>
    public void Setup(RelicData relic, Creature wearer)
    {
        var (rarity, color) = Icons.Of(relic.Rarity);
        GetNode<TextureRect>("%Icon").Texture = Icons.Load(relic.Icon);
        ((StyleBoxFlat)GetThemeStylebox("panel")).BorderColor = color;
        TooltipText = $"{relic.Name} ({rarity.ToLower()})\n{relic.Describe(wearer)}";
        SetCount(0);
    }

    /// <summary>À 0, rien n'est en cours : on ne l'affiche pas.</summary>
    public void SetCount(int count) =>
        GetNode<Label>("%Count").Text = count > 0 ? count.ToString() : "";

    /// <summary>Grossit un instant, pour que le joueur voie d'où vient l'effet.</summary>
    public void Pulse()
    {
        PivotOffset = Size / 2;
        _tween?.Kill();
        _tween = CreateTween().SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        _tween.TweenProperty(this, "scale", Vector2.One * 1.4f, 0.12);
        _tween.TweenProperty(this, "scale", Vector2.One, 0.25);
    }
}
