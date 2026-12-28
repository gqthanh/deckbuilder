using Deckbuilder.Core;
using Godot;

namespace Deckbuilder;

/// <summary>La page d'accueil : reprendre la partie enregistrée, en commencer une autre, ou quitter.</summary>
public partial class MainMenuScreen : Control
{
    public override void _Ready()
    {
        Game.Run = null; // La partie en cours, s'il y en a une, est dans le fichier.
        GetNode<Button>("%QuitButton").Pressed += () => GetTree().Quit();
        GetNode<Button>("%FullscreenButton").Pressed += ToggleFullscreen;
        try
        {
            ShowSavedRun(Game.LoadRun(Game.LoadData()));
        }
        catch (InvalidDataException e)
        {
            // Une erreur dans data/ : sans données, on ne peut que quitter.
            GD.PushError(e.Message);
            GetNode<Label>("%Saved").Text = e.Message;
            return;
        }

        var newRun = GetNode<Button>("%NewRunButton");
        newRun.Disabled = false;
        newRun.Pressed += () => GetTree().ChangeSceneToFile("res://scenes/HeroSelect.tscn");
    }

    private void ShowSavedRun(Run? run)
    {
        if (run is null) return; // Le bouton « Reprendre » reste caché.

        var where = run.NextPlace is not null ? "boss vaincu" : run.Floor == 0 ? "à l'entrée" : $"étage {run.Floor} sur {run.Map.Count}";
        GetNode<Label>("%Saved").Text = $"{run.Hero.Name}, {run.Difficulty.Name}\n{run.Place.Name}, {where}, {run.Hp} / {run.Hero.MaxHp} PV";
        var resume = GetNode<Button>("%ResumeButton");
        resume.Show();
        resume.Pressed += () =>
        {
            Game.Run = run;
            var onMap = run.CanSave && run.NextPlace is null;
            var scene = onMap ? "Map" : run.CurrentEvent is not null ? "Event" : "Combat"; // Le carrefour est dans l'écran de combat.
            GetTree().ChangeSceneToFile($"res://scenes/{scene}.tscn");
        };
    }
    
    private static void ToggleFullscreen()
    {
        var isFullscreen = DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen;
        DisplayServer.WindowSetMode(isFullscreen ? DisplayServer.WindowMode.Windowed : DisplayServer.WindowMode.Fullscreen);
    }
}
