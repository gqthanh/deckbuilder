using Deckbuilder.Core;
using Godot;

namespace Deckbuilder;

/// <summary>Le lien entre un lieu et son décor. Core ne sait pas à quoi ressemble un lieu.</summary>
public static class Decors
{
    /// <summary>Remplace le nœud « Decor » d'un écran par celui du lieu.</summary>
    public static void Show(Control screen, PlaceData place)
    {
        // La scène porte l'id du lieu dans setup.json. Pas de scène à ce nom : les ruines restent.
        var path = $"res://decor/{place.Id}.tscn";
        if (!ResourceLoader.Exists(path)) return;

        var old = screen.GetNode("Decor");
        var decor = GD.Load<PackedScene>(path).Instantiate();
        screen.AddChild(decor);
        screen.MoveChild(decor, old.GetIndex()); // À la même place dans l'arbre : derrière tout le reste.
        old.QueueFree();
    }
}
