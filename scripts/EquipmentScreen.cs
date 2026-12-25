using Deckbuilder.Core;
using Godot;

namespace Deckbuilder;

/// <summary>
/// Les équipements d'un héros, une colonne par place. Comme l'arbre, cet écran dessine
/// l'état de Loadout et lui transmet l'équipement cliqué.
/// </summary>
public partial class EquipmentScreen : Control
{
    [Export] public PackedScene NodeScene { get; set; } = null!;

    private Loadout _loadout = null!;
    private HeroView _hero = null!;
    private Container _slots = null!;

    public override void _Ready()
    {
        _slots = GetNode<Container>("%Slots");
        GetNode<Button>("%BackButton").Pressed += () => GetTree().ChangeSceneToFile("res://scenes/HeroSelect.tscn");

        var data = Game.LoadData();
        _loadout = Game.LoadoutOf(data.HeroOf(Game.TreeClass));
        GetNode<ExperienceBar>("%Experience").Display(_loadout.Level);
        _hero = HeroViews.AddTo(GetNode("%HeroSlot"), new Player(_loadout.Hero));
        Refresh();
    }

    private void Toggle(EquipmentData item)
    {
        if (!_loadout.Toggle(item)) return;
        Game.SaveProgress();
        Refresh();
    }

    /// <summary>Efface tout et redessine : mettre un équipement en enlève souvent un autre.</summary>
    private void Refresh()
    {
        var hero = new Player(_loadout.Hero);
        GetNode<Label>("%Stats").Text = $"{hero.Data.Energy} énergie, {hero.Data.CardsPerTurn} cartes par tour";
        _hero.Show(hero.Snapshot());

        foreach (var child in _slots.GetChildren()) child.QueueFree();
        foreach (var slot in Enum.GetValues<EquipmentSlot>()) AddColumn(slot, hero);
    }

    private void AddColumn(EquipmentSlot slot, Player hero)
    {
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 16);
        _slots.AddChild(column);
        column.AddChild(new Label
        {
            Text = slot.Name(),
            ThemeTypeVariation = "NumberLabel",
            HorizontalAlignment = HorizontalAlignment.Center,
        });

        foreach (var item in _loadout.Items.Where(item => item.Slot == slot))
        {
            var node = NodeScene.Instantiate<EquipmentNode>();
            column.AddChild(node); // Avant Setup : _Ready doit avoir eu lieu.
            node.Setup(item, _loadout.StateOf(item), hero);
            node.Pressed += () => Toggle(item);
        }
    }
}
