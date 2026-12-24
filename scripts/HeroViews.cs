using Deckbuilder.Core;
using Godot;

namespace Deckbuilder;

/// <summary>Le lien entre une classe et sa scène. Core ne sait pas à quoi ressemble un héros.</summary>
public static class HeroViews
{
    /// <summary>Couleur d'un héros qui n'a pas encore d'image peinte.</summary>
    private static readonly Color Silhouette = new("7fd6d8");

    private static string SceneOf(HeroClass heroClass) => heroClass switch
    {
        HeroClass.Warrior => "res://scenes/Warrior.tscn",
        HeroClass.Mage => "res://scenes/Mage.tscn",
        _ => throw new InvalidOperationException($"La classe {heroClass} n'a pas de scène."),
    };

    /// <summary>Crée le héros et l'accroche à <paramref name="slot"/>, qui donne sa position.</summary>
    public static HeroView AddTo(Node slot, Player player)
    {
        var view = GD.Load<PackedScene>(SceneOf(player.Data.Class)).Instantiate<HeroView>();
        slot.AddChild(view); // Avant Setup : _Ready doit avoir eu lieu.
        view.Setup(player, player.Data.Icon, Silhouette);
        return view;
    }
}
