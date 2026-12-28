using Deckbuilder.Core;
using Godot;

namespace Deckbuilder;

/// <summary>
/// Le menu de pause. C'est un autoload : Godot le crée au lancement et le garde quand la scène
/// change, donc il marche partout sans être ajouté à chaque écran. Dans la scène, son « Process
/// Mode » vaut « Always » : sinon, il s'arrêterait avec le reste et on ne pourrait plus le fermer.
/// </summary>
public partial class PauseMenu : CanvasLayer
{
    private const string AbandonText = "Abandonner la partie";

    private Control _panel = null!;
    private TextureButton _open = null!;
    private Button _abandon = null!;

    public override void _Ready()
    {
        _panel = GetNode<Control>("%Panel");
        _open = GetNode<TextureButton>("%OpenButton");
        _abandon = GetNode<Button>("%AbandonButton");

        _open.Pressed += Open;
        _abandon.Pressed += Abandon;
        GetNode<Button>("%ContinueButton").Pressed += Close;
        GetNode<Button>("%MenuButton").Pressed += Leave;
    }

    /// <summary>Hors d'une partie, au menu ou devant l'arbre de compétences, il n'y a rien à mettre en pause.</summary>
    private static bool CanOpen => Game.Run is { IsOver: false };

    public override void _Process(double delta) => _open.Visible = CanOpen && !_panel.Visible;

    /// <summary>
    /// Un autoload est placé avant l'écran dans l'arbre, et _Input commence par la fin : l'écran
    /// reçoit donc Échap d'abord, et peut le garder pour lui, par exemple pour annuler une carte.
    /// </summary>
    public override void _Input(InputEvent @event)
    {
        if (!@event.IsActionPressed("ui_cancel")) return; // Échap, ou B sur une manette.

        if (_panel.Visible) Close();
        else if (CanOpen) Open();
    }

    /// <summary>Ce que le joueur perd, ou pas, s'il quitte maintenant.</summary>
    private static string NoteFor(Run run, bool inCombatScreen)
    {
        // Étage 0 dans l'écran de combat : on vient de changer de lieu, et l'on choisit sa relique ou sa carte.
        if (inCombatScreen && (run.NextPlace is not null || run.Floor == 0))
            return "Le boss est vaincu. Si tu quittes, tu reprendras au choix : continuer ou rentrer.";
        return inCombatScreen || run.CurrentEvent is not null
            ? "Si tu quittes maintenant, tu reprendras au début de cette salle."
            : "Ta partie est enregistrée. Tu peux quitter et reprendre plus tard.";
    }
    
    private void Open()
    {
        _abandon.Text = AbandonText;
        var inRoom = GetTree().CurrentScene is CombatScreen || Game.Run!.CurrentEvent is not null;
        GetNode<Label>("%Note").Text = NoteFor(Game.Run!, GetTree().CurrentScene is CombatScreen);
        _panel.Show();
        GetTree().Paused = true;
    }

    private void Close()
    {
        _panel.Hide();
        GetTree().Paused = false;
    }

    private void Leave()
    {
        Close(); // Sans cela, le menu principal arriverait en pause lui aussi.
        GetTree().ChangeSceneToFile("res://scenes/MainMenu.tscn");
    }

    /// <summary>Le premier clic demande confirmation, le second abandonne.</summary>
    private void Abandon()
    {
        if (_abandon.Text == AbandonText)
        {
            _abandon.Text = "Sûr ? Tout sera perdu";
            return;
        }
        Game.DeleteRun();
        Leave();
    }
}
