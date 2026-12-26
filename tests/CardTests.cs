using Deckbuilder.Core;
using Xunit;

namespace Deckbuilder.Tests;

public class CardTests
{
    private static string Read(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", file));

    private static readonly GameData Data = GameData.Parse(Read("cards.json"), Read("enemies.json"), Read("setup.json"));

    /// <summary>Le guerrier, avec une main faite de ces cartes, contre un loup.</summary>
    private static Combat Fight(int heroHp, params string[] cards)
    {
        var combat = Data.CreateCombat(Data.HeroOf(HeroClass.Warrior), cards.Select(id => Data.Cards[id]), ["ash_wolf"], seed: 1, heroHp);
        combat.Start();
        return combat;
    }

    private static void Play(Combat combat, string id) =>
        Assert.Equal(PlayCheck.Ok, combat.PlayCard(combat.Hand.First(card => card.Data.Id == id), combat.Enemies[0]));

    [Fact]
    public void Shield_bash_hits_as_hard_as_the_block()
    {
        var combat = Fight(50, "bulwark", "shield_bash");
        Play(combat, "bulwark");
        Play(combat, "shield_bash");
        Assert.Equal(combat.Enemies[0].MaxHp - 17, combat.Enemies[0].Hp);
        Assert.Equal(17, combat.Player.Block); // 13 + 4, et l'armure reste en place.
    }

    [Fact]
    public void Balm_heals_the_hero_once()
    {
        var combat = Fight(50, "balm");
        Play(combat, "balm");
        Assert.Equal(56, combat.Player.Hp);
        Assert.Single(combat.ExhaustPile);
    }

    /// <summary>Sinon, il suffirait de faire durer un combat facile pour repartir avec tous ses PV.</summary>
    [Fact]
    public void Healing_cards_leave_the_combat() =>
        Assert.All(Data.Cards.Values.Where(card => card.Effects.OfType<HealEffect>().Any()), card => Assert.True(card.LeavesCombat, card.Id));
}
