using Deckbuilder.Core;
using Xunit;

namespace Deckbuilder.Tests;

public class CombatTests
{
    // ---- Fabriques : un combat minuscule et sans hasard pour chaque test ----

    private static readonly HeroData Hero =
        new() { Name = "Héros", MaxHp = 50, Energy = 3, CardsPerTurn = 5, Icon = "", Class = HeroClass.Warrior, Description = ""};

    private static CardData CardOf(int cost, params Effect[] effects) =>
        new() { Id = "test", Name = "Test", Cost = cost, Type = CardType.Skill, Icon = "", Effects = effects, Rarity =  Rarity.Common };

    private static EnemyData Dummy(int hp = 100, params Effect[] move) => new()
    {
        Id = "dummy", Name = "Mannequin", MaxHp = hp, Icon = "",
        Moves = [new EnemyMove { Name = "Action", Effects = move.Length > 0 ? move : [new BlockEffect(0)] }],
    };

    private static Combat Begin(CardData card, int copies = 5, params EnemyData[] enemies)
    {
        var combat = new Combat(Hero, Enumerable.Repeat(card, copies), enemies.Length > 0 ? enemies : [Dummy()], seed: 1);
        combat.Start();
        return combat;
    }

    private static void Play(Combat combat, Creature? target = null) =>
        Assert.Equal(PlayCheck.Ok, combat.PlayCard(combat.Hand[0], target));

    // ---- Cartes et énergie ----

    [Fact]
    public void Playing_a_card_costs_energy_and_discards_it()
    {
        var combat = Begin(CardOf(2, new BlockEffect(5)));
        Play(combat);
        Assert.Equal(1, combat.Energy);
        Assert.Equal(4, combat.Hand.Count);
        Assert.Single(combat.DiscardPile);
        Assert.Equal(5, combat.Player.Block);
    }

    [Fact]
    public void A_card_too_expensive_is_refused_and_changes_nothing()
    {
        var combat = Begin(CardOf(4, new BlockEffect(5)));
        Assert.Equal(PlayCheck.NotEnoughEnergy, combat.PlayCard(combat.Hand[0]));
        Assert.Equal(5, combat.Hand.Count);
        Assert.Equal(0, combat.Player.Block);
    }

    [Fact]
    public void A_targeted_card_needs_a_living_enemy()
    {
        var combat = Begin(CardOf(0, new DamageEffect(10)), 5, Dummy(10), Dummy(10));
        Assert.Equal(PlayCheck.TargetRequired, combat.PlayCard(combat.Hand[0]));
        Assert.Equal(PlayCheck.TargetRequired, combat.PlayCard(combat.Hand[0], combat.Player));
        Play(combat, combat.Enemies[0]);
        Assert.Equal(PlayCheck.TargetRequired, combat.PlayCard(combat.Hand[0], combat.Enemies[0]));
    }

    [Fact]
    public void Exhausted_cards_and_powers_leave_the_deck()
    {
        var exhaust = Begin(CardOf(0, new BlockEffect(1)) with { Exhaust = true });
        Play(exhaust);
        Assert.Single(exhaust.ExhaustPile);
        Assert.Empty(exhaust.DiscardPile);

        var power = Begin(CardOf(0, new BlockEffect(1)) with { Type = CardType.Power });
        Play(power);
        Assert.Single(power.ExhaustPile);
    }

    [Fact]
    public void Drawing_reshuffles_the_discard_pile_when_the_deck_is_empty()
    {
        var combat = Begin(CardOf(0, new BlockEffect(1)), copies: 7);
        combat.EndTurn(); // 2 cartes en pioche, 5 en défausse : il faut remélanger.
        Assert.Equal(5, combat.Hand.Count);
        Assert.Equal(2, combat.DrawPile.Count);
        Assert.Empty(combat.DiscardPile);
    }

    [Fact]
    public void Hand_is_limited_to_ten_cards()
    {
        var combat = Begin(CardOf(0, new DrawEffect(20)), copies: 30);
        Play(combat);
        Assert.Equal(Combat.MaxHandSize, combat.Hand.Count);
    }

    // ---- Dégâts et états ----

    [Fact]
    public void Block_absorbs_damage_first()
    {
        var combat = Begin(CardOf(1, new BlockEffect(5)), 5, Dummy(100, new DamageEffect(8)));
        Play(combat);
        combat.EndTurn();
        Assert.Equal(47, combat.Player.Hp);
        Assert.Equal(0, combat.Player.Block);
    }

    [Fact]
    public void Block_disappears_at_the_start_of_the_next_turn()
    {
        var combat = Begin(CardOf(1, new BlockEffect(5)));
        Play(combat);
        combat.EndTurn();
        Assert.Equal(0, combat.Player.Block);
    }

    [Fact]
    public void Strength_applies_to_every_hit()
    {
        var combat = Begin(CardOf(0, new StatusEffect(Status.Strength, 2, Scope.Self), new DamageEffect(4, Times: 2)));
        Play(combat, combat.Enemies[0]);
        Assert.Equal(100 - 2 * (4 + 2), combat.Enemies[0].Hp);
    }

