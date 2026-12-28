using System.Text.Json.Nodes;
using Deckbuilder.Core;
using Xunit;

namespace Deckbuilder.Tests;

/// <summary>Retirer du deck la carte de son choix, chez le marchand ou dans un événement.</summary>
public class RemovalTests
{
    private static string Read(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", file));

    private static string Event(string effects) => $$"""
        [ { "id": "a", "title": "", "icon": "", "text": "", "choices": [
            { "text": "", "result": "", "effects": [ {{effects}} ] }, { "text": "", "result": "" } ] } ]
        """;

    /// <summary>Un coffre plein d'or, puis la salle voulue. Le deck de départ a « copies » exemplaires de Frappe et de Garde.</summary>
    private static Run Enter(string room, int copies = 4, string effects = """{ "type": "removeCard" }""")
    {
        var setup = JsonNode.Parse(Read("setup.json"))!;
        setup["map"] = JsonNode.Parse($$"""
            [ [ { "type": "treasure", "next": [0] } ], [ { "type": "{{room}}", "next": [0] } ], [ { "type": "boss", "enemies": ["ash_king"] } ] ]
            """);
        setup["gold"]!["treasure"] = new JsonObject { ["min"] = 999, ["max"] = 999 };
        setup["heroes"]![0]!["deck"] = new JsonObject { ["strike"] = copies, ["guard"] = copies };
        var data = GameData.Parse(Read("cards.json"), Read("enemies.json"), setup.ToJsonString(), Event(effects), relicsJson: Read("relics.json"));
        var run = new Run(data, HeroClass.Warrior, seed: 1);
        run.Enter(0);
        run.Enter(0);
        return run;
    }

    private static int Count(Run run, string id) => run.Deck.Count(card => card.Id == id);

    private static CardData Card(Run run, string id) => run.Deck.First(card => card.Id == id);

    private static RemovalItem Removal(Run run) => Assert.Single(run.CurrentShop!.OfType<RemovalItem>());

    [Fact]
    public void The_merchant_removes_one_copy_of_the_chosen_card()
    {
        var run = Enter("merchant");
        var (gold, size, item) = (run.Gold, run.Deck.Count, Removal(run));
        run.Buy(item, Card(run, "guard"));
        Assert.Equal((4, 3, size - 1), (Count(run, "strike"), Count(run, "guard"), run.Deck.Count));
        Assert.Equal(gold - item.Price, run.Gold);
        Assert.False(run.CanBuy(item)); // Une seule fois par marchand.
    }

    [Fact]
    public void Nothing_is_paid_without_a_card_of_the_deck()
    {
        var run = Enter("merchant");
        var (gold, size, item) = (run.Gold, run.Deck.Count, Removal(run));
        Assert.Throws<ArgumentException>(() => run.Buy(item));
        Assert.Throws<ArgumentException>(() => run.Buy(item, Card(run, "guard") with { Id = "stranger" }));
        Assert.Equal((gold, size), (run.Gold, run.Deck.Count));
        Assert.True(run.CanBuy(item));
    }

    [Fact]
    public void An_event_removes_the_chosen_card_too()
    {
        var run = Enter("event");
        var choice = run.CurrentEvent!.Choices[0];
        Assert.Throws<ArgumentException>(() => run.Choose(choice));
        Assert.NotNull(run.CurrentEvent); // Raté : l'événement attend toujours.

        var strike = Card(run, "strike");
        Assert.Contains(strike.Name, Assert.Single(run.Choose(choice, strike)));
        Assert.Equal((3, 4), (Count(run, "strike"), Count(run, "guard")));
        Assert.Equal([0], run.AvailableRooms);
    }

    [Theory]
    [InlineData("merchant")]
    [InlineData("event")]
    public void A_tiny_deck_is_protected(string room)
    {
        // 2 Frappes, 2 Gardes et la carte du coffre : le minimum.
        var run = Enter(room, copies: 2);
        Assert.Equal(Run.SmallestDeck, run.Deck.Count);
        if (room == "event") Assert.False(run.CanChoose(run.CurrentEvent!.Choices[0]));
        else Assert.False(run.CanBuy(Removal(run)));
    }

    [Fact]
    public void Two_losses_in_one_choice_are_reported()
    {
        // La carte oubliée au hasard pourrait être celle que le joueur vient de choisir.
        var error = Assert.Throws<InvalidDataException>(() => Enter("event", effects: """{ "type": "forgetCard" }, { "type": "removeCard" }"""));
        Assert.Contains("removeCard", error.Message);
    }
}
