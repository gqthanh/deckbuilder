using System.Text.Json.Nodes;
using Deckbuilder.Core;
using Xunit;

namespace Deckbuilder.Tests;

/// <summary>Les équipements : qui peut les porter, et ce qu'ils changent en combat.</summary>
public class EquipmentTests
{
    // ---- Quelques objets, indépendants de ceux de equipments.json ----

    private const string Items = """
        [ { "id": "stick", "name": "Bâton", "icon": "", "slot": "weapon", "level": 1, "maxHp": 1 },
          { "id": "sword", "name": "Épée", "icon": "", "slot": "weapon", "class": "warrior", "level": 2,
            "startEffects": [ { "type": "status", "status": "strength", "amount": 2, "scope": "self" } ] },
          { "id": "wand", "name": "Baguette", "icon": "", "slot": "weapon", "class": "mage", "level": 2, "maxHp": 1 },
          { "id": "plate", "name": "Plastron", "icon": "", "slot": "armor", "level": 3, "maxHp": 10,
            "startEffects": [ { "type": "block", "amount": 7 } ] },
          { "id": "ring", "name": "Bague", "icon": "", "slot": "trinket", "level": 3, "energy": 1, "cardsPerTurn": 1,
            "startEffects": [ { "type": "energy", "amount": 1 }, { "type": "draw", "amount": 1 } ] } ]
        """;

