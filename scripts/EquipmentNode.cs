using Deckbuilder.Core;
using Godot;

namespace Deckbuilder;

/// <summary>Un équipement : un bouton qui montre ses bonus et le niveau demandé.</summary>
public partial class EquipmentNode : Button
{
    /// <summary>Le fond d'un équipement porté, réglé dans la scène.</summary>
    [Export] public StyleBox WornStyle { get; set; } = null!;

    /// <summary>À appeler une fois le nœud ajouté à la scène.</summary>
    public void Setup(EquipmentData item, EquipmentState state, Creature wearer)
    {
        GetNode<TextureRect>("%Icon").Texture = Icons.Load(item.Icon);
        GetNode<Label>("%Title").Text = item.Name;
        GetNode<Label>("%Bonus").Text = item.Describe(wearer);

        var level = GetNode<Label>("%Level");
        level.Text = state == EquipmentState.Worn ? "✓" : $"Niv. {item.Level}";
        if (state == EquipmentState.LevelTooLow) level.AddThemeColorOverride("font_color", Icons.Pain);

        Disabled = state == EquipmentState.LevelTooLow;
        if (Disabled) Modulate = new Color(0.6f, 0.6f, 0.65f);
        if (state == EquipmentState.Worn)
        {
            // Un équipement porté reste cliquable, contrairement à une compétence achetée : on peut l'enlever.
            AddThemeStyleboxOverride("normal", WornStyle);
            AddThemeStyleboxOverride("hover", WornStyle);
        }

        TooltipText = state switch
        {
            EquipmentState.Worn => "Porté. Clique pour l'enlever.",
            EquipmentState.Available => "Clique pour le porter.",
            _ => $"Il faut être au niveau {item.Level}.",
        };
    }
}
