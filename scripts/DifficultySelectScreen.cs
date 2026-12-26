using Deckbuilder.Core;
using Godot;

namespace Deckbuilder;

/// <summary>Le dernier choix avant le donjon : une ligne par difficulté de setup.json.</summary>
public partial class DifficultySelectScreen : Control
{
    [Export] public PackedScene NodeScene { get; set; } = null!;

    public override void _Ready()
    {
        GetNode<Button>("%BackButton").Pressed += () => GetTree().ChangeSceneToFile("res://scenes/HeroSelect.tscn");

        var data = Game.LoadData();
        var loadout = Game.LoadoutOf(data.HeroOf(Game.TreeClass));
        GetNode<ExperienceBar>("%Experience").Display(loadout.Level);
        HeroViews.AddTo(GetNode("%HeroSlot"), new Player(loadout.Hero));

        var enemy = new Enemy(data.Enemies.Values.First()); // N'importe lequel : il ne sert qu'aux descriptions.
        foreach (var difficulty in data.Setup.Difficulties)
        {
            var node = NodeScene.Instantiate<DifficultyNode>();
            GetNode("%Difficulties").AddChild(node); // Avant Setup : _Ready doit avoir eu lieu.
            node.Setup(difficulty, difficulty.IsOpenTo(loadout.Level), Game.HasWon(Game.TreeClass, difficulty), enemy);
            node.Pressed += () => StartRun(data, difficulty);
        }
    }

    private void StartRun(GameData data, DifficultyData difficulty)
    {
        Game.NewRun(data, Game.TreeClass, difficulty);
        GetTree().ChangeSceneToFile("res://scenes/Map.tscn");
    }
}
