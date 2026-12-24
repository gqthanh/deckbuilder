using Deckbuilder.Core;
using Xunit;
using Xunit.Abstractions;

namespace Deckbuilder.Tests;

public class RunTests
{
    private readonly ITestOutputHelper _output;
    
    public RunTests(ITestOutputHelper output) => this._output = output;
    
    private static GameData Load(int? rewardCards = null)
    {
        string Read(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", file));
        var setup = System.Text.Json.Nodes.JsonNode.Parse(Read("setup.json"))!;
        if (rewardCards is not null) setup["rewardCards"] = rewardCards;
        return GameData.Parse(Read("cards.json"), Read("enemies.json"), setup.ToJsonString());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(999)] // Pas plus de cartes que les pools n'en contiennent.
    public void Rewards_are_all_different(int asked)
    {
        var data = Load(asked);
        var expected = Math.Min(asked, data.Cards.Values.Count(c => (c.Pools & data.Setup.Hero.Pools) != 0));
        var rewards = new Run(data, seed: 1).DrawRewards();
        Assert.Equal(expected, rewards.Count);
        Assert.Equal(expected, rewards.Select(c => c.Id).Distinct().Count());
    }

    [Fact]
    public void Three_rewards_by_default() => Assert.Equal(3, new Run(Load(), seed: 1).DrawRewards().Count);

    [Fact]
    public void Zero_rewards_is_reported()
    {
        var error = Assert.Throws<InvalidDataException>(() => Load(0));
        Assert.Contains("rewardCards", error.Message);
    }

    [Fact]
    public void The_chosen_card_is_in_every_following_combat()
    {
        var data = Load();
        var run = new Run(data, seed: 1);
        var size = run.NextCombat().DrawPile.Count;
        var chosen = run.DrawRewards()[0];
        var copies = run.Deck.Count(c => c == chosen);
        run.AddCard(chosen);

        foreach (var combat in new[] { run.NextCombat(), run.NextCombat() })
        {
            Assert.Equal(size + 1, combat.DrawPile.Count);
            Assert.Equal(copies + 1, combat.DrawPile.Count(c => c.Data == chosen));
        }
        Assert.Equal(size, new Run(data, seed: 1).Deck.Count); // Une nouvelle partie repart du deck de base.
    }

    [Fact]
    public void Rarer_cards_come_out_less_often()
    {
        var run = new Run(Load(1), seed: 1);
        var draws = Enumerable.Range(0, 5000).Select(_ => run.DrawRewards()[0].Rarity).ToList();
        int Count(Rarity rarity) => draws.Count(r => r == rarity);

        Assert.True(Count(Rarity.Common) > Count(Rarity.Rare));
        Assert.True(Count(Rarity.Rare) > Count(Rarity.Epic));
        Assert.True(Count(Rarity.Epic) > Count(Rarity.Legendary));
        Assert.True(Count(Rarity.Legendary) > 0);
    }

    [Fact]
    public void No_cards_in_the_rewards_pools_if_none()
    {
        var data = Load(1);
        var run = new Run(data, seed: 1);
        var listNone = data.Cards.Values.Select(card => card.Pools == RewardPools.None).ToList();
        var draws = Enumerable.Range(0, 5000).Select(_ => run.DrawRewards()[0].Pools).ToList();
        int Count(RewardPools pool) => draws.Count(d => d == pool);
        Assert.True(Count(RewardPools.None) == 0);
        Assert.True(Count(RewardPools.Common) > 0);
        Assert.DoesNotContain(draws, pool => pool == RewardPools.None);
    }

    [Theory]
    [InlineData("warrior", true)]
    [InlineData("mage", false)]
    public void A_class_card_is_only_offered_to_its_class(string heroClass, bool offered)
    {
        string Read(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", file));
        var cards = System.Text.Json.Nodes.JsonNode.Parse(Read("cards.json"))!;
        var setup = System.Text.Json.Nodes.JsonNode.Parse(Read("setup.json"))!;
        cards[2]!["pools"] = "warrior";
        setup["hero"]!["class"] = heroClass;
        setup["rewardCards"] = 999; // Toutes les cartes possibles d'un coup.

        var data = GameData.Parse(cards.ToJsonString(), Read("enemies.json"), setup.ToJsonString());
        var id = (string)cards[2]!["id"]!;
        _output.WriteLine(id);
        Assert.Equal(offered, new Run(data, seed: 1).DrawRewards().Any(c => c.Id == id));
    }

    public static TheoryData<HeroClass> Classes => [.. Enum.GetValues<HeroClass>()];

    [Theory]
    [MemberData(nameof(Classes))]
    public void Every_class_has_its_own_pool(HeroClass heroClass)
    {
        var pools = (Load().Setup.Hero with { Class = heroClass }).Pools;
        Assert.True(pools.HasFlag(RewardPools.Common));
        Assert.NotEqual(RewardPools.Common, pools);
    }

    [Fact]
    public void Empty_pools_are_reported()
    {
        string Read(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", file));
        var cards = System.Text.Json.Nodes.JsonNode.Parse(Read("cards.json"))!;
        foreach (var card in cards.AsArray()) card!["pools"] = "none";
        var error = Assert.Throws<InvalidDataException>(() =>
            GameData.Parse(cards.ToJsonString(), Read("enemies.json"), Read("setup.json")));
        Assert.Contains("pools", error.Message);
    }
}