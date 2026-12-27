using System.Text.Json.Nodes;
using Deckbuilder.Core;
using Xunit;

namespace Deckbuilder.Tests;

/// <summary>Le butin : d'où vient chaque relique, avec quelle rareté, et ce qu'elle change dans la partie.</summary>
public class LootTests
{
    private static string Read(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", file));

    private static GameData Load(string? map = null, Action<JsonNode>? change = null, string events = "[]", string? relics = null)
    {
        var setup = JsonNode.Parse(Read("setup.json"))!;
        if (map is not null) setup["map"] = JsonNode.Parse(map);
        change?.Invoke(setup);
        return GameData.Parse(Read("cards.json"), Read("enemies.json"), setup.ToJsonString(), events, relicsJson: relics ?? Read("relics.json"));
    }

    [Fact]
    public void A_chest_holds_a_card_and_a_relic()
    {
        var run = new Run(Load(Corridor("treasure", 1)), HeroClass.Warrior, seed: 1);
        var deck = run.Deck.Count;
        run.Enter(0);
        Assert.Equal(deck + 1, run.Deck.Count);
        Assert.Equal(run.FoundRelic, Assert.Single(run.Relics));
    }

    /// <summary>Une rangée de salles toutes pareilles, puis un boss : de quoi vider la réserve de reliques.</summary>
    private static string Corridor(string type, int length) =>
        $$"""[ {{string.Concat(Enumerable.Repeat($$"""[ { "type": "{{type}}", "next": [0] } ], """, length))}} [ { "type": "boss", "enemies": ["ash_king"] } ] ]""";

    [Fact]
    public void Chests_never_give_the_same_relic_twice_nor_a_legendary_one()
    {
        var data = Load(Corridor("treasure", 40));
        for (var seed = 0; seed < 100; seed++)
        {
            var run = new Run(data, HeroClass.Warrior, seed);
            for (var i = 0; i < 40; i++) run.Enter(0);

            Assert.Null(run.FoundRelic); // Tout est trouvé depuis longtemps : le coffre ne donne plus que sa carte.
            Assert.Equal(run.Relics.Count, run.Relics.Distinct().Count());
            Assert.DoesNotContain(run.Relics, relic => relic.Rarity == Rarity.Legendary || relic.Class == HeroClass.Mage);
        }
    }

    [Theory]
    [InlineData(HeroClass.Warrior)]
    [InlineData(HeroClass.Mage)]
    public void Bosses_offer_legendary_relics_of_the_right_class(HeroClass heroClass)
    {
        var data = Load();
        var offered = Enumerable.Range(0, 300).SelectMany(seed => new Run(data, heroClass, seed).DrawBossRelics()).Distinct().ToList();
        Assert.All(offered, relic => Assert.True(relic.Class is null || relic.Class == heroClass));
        // Chaque légendaire finit par sortir.
        Assert.Equal(data.Relics.Values.Count(r => r.Rarity == Rarity.Legendary && (r.Class is null || r.Class == heroClass)),
            offered.Count(relic => relic.Rarity == Rarity.Legendary));
    }

    [Fact]
    public void A_boss_offers_different_relics_and_gives_none_by_itself()
    {
        var run = new Run(Load(), HeroClass.Warrior, seed: 1);
        var choices = run.DrawBossRelics();
        Assert.Equal(3, choices.Distinct().Count());
        Assert.Empty(run.Relics);
        run.AddRelic(choices[0]);
        Assert.Equal(choices[0], Assert.Single(run.Relics));
    }

    [Fact]
    public void Bonuses_last_for_the_run_and_only_for_it()
    {
        var data = Load();
        var hero = data.HeroOf(HeroClass.Warrior);
        var run = new Run(data, HeroClass.Warrior, seed: 1);
        run.AddRelic(new() { Id = "a", Name = "A", Icon = "", Rarity = Rarity.Common, MaxHp = 10, Energy = 1, CardsPerTurn = 2 });
        Assert.Equal((hero.MaxHp + 10, hero.Energy + 1, hero.CardsPerTurn + 2), (run.Hero.MaxHp, run.Hero.Energy, run.Hero.CardsPerTurn));
        Assert.Equal(run.Hero.MaxHp, run.Hp);
        Assert.Equal(hero, new Run(data, HeroClass.Warrior, seed: 1).Hero);
    }

    [Fact]
    public void Relics_follow_the_hero_into_combat()
    {
        var run = new Run(Load("""[ [ { "type": "combat", "enemies": ["ash_wolf"], "next": [0] } ], [ { "type": "boss", "enemies": ["ash_king"] } ] ]"""), HeroClass.Warrior, seed: 1);
        run.AddRelic(new() { Id = "a", Name = "A", Icon = "", Rarity = Rarity.Common, Trigger = RelicTrigger.CombatStart, Effects = [new BlockEffect(7)] });
        run.Enter(0);
        var combat = run.StartCombat();
        combat.Start();
        Assert.Equal(7, combat.Player.Block);
    }

    [Fact]
    public void An_event_can_give_a_relic_until_none_is_left()
    {
        const string events = """
            [ { "id": "a", "title": "", "icon": "", "text": "", "choices": [ { "text": "", "result": "", "effects": [ { "type": "gainRelic" } ] } ] } ]
            """;
        var run = new Run(Load(Corridor("event", 40), events: events), HeroClass.Warrior, seed: 1);
        run.Enter(0);
        var result = Assert.Single(run.Choose(run.CurrentEvent!.Choices[0]));
        Assert.Contains($"« {Assert.Single(run.Relics).Name} »", result);
        for (var i = 1; i < 39; i++)
        {
            run.Enter(0);
            run.Choose(run.CurrentEvent!.Choices[0]);
        }

        run.Enter(0);
        Assert.Contains("vide", Assert.Single(run.Choose(run.CurrentEvent!.Choices[0]))); // Pas d'erreur, et la partie continue.
        Assert.Equal([0], run.AvailableRooms);
    }

    [Theory]
    [InlineData("elite", """{ "common": 1, "legendary": 1 }""", "boss")]
    [InlineData("event", """{ "common": 0 }""", "poids")]
    [InlineData("treasure", null, "treasure")]
    public void Broken_odds_are_reported(string source, string? odds, string expectedInMessage)
    {
        var error = Assert.Throws<InvalidDataException>(() => Load(change: setup =>
        {
            if (odds is null) setup["relicOdds"]!.AsObject().Remove(source);
            else setup["relicOdds"]![source] = JsonNode.Parse(odds);
        }));
        Assert.Contains(expectedInMessage, error.Message);
    }
}
