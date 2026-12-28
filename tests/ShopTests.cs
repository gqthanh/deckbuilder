using System.Text.Json.Nodes;
using Deckbuilder.Core;
using Xunit;

namespace Deckbuilder.Tests;

/// <summary>Le marchand : ce qu'il vend, ce qu'il refuse, et ce que devient l'or.</summary>
public class ShopTests
{
    private static string Read(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", file));

    /// <summary>Un coffre qui donne « gold » pièces, le marchand, un repos, puis le boss.</summary>
    private static GameData Load(int gold = 9999, Action<JsonNode>? change = null)
    {
        var setup = JsonNode.Parse(Read("setup.json"))!;
        setup["map"] = JsonNode.Parse("""
            [ [ { "type": "treasure", "next": [0] } ], [ { "type": "merchant", "next": [0] } ],
              [ { "type": "rest", "next": [0] } ], [ { "type": "boss", "enemies": ["ash_king"] } ] ]
            """);
        setup["gold"]!["treasure"] = new JsonObject { ["min"] = gold, ["max"] = gold };
        change?.Invoke(setup);
        return GameData.Parse(Read("cards.json"), Read("enemies.json"), setup.ToJsonString(), relicsJson: Read("relics.json"));
    }

    private static Run EnterShop(GameData data, int seed = 1, HeroClass heroClass = HeroClass.Warrior)
    {
        var run = new Run(data, heroClass, seed);
        run.Enter(0);
        run.Enter(0);
        return run;
    }

    [Theory]
    [InlineData(HeroClass.Warrior)]
    [InlineData(HeroClass.Mage)]
    public void The_stall_is_full_of_different_things_for_this_hero(HeroClass heroClass)
    {
        var data = Load();
        for (var seed = 0; seed < 200; seed++)
        {
            var run = EnterShop(data, seed, heroClass);
            var cards = run.CurrentShop!.OfType<CardItem>().ToList();
            var relics = run.CurrentShop!.OfType<RelicItem>().ToList();
            Assert.Equal((data.Setup.Shop.Cards, data.Setup.Shop.Relics), (cards.Count, relics.Count));
            Assert.Equal(cards.Count, cards.Select(item => item.Card.Id).Distinct().Count());
            Assert.Equal(relics.Count, relics.Select(item => item.Relic.Id).Distinct().Count());

            Assert.All(cards, item => Assert.NotEqual(RewardPools.None, item.Card.Pools & run.Hero.Pools));
            Assert.All(cards, item => Assert.Equal(data.Setup.Shop.CardPrices[item.Card.Rarity], item.Price));
            Assert.All(relics, item => Assert.Equal(data.Setup.Shop.RelicPrices[item.Relic.Rarity], item.Price));
            Assert.All(relics, item => Assert.True(item.Relic.Class is null || item.Relic.Class == heroClass));
            Assert.All(relics, item => Assert.DoesNotContain(item.Relic, run.Relics)); // Celle du coffre n'est pas revendue.
            Assert.All(relics, item => Assert.NotEqual(Rarity.Legendary, item.Relic.Rarity));
        }
    }

    [Fact]
    public void Buying_costs_gold_and_works_once()
    {
        var run = EnterShop(Load());
        var (gold, deck, relics) = (run.Gold, run.Deck.Count, run.Relics.Count);
        var card = run.CurrentShop!.OfType<CardItem>().First();
        var relic = run.CurrentShop!.OfType<RelicItem>().First();

        run.Buy(card);
        run.Buy(relic);
        Assert.Equal(gold - card.Price - relic.Price, run.Gold);
        Assert.Equal((deck + 1, card.Card), (run.Deck.Count, run.Deck[^1]));
        Assert.Equal((relics + 1, relic.Relic), (run.Relics.Count, run.Relics[^1]));

        Assert.False(run.CanBuy(card));
        Assert.Throws<InvalidOperationException>(() => run.Buy(card));
        Assert.Equal(deck + 1, run.Deck.Count);
    }

    [Fact]
    public void The_exact_price_is_enough_but_one_coin_less_is_not()
    {
        var price = EnterShop(Load()).CurrentShop![0].Price; // Même graine, donc même étal.
        Assert.True(EnterShop(Load(price)) is var rich && rich.CanBuy(rich.CurrentShop![0]));
        rich.Buy(rich.CurrentShop![0]);
        Assert.Equal(0, rich.Gold);

        var poor = EnterShop(Load(price - 1));
        Assert.False(poor.CanBuy(poor.CurrentShop![0]));
        Assert.Throws<InvalidOperationException>(() => poor.Buy(poor.CurrentShop![0]));
        Assert.Equal(price - 1, poor.Gold);
    }

    [Fact]
    public void The_shop_never_blocks_the_way_and_closes_behind_the_hero()
    {
        var run = EnterShop(Load());
        var item = run.CurrentShop![0];
        Assert.Equal([0], run.AvailableRooms);
        run.Enter(0);
        Assert.Null(run.CurrentShop);
        Assert.False(run.CanBuy(item)); // Assez d'or, mais on est déjà parti.
    }

    [Theory]
    [InlineData("cards", "0", "« cards »")]
    [InlineData("relics", "3", "« relics »")]
    [InlineData("cardPrices", """{ "common": 45, "rare": 70, "epic": 120 }""", "Legendary")]
    [InlineData("relicPrices", """{ "common": 90, "rare": 140, "epic": 0 }""", "Epic")]
    public void Broken_shops_are_reported(string field, string value, string expectedInMessage)
    {
        var error = Assert.Throws<InvalidDataException>(() => Load(change: setup => setup["shop"]![field] = JsonNode.Parse(value)));
        Assert.Contains(expectedInMessage, error.Message);
    }

    [Fact]
    public void A_merchant_cannot_sell_legendary_relics()
    {
        var error = Assert.Throws<InvalidDataException>(() => Load(change: setup => setup["relicOdds"]!["merchant"]!["legendary"] = 1));
        Assert.Contains("boss", error.Message);
    }
    
    [Fact]
    public void An_event_can_ask_for_gold()
    {
        const string events = """
                              [ { "id": "a", "title": "", "icon": "", "text": "", "choices": [
                                  { "text": "", "result": "", "effects": [ { "type": "gold", "amount": 50 } ] },
                                  { "text": "", "result": "", "effects": [ { "type": "gold", "amount": -40 } ] } ] } ]
                              """;
        const string map = """[ [ { "type": "event", "next": [0] } ], [ { "type": "event", "next": [0] } ], [ { "type": "boss", "enemies": ["ash_king"] } ] ]""";
        GameData Parse(string json)
        {
            var setup = JsonNode.Parse(Read("setup.json"))!;
            setup["map"] = JsonNode.Parse(map);
            return GameData.Parse(Read("cards.json"), Read("enemies.json"), setup.ToJsonString(), json);
        }

        var run = new Run(Parse(events), HeroClass.Warrior, seed: 1);
        run.Enter(0);
        Assert.False(run.CanChoose(run.CurrentEvent!.Choices[1])); // Pas un sou.
        run.Choose(run.CurrentEvent.Choices[0]);
        run.Enter(0);
        run.Choose(run.CurrentEvent!.Choices[1]);
        Assert.Equal(10, run.Gold);

        // Deux choix payants : un héros sans or serait bloqué.
        var error = Assert.Throws<InvalidDataException>(() => Parse(events.Replace("50", "-50")));
        Assert.Contains("sans prix", error.Message);
    }
}
