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
    
    /// <summary>La partie en cours. À part, pour qu'un fichier abîmé n'emporte pas l'autre.</summary>
    private const string RunPath = "user://run.json";

    private static Progress? _progress;
    
    /// <summary>Les dernières données lues. Chaque écran appelle LoadData avant tout le reste.</summary>
    private static GameData _data = null!;

    /// <summary>La progression entre les parties, lue au premier besoin.</summary>
    private static Progress Progress => _progress ??= LoadProgress();
    
    /// <summary>Le prix des niveaux, pour les écrans qui montrent une barre d'expérience.</summary>
    public static LevelCurve Levels => _data.Setup.Levels;
    
    /// <summary>La partie que l'on joue en ce moment. Nul au menu et dans le choix du héros.</summary>
    public static Run? Run { get; set; }
    
    /// <summary>La classe choisie, pour les écrans qui suivent : compétences, équipement, difficulté.</summary>
    public static HeroClass TreeClass { get; set; }

    /// <summary>Lit les données du jeu.</summary>
    /// <exception cref="InvalidDataException">Un fichier de data/ contient une erreur.</exception>
    public static GameData LoadData()
    {
        _data = GameData.Parse(Read("cards.json"), Read("enemies.json"), Read("setup.json"), Read("events.json"), Read("equipments.json"), Read("relics.json"));
        Progress.ConvertOldPoints(_data.Setup.Levels); // Sans effet sur une sauvegarde déjà convertie.
        return _data;
    }

    /// <summary>Place le héros choisi devant le donjon.</summary>
    public static void NewRun(GameData data, HeroClass heroClass, DifficultyData difficulty)
    {
        var seed = Random.Shared.Next();
        Godot.GD.Print($"Graine de la partie : {seed}"); // Pour rejouer exactement les mêmes tirages.
        Run = new Run(data, LoadoutOf(data.HeroOf(heroClass)).Hero, seed, difficulty);
    }

    /// <summary>L'arbre d'un héros, avec ce que le joueur y a déjà acheté.</summary>
    public static SkillTree TreeOf(HeroData hero) => new(hero, Progress.Of(hero.Class), _data.Setup.Levels);

    public static bool HasWon(HeroClass heroClass, DifficultyData difficulty) => Progress.Of(heroClass).Won.Contains(difficulty.Id);
    
    /// <summary>Ce que porte un héros, par-dessus les bonus de son arbre.</summary>
    public static Loadout LoadoutOf(HeroData hero) => new(TreeOf(hero).Hero, Progress.Of(hero.Class), _data);
    
    /// <summary>À appeler une seule fois, quand la partie est finie. Renvoie l'expérience d'avant et d'après.</summary>
    public static ExperienceGain FinishRun()
    {
        var progress = Progress.Of(Run!.Hero.Class);
        var before = progress.Experience;
        progress.Experience += Run.Experience;
        if (Run.IsComplete) progress.Win(Run.Difficulty.Id);
        SaveProgress();
        DeleteRun(); // Terminée : on ne la reprend plus.
        return new ExperienceGain(before, progress.Experience);
    }

    public static void SaveProgress() => Write(SavePath, Progress.ToJson());

    // ---- La partie en cours ---------------------------------------------------------------

    /// <summary>Enregistre la partie, si l'on est entre deux salles.</summary>
    /// <param name="entering">La salle où l'on entre : la reprise y ramènera.</param>
    public static void SaveRun(int? entering = null)
    {
        if (Run is { CanSave: true }) Write(RunPath, (Run.Save() with { Entering = entering }).ToJson());
    }

    /// <summary>La partie enregistrée, ou null s'il n'y en a pas. C'est à l'écran de décider s'il la reprend.</summary>
    public static Run? LoadRun(GameData data) => ReadSave(RunPath, json => Run.Restore(data, RunSave.Parse(json)));

    public static void DeleteRun()
    {
        if (Godot.FileAccess.FileExists(RunPath)) Godot.DirAccess.RemoveAbsolute(RunPath);
    }

    // ---- Les fichiers -----------------------------------------------------------------------

    private static void Write(string path, string text)
    {
        // « using » ferme le fichier à la fin de la méthode : sans cela, il peut rester vide.
        using var file = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Write);
        if (file is null) Godot.GD.PushError($"Sauvegarde impossible : {Godot.FileAccess.GetOpenError()}");
        else file.StoreString(text);
    }

    private static Progress LoadProgress() => ReadSave(SavePath, Progress.Parse) ?? new Progress();

    /// <summary>Lit un fichier du joueur. Null s'il n'existe pas encore, ou s'il est illisible.</summary>
    private static T? ReadSave<T>(string path, Func<string, T> parse) where T : class
    {
        if (!Godot.FileAccess.FileExists(path)) return null;
        try
        {
            return parse(Godot.FileAccess.GetFileAsString(path));
        }
        catch (Exception e) when (e is System.Text.Json.JsonException or InvalidDataException)
        {
            // On repart sans lui, mais le fichier abîmé reste à côté : il est peut-être réparable.
            Godot.GD.PushError($"Sauvegarde illisible, mise de côté : {e.Message}");
            Godot.DirAccess.RenameAbsolute(path, path + ".illisible");
            return null;
        }
    }
    
    private static string Read(string file) => Godot.FileAccess.GetFileAsString($"res://data/{file}");
}
