using Deckbuilder.Core;
using Xunit;

namespace Deckbuilder.Tests;

public class RunTests
{
    private static GameData Load(int? rewardCards = null)
    {
        string Read(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", file));
        var setup = System.Text.Json.Nodes.JsonNode.Parse(Read("setup.json"))!;
        if (rewardCards is not null) setup["rewardCards"] = rewardCards;
        return GameData.Parse(Read("cards.json"), Read("enemies.json"), setup.ToJsonString());
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(5, 5)]
    [InlineData(999, 13)] // Pas plus de cartes que le jeu n'en contient.
    public void Rewards_are_all_different(int asked, int expected)
    {
        var data = Load(asked);
        if (asked == 999) expected = data.Cards.Count;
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
}
