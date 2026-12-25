using Deckbuilder.Core;
using Godot;

namespace Deckbuilder;

/// <summary>Le lien entre un ennemi et sa scène. Core ne sait pas à quoi ressemble un ennemi.</summary>
public static class EnemyViews
{
    /// <summary>Couleur d'un ennemi qui n'a pas encore d'image peinte.</summary>
    private static readonly Color Silhouette = new("b9a9b8");

    /// <summary>Crée l'ennemi et l'ajoute à <paramref name="row"/>, qui le place à côté des autres.</summary>
    public static CreatureView AddTo(Node row, Enemy enemy, PackedScene silhouetteScene)
    {
        // La scène porte l'id de l'ennemi dans enemies.json. Pas de scène à ce nom : on garde l'icône.
        var path = $"res://scenes/enemies/{enemy.Data.Id}.tscn";
        var scene = ResourceLoader.Exists(path) ? GD.Load<PackedScene>(path) : silhouetteScene;

        var view = scene.Instantiate<CreatureView>();
        row.AddChild(view); // Avant Setup : _Ready doit avoir eu lieu.
        view.Setup(enemy, enemy.Data.Icon, Silhouette);
        return view;
    }
}