    private static string Read(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", file));

    private static GameData Load(string? items = null) =>
        GameData.Parse(Read("cards.json"), Read("enemies.json"), Read("setup.json"), equipmentJson: items ?? Items);

    private static Loadout LoadoutAt(int level, GameData? data = null, HeroProgress? progress = null)
    {
        data ??= Load();
        progress ??= new HeroProgress();
        progress.Experience = data.Setup.Levels.TotalFor(level);
        return new Loadout(data.HeroOf(HeroClass.Warrior), progress, data);
    }

    private static EquipmentData Item(Loadout loadout, string id) => loadout.Items.Single(item => item.Id == id);

    private static bool Toggle(Loadout loadout, string id) => loadout.Toggle(Item(loadout, id));

    // ---- Porter ----

    [Fact]
    public void An_item_waits_for_its_level()
    {
        Assert.False(Toggle(LoadoutAt(level: 1), "sword"));
        Assert.Equal(EquipmentState.LevelTooLow, LoadoutAt(level: 1).StateOf(Item(LoadoutAt(level: 1), "sword")));
        Assert.True(Toggle(LoadoutAt(level: 2), "sword"));
    }

    [Fact]
    public void One_item_per_slot_and_a_second_click_removes_it()
    {
        var loadout = LoadoutAt(level: 2);
        Toggle(loadout, "stick");
        Toggle(loadout, "sword");
        Assert.Equal(EquipmentState.Available, loadout.StateOf(Item(loadout, "stick")));
        Assert.Equal(EquipmentState.Worn, loadout.StateOf(Item(loadout, "sword")));

        Toggle(loadout, "sword");
        Assert.Equal(EquipmentState.Available, loadout.StateOf(Item(loadout, "sword")));
    }

    [Fact]
    public void Only_the_items_of_the_class_are_listed() =>
        Assert.DoesNotContain(LoadoutAt(level: 1).Items, item => item.Id == "wand");

    [Fact]
    public void A_worn_item_whose_level_was_raised_no_longer_counts()
    {
        var progress = new HeroProgress();
        progress.Equipment[EquipmentSlot.Armor] = "plate";
        progress.Equipment[EquipmentSlot.Trinket] = "un_ancien_objet";
        var data = Load();
        Assert.Equal(data.HeroOf(HeroClass.Warrior).MaxHp, LoadoutAt(level: 2, data, progress).Hero.MaxHp);
        Assert.Equal(data.HeroOf(HeroClass.Warrior).MaxHp + 10, LoadoutAt(level: 3, data, progress).Hero.MaxHp);
    }

    // ---- En combat ----

    [Fact]
    public void Worn_items_change_the_hero_and_the_start_of_the_combat()
    {
        var data = Load();
        var loadout = LoadoutAt(level: 3, data);
        foreach (var id in new[] { "sword", "plate", "ring" }) Assert.True(Toggle(loadout, id));

        var hero = data.HeroOf(HeroClass.Warrior);
        var combat = data.CreateCombat(loadout.Hero, data.StartingDeck(hero), ["ash_wolf"], seed: 1);
        combat.Start();
        Assert.Equal(hero.MaxHp + 10, combat.Player.MaxHp);
        Assert.Equal(2, combat.Player.Get(Status.Strength));
        Assert.Equal(7, combat.Player.Block);
        Assert.Equal(hero.Energy + 2, combat.Energy);
        Assert.Equal(hero.CardsPerTurn + 2, combat.Hand.Count);

        // Au deuxième tour, il ne reste que les bonus permanents.
        combat.EndTurn();
        Assert.Equal(hero.Energy + 1, combat.Energy);
        Assert.Equal(2, combat.Player.Get(Status.Strength));
    }

    [Fact]
    public void Skills_and_equipment_add_up()
    {
        var data = Load();
        var progress = new HeroProgress { Experience = data.Setup.Levels.TotalFor(3) };
        var hero = data.HeroOf(HeroClass.Warrior);
        var tree = new SkillTree(hero, progress, data.Setup.Levels);
        Assert.True(tree.Buy(tree.Skills.Single(s => s.Id == "tough_skin")));
        var loadout = new Loadout(tree.Hero, progress, data);
        Toggle(loadout, "plate");
        Assert.Equal(tree.Hero.MaxHp + 10, loadout.Hero.MaxHp);
        Assert.True(tree.Hero.MaxHp > hero.MaxHp);
    }

    // ---- Les niveaux et la sauvegarde ----

    [Fact]
    public void A_level_up_announces_the_new_items()
    {
        var loadout = LoadoutAt(level: 1);
        var levels = Load().Setup.Levels;
        var gain = new ExperienceGain(0, levels.TotalFor(2));
        Assert.Equal(["sword"], loadout.UnlockedBy(gain).Select(item => item.Id));
        Assert.Empty(loadout.UnlockedBy(new ExperienceGain(0, 1)));
    }

    [Fact]
    public void Worn_items_survive_a_save()
    {
        var progress = new Progress();
        progress.Of(HeroClass.Mage).Equipment[EquipmentSlot.Weapon] = "wand";
        var loaded = Progress.Parse(progress.ToJson());
        Assert.Equal("wand", loaded.Of(HeroClass.Mage).Equipment[EquipmentSlot.Weapon]);
    }

    // ---- Les fautes dans equipments.json ----

    [Theory]
    [InlineData("\"level\": 0, \"maxHp\": 1", "level")]
    [InlineData("\"level\": 99, \"maxHp\": 1", "niveau maximum")]
    [InlineData("\"level\": 1", "n'apporte rien")]
    [InlineData("\"level\": 1, \"startEffects\": [ { \"type\": \"damage\", \"amount\": 3 } ]", "cible")]
    public void Broken_items_are_reported(string fields, string expectedInMessage)
    {
        var error = Assert.Throws<InvalidDataException>(() =>
            Load($$"""[ { "id": "a", "name": "A", "icon": "", "slot": "weapon", {{fields}} } ]"""));
        Assert.Contains(expectedInMessage, error.Message);
    }

    // ---- Les vrais équipements ----

    [Theory]
    [InlineData(HeroClass.Warrior)]
    [InlineData(HeroClass.Mage)]
    public void Every_class_can_fill_every_slot(HeroClass heroClass)
    {
        var data = Load(Read("equipments.json"));
        var items = new Loadout(data.HeroOf(heroClass), new HeroProgress(), data).Items;
        Assert.All(Enum.GetValues<EquipmentSlot>(), slot => Assert.Contains(items, item => item.Slot == slot));
    }
    
    [Fact]
    public void Free_slots_are_the_empty_ones_that_can_be_filled()
    {
        Assert.Equal(1, LoadoutAt(level: 1).FreeSlots); // Seul le bâton est portable.
        var loadout = LoadoutAt(level: 3);
        Assert.Equal(3, loadout.FreeSlots);
        Toggle(loadout, "sword");
        Assert.Equal(2, loadout.FreeSlots);
    }
}
