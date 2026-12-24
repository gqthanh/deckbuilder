using Deckbuilder.Core;

namespace Deckbuilder;

/// <summary>
/// La partie en cours, partagée par la carte et le combat. Changer de scène détruit l'écran
/// affiché ; ce qui est statique reste.
/// </summary>
public static class Game
{
    /// <summary>Nul quand il faut commencer une nouvelle partie.</summary>
    public static Run? Run { get; set; }

    /// <summary>Lit les données et place le héros devant le donjon.</summary>
    /// <exception cref="InvalidDataException">Un fichier de data/ contient une erreur.</exception>
    public static Run NewRun()
    {
        var data = GameData.Parse(Read("cards.json"), Read("enemies.json"), Read("setup.json"));
        var seed = Random.Shared.Next();
        Godot.GD.Print($"Graine de la partie : {seed}"); // Pour rejouer exactement les mêmes tirages.
        return Run = new Run(data, seed);
    }

    private static string Read(string file) => Godot.FileAccess.GetFileAsString($"res://data/{file}");
}
