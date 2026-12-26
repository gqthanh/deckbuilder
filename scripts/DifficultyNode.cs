using Deckbuilder.Core;
using Godot;

namespace Deckbuilder;

/// <summary>Une difficulté : un bouton qui montre ce qu'elle change et le niveau demandé.</summary>
public partial class DifficultyNode : Button
{
    /// <summary>À appeler une fois le nœud ajouté à la scène.</summary>
    /// <param name="enemy">Un ennemi au choix, pour écrire les effets de départ.</param>
    public void Setup(DifficultyData difficulty, bool open, bool won, Creature enemy)
    {
        var places = difficulty.Places > 1 ? $"{difficulty.Places} lieux" : "1 lieu";
        GetNode<Label>("%Title").Text = $"{difficulty.Name} · {places}{(won ? " ✓" : "")}";
        GetNode<Label>("%Rules").Text = difficulty.Describe(enemy);

        var level = GetNode<Label>("%Level");
        level.Text = $"Niv. {difficulty.Level}";
        if (open) return;

        level.AddThemeColorOverride("font_color", Icons.Pain);
        Disabled = true;
        Modulate = new Color(0.6f, 0.6f, 0.65f);
        TooltipText = $"Il faut être au niveau {difficulty.Level}.";
    }
}
