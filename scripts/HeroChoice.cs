using Deckbuilder.Core;
using Godot;

namespace Deckbuilder;

/// <summary>Un héros proposé sur l'écran de choix : portrait, description, deck et bouton.</summary>
public partial class HeroChoice : PanelContainer
{
    private HeroClass _heroClass;

    /// <summary>
    /// Un événement C# plutôt qu'un [Signal] : un signal Godot ne transporte que des types
    /// connus de Godot, et HeroClass vient de Core.
    /// </summary>
    public event Action<HeroClass>? Chosen;
    /// <summary>Le joueur veut voir l'arbre de ce héros.</summary>
    public event Action<HeroClass>? SkillsAsked;
    
    /// <summary>Le joueur veut changer l'équipement de ce héros.</summary>
    public event Action<HeroClass>? EquipmentAsked;

    public override void _Ready()
    {
        GetNode<Button>("%ChooseButton").Pressed += () => Chosen?.Invoke(_heroClass);
        GetNode<Button>("%SkillsButton").Pressed += () => SkillsAsked?.Invoke(_heroClass);
        GetNode<Button>("%EquipmentButton").Pressed += () => EquipmentAsked?.Invoke(_heroClass);
    }

    /// <summary>À appeler une fois le panneau ajouté à la scène.</summary>
    public void Setup(HeroData hero, GameData data)
    {
        _heroClass = hero.Class;
        // Le même portrait qu'en combat, avec un joueur tout neuf : ses PV sont au maximum.
        HeroViews.AddTo(GetNode("%HeroSlot"), new Player(hero));
        var tree = Game.TreeOf(hero);
        GetNode<ExperienceBar>("%Experience").Display(tree.Level);
        GetNode<Label>("%Description").Text = hero.Description;
        if (hero.Passive is { } passive)
            GetNode<Label>("%Description").Text += $"\n{passive.Name} : {passive.Describe(new Player(hero)).Replace("\n", " ")}";
        GetNode<Label>("%Deck").Text = string.Join(", ", hero.Deck.Select(entry => $"{entry.Value} × {data.Cards[entry.Key].Name}"));
        GetNode<Button>("%SkillsButton").Text = $"Compétences ({tree.Points})";
        GetNode<Button>("%EquipmentButton").Text = $"Équipement ({Game.LoadoutOf(hero).FreeSlots})";
    }
}
