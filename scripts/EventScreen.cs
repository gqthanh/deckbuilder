using Deckbuilder.Core;
using Godot;

namespace Deckbuilder;

/// <summary>Une rencontre sans combat : une histoire, des choix, puis ce qui en résulte.</summary>
public partial class EventScreen : Control
{
    private const string MapScene = "res://scenes/Map.tscn";

    private Container _choices = null!;

    public override void _Ready()
    {
        _choices = GetNode<Container>("%Choices");

        if (Game.Run?.CurrentEvent is not { } roomEvent)
        {
            // L'écran ne s'ouvre que depuis la carte.
            GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, MapScene);
            return;
        }

        GetNode<Label>("%Title").Text = roomEvent.Title;
        Decors.Show(this, Game.Run.Place);
        GetNode<TextureRect>("%Icon").Texture = Icons.Load(roomEvent.Icon);
        GetNode<Label>("%Text").Text = roomEvent.Text;
        ShowHp(Game.Run);
        GetNode<RelicBar>("%Relics").ShowRelics(Game.Run);
        foreach (var choice in roomEvent.Choices) AddChoice(Game.Run, choice);
    }

    private void AddChoice(Run run, EventChoice choice)
    {
        var effects = string.Join(". ", choice.Effects.Select(effect => effect.Describe()));
        var button = AddButton(effects == "" ? choice.Text : $"{choice.Text}\n{effects}.");
        button.Disabled = !run.CanChoose(choice);
        button.Pressed += () => Choose(run, choice);
    }

    /// <summary>Remplace les choix par la suite de l'histoire et un bouton pour repartir.</summary>
    private void Choose(Run run, EventChoice choice)
    {
        var results = run.Choose(choice);
        GetNode<Label>("%Text").Text = string.Join("\n", results.Prepend(choice.Result + "\n"));
        ShowHp(run);
        GetNode<RelicBar>("%Relics").ShowRelics(run);
        
        foreach (var child in _choices.GetChildren()) child.QueueFree();
        AddButton("Continuer").Pressed += () => GetTree().ChangeSceneToFile(MapScene);
    }

    private Button AddButton(string text)
    {
        var button = new Button
        {
            Text = text,
            FocusMode = FocusModeEnum.None,
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
            CustomMinimumSize = new Vector2(460, 0),
        };
        _choices.AddChild(button);
        return button;
    }

    private void ShowHp(Run run) => GetNode<Label>("%Hp").Text = $"{run.Hp} / {run.Hero.MaxHp}";
}
