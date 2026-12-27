using Deckbuilder.Core;
using Godot;

namespace Deckbuilder;

/// <summary>Une relique à prendre, avec son texte complet. Un clic la choisit.</summary>
public partial class RelicChoice : Button
{
    /// <summary>À appeler une fois le nœud ajouté à la scène.</summary>
    public void Setup(RelicData relic, Creature wearer)
    {
        var (rarity, color) = Icons.Of(relic.Rarity);
        var icon = GetNode<TextureRect>("%Icon");
        icon.Texture = Icons.Load(relic.Icon);
        icon.SelfModulate = color.Lightened(0.35f);

        GetNode<Label>("%Title").Text = relic.Name;
        GetNode<Label>("%Rarity").Text = rarity;
        GetNode<Label>("%Rarity").AddThemeColorOverride("font_color", color.Lightened(0.2f));
        GetNode<Label>("%Text").Text = relic.Describe(wearer);
        ((StyleBoxFlat)GetThemeStylebox("normal")).BorderColor = color;
    }
}