    [Theory]
    [InlineData(Status.Vulnerable, false, 9)] // 6 × 1,5
    [InlineData(Status.Weak, true, 4)]        // 6 × 0,75, arrondi en dessous
    public void Vulnerable_and_weak_change_damage(Status status, bool onSelf, int expected)
    {
        var scope = onSelf ? Scope.Self : Scope.Target;
        var combat = Begin(CardOf(0, new StatusEffect(status, 1, scope), new DamageEffect(6)));
        Play(combat, combat.Enemies[0]);
        Assert.Equal(100 - expected, combat.Enemies[0].Hp);
    }

    [Fact]
    public void Status_applied_by_an_enemy_lasts_through_the_next_player_turn()
    {
        var combat = Begin(CardOf(0, new BlockEffect(0)), 5, Dummy(100, new StatusEffect(Status.Weak, 1)));
        combat.EndTurn();
        Assert.Equal(1, combat.Player.Get(Status.Weak));
    }

    [Fact]
    public void Status_applied_by_the_player_wears_off_each_turn()
    {
        var combat = Begin(CardOf(0, new StatusEffect(Status.Vulnerable, 2)));
        Play(combat, combat.Enemies[0]);
        combat.EndTurn();
        Assert.Equal(1, combat.Enemies[0].Get(Status.Vulnerable));
        combat.EndTurn();
        Assert.Equal(0, combat.Enemies[0].Get(Status.Vulnerable));
    }

    [Fact]
    public void Burn_ignores_block_then_decreases()
    {
        var combat = Begin(CardOf(0, new StatusEffect(Status.Burn, 5)), 5, Dummy(100, new BlockEffect(50)));
        combat.EndTurn();
        Play(combat, combat.Enemies[0]);
        combat.EndTurn();
        Assert.Equal(95, combat.Enemies[0].Hp);
        Assert.Equal(4, combat.Enemies[0].Get(Status.Burn));
    }

    [Fact]
    public void Area_effects_hit_every_living_enemy()
    {
        var combat = Begin(CardOf(0, new DamageEffect(4, Scope: Scope.AllOpponents)), 5, Dummy(4), Dummy(10), Dummy(10));
        Play(combat);
        Assert.Equal([0, 6, 6], combat.Enemies.Select(e => e.Hp));
        Play(combat);
        Assert.Equal([0, 2, 2], combat.Enemies.Select(e => e.Hp));
    }

    // ---- Fin du combat ----

    [Fact]
    public void Killing_the_last_enemy_wins_and_stops_the_remaining_effects()
    {
        var combat = Begin(CardOf(0, new DamageEffect(10), new BlockEffect(5)), 5, Dummy(10));
        Play(combat, combat.Enemies[0]);
        Assert.Equal(CombatOutcome.Victory, combat.Outcome);
        Assert.Equal(0, combat.Player.Block);
        Assert.Equal(PlayCheck.CombatOver, combat.PlayCard(combat.Hand[0], combat.Enemies[0]));
    }

    [Fact]
    public void Burn_can_win_the_combat_before_the_enemy_acts()
    {
        var combat = Begin(CardOf(0, new StatusEffect(Status.Burn, 5)), 5, Dummy(5, new DamageEffect(99)));
        Play(combat, combat.Enemies[0]);
        combat.EndTurn();
        Assert.Equal(CombatOutcome.Victory, combat.Outcome);
        Assert.Equal(50, combat.Player.Hp);
    }

    [Fact]
    public void Dying_loses_and_reports_the_end_only_once()
    {
        var combat = new Combat(Hero, [CardOf(0, new BlockEffect(1))],
            [Dummy(10, new DamageEffect(30, Times: 5)), Dummy(10, new DamageEffect(99))], seed: 1);
        var ends = 0;
        combat.Happened += e => { if (e is CombatEnded) ends++; };
        combat.Start();
        combat.EndTurn();
        Assert.Equal(CombatOutcome.Defeat, combat.Outcome);
        Assert.Equal(1, ends);
    }

    [Fact]
    public void Thorns_kill_the_attacker_in_the_middle_of_its_attack()
    {
        var combat = Begin(CardOf(0, new StatusEffect(Status.Thorn, 3, Scope.Self)), 5, Dummy(3, new DamageEffect(5, Times: 3)));
        Play(combat);
        combat.EndTurn();
        Assert.Equal(45, combat.Player.Hp);
        Assert.Equal(CombatOutcome.Victory, combat.Outcome);
    }
    
    [Fact]
    public void A_dead_attacker_stops_even_if_an_ally_survives()
    {
        var combat = Begin(CardOf(0, new StatusEffect(Status.Thorn, 3, Scope.Self)), 5,
            Dummy(3, new DamageEffect(5, Times: 3), new StatusEffect(Status.Weak, 1)), Dummy());
        Play(combat);
        combat.EndTurn();
        Assert.Equal(45, combat.Player.Hp);
        Assert.Equal(0, combat.Player.Get(Status.Weak));
        Assert.Equal(CombatOutcome.Ongoing, combat.Outcome);
    }
}
