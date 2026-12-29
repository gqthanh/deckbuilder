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
    
    /// <summary>Le passif de la classe se montre comme une relique, sans rareté.</summary>
    public void Setup(Passive passive, Creature wearer)
    {
        GetNode<TextureRect>("%Icon").Texture = Icons.Load(passive.Icon);
        TooltipText = $"{passive.Name} (passif)\n{passive.Describe(wearer)}";
        SetCount(0);
    }

    /// <summary>Éteint, le passif attend son moment.</summary>
    public void SetLit(bool lit)
    {
        GetNode<TextureRect>("%Icon").SelfModulate = lit ? Icons.Ember : new Color("8d8f96");
        ((StyleBoxFlat)GetThemeStylebox("panel")).BorderColor = lit ? Icons.Ember : new Color("5a5d66");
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
