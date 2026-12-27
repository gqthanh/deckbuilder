using Deckbuilder.Core;
using Xunit;

namespace Deckbuilder.Tests;

/// <summary>Les reliques pendant un combat : quand elles agissent, et ce qu'elles racontent à l'écran.</summary>
public class RelicTests
{
    private static string Read(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", file));

    private static GameData Load(string? relics = null) =>
        GameData.Parse(Read("cards.json"), Read("enemies.json"), Read("setup.json"), relicsJson: relics ?? Read("relics.json"));

    private static RelicData Relic(RelicTrigger trigger, int every, params Effect[] effects) => new()
    {
        Id = $"{trigger}{every}", Name = "Relique", Icon = "", Rarity = Rarity.Common, Trigger = trigger, Every = every, Effects = effects,
    };

    private static readonly CardData Hit = Card(CardType.Attack, new DamageEffect(5));
    private static readonly CardData Wait = Card(CardType.Skill, new BlockEffect(1));

    private static CardData Card(CardType type, params Effect[] effects) =>
        new() { Id = type.ToString(), Name = "Carte", Cost = 0, Type = type, Icon = "", Effects = effects };

    /// <summary>Un héros à 50 PV, blessé à 30, et des ennemis qui ne font rien.</summary>
    private static Combat Fight(CardData card, int[] enemyHp, params RelicData[] relics)
    {
        var hero = new HeroData { Name = "Héros", Class = HeroClass.Warrior, MaxHp = 50, Energy = 3, CardsPerTurn = 5, Icon = "", Description = "" };
        var enemies = enemyHp.Select(hp => new EnemyData
        {
            Id = "dummy", Name = "Mannequin", MaxHp = hp, Icon = "", Moves = [new EnemyMove { Name = "Rien", Effects = [new BlockEffect(0)] }],
        });
        var combat = new Combat(hero, Enumerable.Repeat(card, 9), enemies, seed: 1, heroHp: 30, relics);
        combat.Start();
        return combat;
    }

    private static void Play(Combat combat, int enemy = 0) =>
        Assert.Equal(PlayCheck.Ok, combat.PlayCard(combat.Hand[0], combat.Enemies[enemy]));

    [Fact]
    public void A_start_relic_acts_once()
    {
        var combat = Fight(Wait, [20], Relic(RelicTrigger.CombatStart, 1, new StatusEffect(Status.Strength, 1, Scope.Self)));
        combat.EndTurn();
        Assert.Equal(1, combat.Player.Get(Status.Strength));
    }

    [Fact]
    public void A_turn_relic_acts_after_the_energy_is_refilled()
    {
        var combat = Fight(Wait, [20], Relic(RelicTrigger.TurnStart, 2, new EnergyEffect(1)));
        var energy = new List<int>();
        for (var turn = 1; turn <= 4; turn++)
        {
            energy.Add(combat.Energy);
            combat.EndTurn();
        }
        Assert.Equal([3, 4, 3, 4], energy);
    }

    [Fact]
    public void Attacks_and_skills_are_counted_apart()
    {
        var relics = new[] { Relic(RelicTrigger.AttackPlayed, 3, new BlockEffect(5)), Relic(RelicTrigger.SkillPlayed, 1, new BlockEffect(100)) };
        var combat = Fight(Hit, [99], relics);
        Play(combat);
        Play(combat);
        Assert.Equal((0, 2), (combat.Player.Block, combat.Relics[0].Count));
        combat.EndTurn(); // Le compte continue d'un tour à l'autre.
        Play(combat);
        Assert.Equal((5, 0), (combat.Player.Block, combat.Relics[0].Count));
    }

    [Fact]
    public void A_victory_relic_acts_before_the_combat_ends()
    {
        var combat = Fight(Hit, [5, 5], Relic(RelicTrigger.Victory, 1, new HealEffect(6)));
        Play(combat, 0);
        Assert.Equal(30, combat.Player.Hp);
        Play(combat, 1);
        Assert.Equal(CombatOutcome.Victory, combat.Outcome);
        Assert.Equal(36, combat.Player.Hp);
    }

    [Fact]
    public void A_chain_of_deaths_ends_the_combat_only_once()
    {
        // Chaque mort frappe tous les autres : la première entraîne toute la rangée.
        var combat = Fight(Hit, [5, 5, 5], Relic(RelicTrigger.EnemyDied, 1, new DamageEffect(5, Scope: Scope.AllOpponents)));
        var events = new List<CombatEvent>();
        combat.Happened += events.Add;
        Play(combat);
        Assert.Equal(3, events.OfType<CreatureDied>().Count());
        Assert.Single(events.OfType<CombatEnded>());
    }

    [Fact]
    public void The_screen_is_told_the_count_of_each_moment()
    {
        var combat = Fight(Hit, [99], Relic(RelicTrigger.AttackPlayed, 2, new BlockEffect(1)));
        var events = new List<CombatEvent>();
        combat.Happened += events.Add;
        for (var i = 0; i < 3; i++) Play(combat);
        Assert.Equal([(1, false), (0, true), (1, false)], events.OfType<RelicTicked>().Select(e => (e.Count, e.Acted)));
    }

    // ---- Les vraies reliques ----

    [Fact]
    public void Real_relics_describe_themselves()
    {
        var hero = new Player(Load().Setup.Heroes[0]);
        Assert.All(Load().Relics.Values, relic => Assert.NotEqual("", relic.Describe(hero)));
    }

    [Fact]
    public void Healing_relics_cannot_be_farmed()
    {
        // Un moment qui se répète à volonté rendrait tous les PV dans un combat facile.
        foreach (var relic in Load().Relics.Values.Where(relic => relic.Effects.OfType<HealEffect>().Any()))
            Assert.Contains(relic.Trigger, new[] { RelicTrigger.CombatStart, RelicTrigger.EnemyDied, RelicTrigger.Victory });
    }

    [Theory]
    [InlineData("\"trigger\": \"combatStart\", ", "", "« trigger »")]
    [InlineData("\"maxHp\": 5", "\"maxHp\": 0", "n'apporte rien")]
    [InlineData("\"every\": 3", "\"every\": 0", "« every »")]
    [InlineData("\"scope\": \"allOpponents\"", "\"scope\": \"target\"", "cible")]
    public void Broken_relics_are_reported(string from, string to, string expectedInMessage)
    {
        var error = Assert.Throws<InvalidDataException>(() => Load(Read("relics.json").Replace(from, to)));
        Assert.Contains(expectedInMessage, error.Message);
    }
}
