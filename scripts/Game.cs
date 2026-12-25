using Deckbuilder.Core;

namespace Deckbuilder;

/// <summary>
/// La partie en cours, partagée par tous les écrans. Changer de scène détruit l'écran
/// affiché ; ce qui est statique reste.
/// </summary>
public static class Game
{
    /// <summary>« user:// » : un dossier propre au joueur, où un jeu exporté a encore le droit d'écrire.</summary>
    private const string SavePath = "user://progress.json";

    private static Progress? _progress;

    /// <summary>La progression entre les parties, lue au premier besoin.</summary>
    private static Progress Progress => _progress ??= LoadProgress();
    
    /// <summary>Nul tant qu'aucun héros n'est choisi.</summary>
    public static Run? Run { get; set; }
    
    /// <summary>La classe dont l'écran des compétences montre l'arbre.</summary>
    public static HeroClass TreeClass { get; set; }

    /// <summary>Lit les données du jeu.</summary>
    /// <exception cref="InvalidDataException">Un fichier de data/ contient une erreur.</exception>
    public static GameData LoadData() =>
        GameData.Parse(Read("cards.json"), Read("enemies.json"), Read("setup.json"), Read("events.json"));

    /// <summary>Place le héros choisi devant le donjon.</summary>
    public static void NewRun(GameData data, HeroClass heroClass)
    {
        var seed = Random.Shared.Next();
        Godot.GD.Print($"Graine de la partie : {seed}"); // Pour rejouer exactement les mêmes tirages.
        Run = new Run(data, TreeOf(data.HeroOf(heroClass)).Hero, seed);
    }

    /// <summary>L'arbre d'un héros, avec ce que le joueur y a déjà acheté.</summary>
    public static SkillTree TreeOf(HeroData hero) => new(hero, Progress.Of(hero.Class));

    /// <summary>À appeler une seule fois, quand la partie est finie. Renvoie les points gagnés.</summary>
    public static int FinishRun()
    {
        var points = Run!.SkillPoints;
        Progress.Of(Run.Hero.Class).Earned += points;
        SaveProgress();
        return points;
    }

    public static void SaveProgress()
    {
        // « using » ferme le fichier à la fin de la méthode : sans cela, il peut rester vide.
        using var file = Godot.FileAccess.Open(SavePath, Godot.FileAccess.ModeFlags.Write);
        if (file is null) Godot.GD.PushError($"Sauvegarde impossible : {Godot.FileAccess.GetOpenError()}");
        else file.StoreString(Progress.ToJson());
    }

    private static Progress LoadProgress()
    {
        if (!Godot.FileAccess.FileExists(SavePath)) return new Progress(); // Première partie.
        try
        {
            return Progress.Parse(Godot.FileAccess.GetFileAsString(SavePath));
        }
        catch (System.Text.Json.JsonException e)
        {
            // On repart de zéro, mais le fichier abîmé reste à côté : il est peut-être réparable.
            Godot.GD.PushError($"Sauvegarde illisible, mise de côté : {e.Message}");
            Godot.DirAccess.RenameAbsolute(SavePath, SavePath + ".illisible");
            return new Progress();
        }
    }
    
    private static string Read(string file) => Godot.FileAccess.GetFileAsString($"res://data/{file}");
}
