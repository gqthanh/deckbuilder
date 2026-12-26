using Deckbuilder.Core;
using Godot;

namespace Deckbuilder;

/// <summary>Le premier écran du jeu : un panneau par héros de setup.json.</summary>
public partial class HeroSelectScreen : Control
{
    [Export] public PackedScene ChoiceScene { get; set; } = null!;

    private GameData _data = null!;

    public override void _Ready()
    {
        Game.Run = null; // Revenir ici, c'est abandonner la partie en cours.
        try
        {
            _data = Game.LoadData();
        }
        catch (InvalidDataException e)
        {
            GD.PushError(e.Message);
            GetNode<Label>("%Message").Text = e.Message;
            return;
        }

        foreach (var hero in _data.Setup.Heroes)
        {
            var choice = ChoiceScene.Instantiate<HeroChoice>();
            GetNode("%Heroes").AddChild(choice); // Avant Setup : _Ready doit avoir eu lieu.
            choice.Setup(Game.LoadoutOf(hero).Hero, _data);
            choice.Chosen += ShowDifficulties;
            choice.SkillsAsked += ShowSkills;
            choice.EquipmentAsked += ShowEquipment;
        }
    }

    private void ShowDifficulties(HeroClass heroClass)
    {
        Game.TreeClass = heroClass;
        GetTree().ChangeSceneToFile("res://scenes/DifficultySelect.tscn");
    }
    
    private void ShowSkills(HeroClass heroClass)
    {
        Game.TreeClass = heroClass;
        GetTree().ChangeSceneToFile("res://scenes/SkillTree.tscn");
    }
    
    private void ShowEquipment(HeroClass heroClass)
    {
        Game.TreeClass = heroClass;
        GetTree().ChangeSceneToFile("res://scenes/Equipment.tscn");
    }
}
