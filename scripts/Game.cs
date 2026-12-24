using Deckbuilder.Core;

namespace Deckbuilder;

/// <summary>
/// La partie en cours, partagée par tous les écrans. Changer de scène détruit l'écran
/// affiché ; ce qui est statique reste.
/// </summary>
public static class Game
{
    /// <summary>Nul tant qu'aucun héros n'est choisi.</summary>
    public static Run? Run { get; set; }

    /// <summary>Lit les données du jeu.</summary>
    /// <exception cref="InvalidDataException">Un fichier de data/ contient une erreur.</exception>
    public static GameData LoadData() =>
        GameData.Parse(Read("cards.json"), Read("enemies.json"), Read("setup.json"));

    /// <summary>Place le héros choisi devant le donjon.</summary>
    public static void NewRun(GameData data, HeroClass heroClass)
    {
        var seed = Random.Shared.Next();
        Godot.GD.Print($"Graine de la partie : {seed}"); // Pour rejouer exactement les mêmes tirages.
        Run = new Run(data, heroClass, seed);
    }

    private static string Read(string file) => Godot.FileAccess.GetFileAsString($"res://data/{file}");
}
