using Deckbuilder.Core;
using Godot;

namespace Deckbuilder;

/// <summary>Un nœud de l'arbre : un bouton qui montre une compétence et son prix.</summary>
public partial class SkillNode : Button
{
    /// <summary>Le fond d'une compétence déjà achetée, réglé dans la scène.</summary>
    [Export] public StyleBox OwnedStyle { get; set; } = null!;

    /// <summary>À appeler une fois le nœud ajouté à la scène.</summary>
    public void Setup(SkillData skill, SkillState state, GameData data)
    {
        GetNode<TextureRect>("%Icon").Texture = Icons.Load(skill.Icon);
        GetNode<Label>("%Title").Text = skill.Name;
        GetNode<Label>("%Bonus").Text = skill.Describe(data);

        var cost = GetNode<Label>("%Cost");
        cost.Text = state == SkillState.Owned ? "✓" : skill.Cost.ToString();
        if (state == SkillState.TooExpensive) cost.AddThemeColorOverride("font_color", Icons.Pain);

        Disabled = state != SkillState.Available;
        if (state == SkillState.Owned) AddThemeStyleboxOverride("disabled", OwnedStyle);
        if (state == SkillState.Locked) Modulate = new Color(0.5f, 0.5f, 0.55f); // Assombri plutôt que transparent : les liens ne passent pas à travers.

        TooltipText = state switch
        {
            SkillState.Owned => "Déjà acheté.",
            SkillState.Available => $"Clique pour l'acheter ({skill.Cost}).",
            SkillState.TooExpensive => "Il te manque des points : chaque niveau en donne un.",
            _ => "Achète d'abord les compétences reliées au-dessus.",
        };
        if (skill.Card is not null)
        {
            var card = data.Cards[skill.Card];
            TooltipText += $"\n\n{card.Name}, coût {card.Cost}\n{card.Describe(new Player(data.Setup.Heroes[0]))}";
        }
    }
}
