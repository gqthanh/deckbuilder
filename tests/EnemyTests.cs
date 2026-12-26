using Deckbuilder.Core;
using Xunit;

namespace Deckbuilder.Tests;

/// <summary>Ce que les nouveaux ennemis apportent aux règles : agir sur leur camp, soigner, geler le héros.</summary>
public class EnemyTests
{
    private static readonly HeroData Hero = new()
    {
        Name = "Héros", Class = HeroClass.Warrior, Description = "", MaxHp = 50, Energy = 3, CardsPerTurn = 5, Icon = "",
    };

    private static CardData Card(params Effect[] effects) => new()
    {
        Id = "test", Name = "Test", Cost = 1, Type = CardType.Attack, Icon = "", Effects = effects,
    };

    private static EnemyData Foe(int hp, params Effect[][] moves) => new()
    {
        Id = "foe", Name = "Ennemi", MaxHp = hp, Icon = "",
        Moves = moves.Select(effects => new EnemyMove { Name = "Action", Effects = effects }).ToList(),
    };

    private static Combat Fight(CardData card, params EnemyData[] enemies)
    {
        var combat = new Combat(Hero, Enumerable.Repeat(card, 10), enemies, seed: 1);
        combat.Start();
        return combat;
    }

    [Fact]
    public void An_enemy_can_strengthen_its_whole_side()
    {
        var combat = Fight(Card(new BlockEffect(1)),
            Foe(20, [new StatusEffect(Status.Strength, 1, Scope.AllAllies)]),
            Foe(20, [new BlockEffect(1)]));
        combat.EndTurn();
        Assert.All(combat.Enemies, enemy => Assert.Equal(1, enemy.Get(Status.Strength)));
        Assert.Equal(0, combat.Player.Get(Status.Strength));
    }

    [Fact]
    public void Healing_stops_at_max_hp_and_skips_the_dead()
    {
        var healer = Foe(20, [new HealEffect(6, Scope.AllAllies)]);
        var combat = Fight(Card(new DamageEffect(10)), Foe(10, [new BlockEffect(0)]), Foe(30, [new BlockEffect(0)]), healer);
        combat.PlayCard(combat.Hand[0], combat.Enemies[0]);
        combat.PlayCard(combat.Hand[0], combat.Enemies[1]);

        var healed = new List<Healed>();
        combat.Happened += e => { if (e is Healed heal) healed.Add(heal); };
        combat.EndTurn();

        Assert.False(combat.Enemies[0].IsAlive);
        Assert.Equal(26, combat.Enemies[1].Hp);
        Assert.Equal(20, combat.Enemies[2].Hp);
        Assert.Equal(6, Assert.Single(healed).Amount); // Ni le mort, ni celui qui a déjà tous ses PV.
    }

    [Fact]
    public void Frost_on_the_hero_weakens_only_the_next_attack()
    {
        var combat = Fight(Card(new DamageEffect(6)), Foe(50, [new StatusEffect(Status.Frost, 2)]));
        combat.EndTurn();
        combat.PlayCard(combat.Hand[0], combat.Enemies[0]);
        Assert.Equal(46, combat.Enemies[0].Hp);
        combat.PlayCard(combat.Hand[0], combat.Enemies[0]);
        Assert.Equal(40, combat.Enemies[0].Hp);
    }
}
