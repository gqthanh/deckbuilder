using System.Text.Json.Nodes;
using Deckbuilder.Core;
using Xunit;

namespace Deckbuilder.Tests;

/// <summary>Les héros de setup.json : chacun a sa classe, ses PV et son deck.</summary>
public class HeroTests
{
    private static string Read(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", file));

    /// <summary>Les vraies données, après une retouche de setup.json.</summary>
    private static GameData Load(Action<JsonNode>? change = null)
    {
        var setup = JsonNode.Parse(Read("setup.json"))!;
        change?.Invoke(setup);
        return GameData.Parse(Read("cards.json"), Read("enemies.json"), setup.ToJsonString());
    }

    public static TheoryData<HeroClass> Heroes => [.. Load().Setup.Heroes.Select(h => h.Class)];

    [Theory]
    [MemberData(nameof(Heroes))]
    public void A_run_starts_with_the_hp_and_the_deck_of_its_hero(HeroClass heroClass)
    {
        var data = Load();
        var hero = data.HeroOf(heroClass);
        var run = new Run(data, heroClass, seed: 1);
        Assert.Equal(hero, run.Hero);
        Assert.Equal(hero.MaxHp, run.Hp);
        Assert.Equal(hero.Deck.Values.Sum(), run.Deck.Count);
        Assert.All(run.Deck, card => Assert.True(hero.Deck.ContainsKey(card.Id)));
    }

    [Fact]
    public void Two_heroes_with_the_same_class_are_reported()
    {
        var error = Assert.Throws<InvalidDataException>(() =>
            Load(setup => setup["heroes"]!.AsArray().Add(setup["heroes"]![0]!.DeepClone())));
        Assert.Contains("même classe", error.Message);
    }

    [Fact]
    public void An_empty_deck_is_reported()
    {
        var error = Assert.Throws<InvalidDataException>(() =>
            Load(setup => setup["heroes"]![0]!["deck"] = new JsonObject()));
        Assert.Contains("deck", error.Message);
    }

    [Fact]
    public void A_setup_without_hero_is_reported()
    {
        var error = Assert.Throws<InvalidDataException>(() => Load(setup => setup["heroes"] = new JsonArray()));
        Assert.Contains("héros", error.Message);
    }
}
