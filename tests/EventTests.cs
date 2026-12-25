using System.Text.Json.Nodes;
using Deckbuilder.Core;
using Xunit;

namespace Deckbuilder.Tests;

/// <summary>Les événements : ce que coûte et rapporte un choix, et ce qui reste après.</summary>
public class EventTests
{
    // Deux étages d'événements, puis le boss.
    private const string Map = """
        [ [ { "type": "event", "next": [0] } ], [ { "type": "event", "next": [0] } ], [ { "type": "boss", "enemies": ["ash_king"] } ] ]
        """;

    private static string Read(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", file));

    private static GameData Load(string events)
    {
        var setup = JsonNode.Parse(Read("setup.json"))!;
        setup["map"] = JsonNode.Parse(Map);
        return GameData.Parse(Read("cards.json"), Read("enemies.json"), setup.ToJsonString(), events);
    }

    /// <summary>Un événement dont le premier choix a ces effets, et le second aucun.</summary>
    private static string Event(string effects, string id = "a") => $$"""
        { "id": "{{id}}", "title": "A", "icon": "", "text": "", "choices": [
          { "text": "", "result": "", "effects": [ {{effects}} ] }, { "text": "", "result": "" } ] }
        """;

    private static Run Enter(string effects, HeroClass heroClass = HeroClass.Warrior, int seed = 1)
    {
        var run = new Run(Load($"[ {Event(effects)} ]"), heroClass, seed);
        run.Enter(0);
        return run;
    }

    [Fact]
    public void A_choice_must_be_made_before_moving_on()
    {
        var run = Enter("");
        Assert.Empty(run.AvailableRooms);
        Assert.Throws<InvalidOperationException>(() => run.StartCombat());

        var choice = run.CurrentEvent!.Choices[1];
        Assert.Empty(run.Choose(choice));
        Assert.Null(run.CurrentEvent);
        Assert.Equal([0], run.AvailableRooms);
        Assert.Throws<InvalidOperationException>(() => run.Choose(choice)); // On ne choisit qu'une fois.
    }

    [Fact]
    public void Hp_are_lost_then_healed_up_to_the_maximum()
    {
        var run = Enter("""{ "type": "hp", "amount": -10 }, { "type": "hp", "amount": 4 }, { "type": "hp", "amount": 99 }""");
        Assert.Equal(["Tu perds 10 PV.", "Tu récupères 4 PV.", "Tu récupères 6 PV."], run.Choose(run.CurrentEvent!.Choices[0]));
        Assert.Equal(run.Hero.MaxHp, run.Hp);
    }

    [Fact]
    public void A_deadly_price_is_refused()
    {
        var run = Enter("""{ "type": "hp", "amount": -999 }""");
        Assert.False(run.CanChoose(run.CurrentEvent!.Choices[0]));
        Assert.Throws<InvalidOperationException>(() => run.Choose(run.CurrentEvent!.Choices[0]));
        Assert.True(run.CanChoose(run.CurrentEvent!.Choices[1]));
    }

    [Theory]
    [InlineData(HeroClass.Warrior)]
    [InlineData(HeroClass.Mage)]
    public void A_gained_card_is_rare_enough_and_named(HeroClass heroClass)
    {
        for (var seed = 0; seed < 100; seed++)
        {
            var run = Enter("""{ "type": "gainCard", "atLeast": "rare" }""", heroClass, seed);
            var size = run.Deck.Count;
            var result = Assert.Single(run.Choose(run.CurrentEvent!.Choices[0]));
            Assert.Equal(size + 1, run.Deck.Count);
            Assert.True(run.Deck[^1].Rarity >= Rarity.Rare);
            Assert.NotEqual(RewardPools.None, run.Deck[^1].Pools & run.Hero.Pools);
            Assert.Contains(run.Deck[^1].Name, result);
        }
    }

    [Fact]
    public void Only_one_copy_of_a_starting_card_is_forgotten()
    {
        var run = Enter("""{ "type": "forgetCard" }""");
        var size = run.Deck.Count;
        run.Choose(run.CurrentEvent!.Choices[0]);
        Assert.Equal(size - 1, run.Deck.Count);
    }

    [Fact]
    public void Events_do_not_come_back_before_all_the_others()
    {
        for (var seed = 0; seed < 20; seed++)
        {
            var run = new Run(Load($"[ {Event("", "a")}, {Event("", "b")} ]"), HeroClass.Warrior, seed);
            run.Enter(0);
            var first = run.CurrentEvent!;
            run.Choose(first.Choices[1]);
            run.Enter(0);
            Assert.NotEqual(first.Id, run.CurrentEvent!.Id);
        }
    }

    [Fact]
    public void An_event_that_could_block_the_player_is_reported()
    {
        const string events = """[ { "id": "trap", "title": "", "icon": "", "text": "", "choices": [ { "text": "", "result": "", "effects": [ { "type": "hp", "amount": -5 } ] } ] } ]""";
        var error = Assert.Throws<InvalidDataException>(() => Load(events));
        Assert.Contains("trap", error.Message);
    }

    // ---- Les vrais événements ----

    [Fact]
    public void Real_events_have_a_text_and_an_icon()
    {
        var events = Load(Read("events.json")).Events.Values;
        Assert.NotEmpty(events);
        foreach (var roomEvent in events)
        {
            Assert.NotEqual("", roomEvent.Title);
            Assert.NotEqual("", roomEvent.Text);
            Assert.NotEqual("", roomEvent.Icon);
            Assert.All(roomEvent.Choices, choice => Assert.NotEqual("", choice.Result));
        }
    }
    
    [Fact]
    public void Max_hp_rise_for_the_whole_run()
    {
        var data = Load($"[ {Event("""{ "type": "maxHp", "amount": 5 }""")} ]");
        var max = data.HeroOf(HeroClass.Warrior).MaxHp;
        var run = new Run(data, HeroClass.Warrior, seed: 1);
        run.Enter(0);
        run.Choose(run.CurrentEvent!.Choices[0]);
        Assert.Equal(max + 5, run.Hero.MaxHp);
        Assert.Equal(max + 5, run.Hp);
        Assert.Equal(max, data.HeroOf(HeroClass.Warrior).MaxHp); // La partie suivante repart de la valeur normale.
    }
    
    [Fact]
    public void Max_hp_lose_for_the_whole_run()
    {
        var data = Load($"[ {Event("""{ "type": "maxHp", "amount": -5 }""")} ]");
        var max = data.HeroOf(HeroClass.Warrior).MaxHp;
        var run = new Run(data, HeroClass.Warrior, seed: 1);
        run.Enter(0);
        run.Choose(run.CurrentEvent!.Choices[0]);
        Assert.Equal(max - 5, run.Hero.MaxHp);
        Assert.Equal(max - 5, run.Hp);
        Assert.Equal(max, data.HeroOf(HeroClass.Warrior).MaxHp); // La partie suivante repart de la valeur normale.
    }
    
    [Fact]
    public void Losing_max_hp_does_not_hurt_a_wounded_hero()
    {
        var run = Enter("""{ "type": "hp", "amount": -30 }, { "type": "maxHp", "amount": -5 }""");
        var max = run.Hero.MaxHp;
        run.Choose(run.CurrentEvent!.Choices[0]);
        Assert.Equal(max - 5, run.Hero.MaxHp);
        Assert.Equal(max - 30, run.Hp);
    }
}
