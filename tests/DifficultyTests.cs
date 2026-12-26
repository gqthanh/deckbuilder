using System.Text.Json.Nodes;
using Deckbuilder.Core;
using Xunit;

namespace Deckbuilder.Tests;

/// <summary>Les difficultés : ce qu'elles changent aux ennemis, et ce qu'elles rapportent.</summary>
public class DifficultyTests
{
    private static readonly DifficultyData Hard = new()
    {
        Id = "hard", Name = "Dure", Level = 5, EnemyHpPercent = 50, ExperiencePercent = 50,
        EnemyStartEffects = [new StatusEffect(Status.Strength, 2, Scope.Self), new BlockEffect(4)],
    };

    private static string Read(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", file));

    /// <summary>Deux loups, puis le boss. Sans <paramref name="difficulties"/>, celles du vrai setup.json.</summary>
    private static GameData Load(string? difficulties = null)
    {
        var setup = JsonNode.Parse(Read("setup.json"))!;
        if (difficulties is not null) setup["difficulties"] = JsonNode.Parse(difficulties);
        setup["map"] = JsonNode.Parse("""
            [ [ { "type": "combat", "enemies": ["ash_wolf", "ash_wolf"], "next": [0] } ],
              [ { "type": "boss", "enemies": ["ash_king"] } ] ]
            """);
        return GameData.Parse(Read("cards.json"), Read("enemies.json"), setup.ToJsonString());
    }

    private static Combat FirstCombat(GameData data, DifficultyData? difficulty)
    {
        var run = new Run(data, data.HeroOf(HeroClass.Warrior), seed: 1, difficulty);
        run.Enter(0);
        var combat = run.StartCombat();
        combat.Start();
        return combat;
    }

    // ---- Les ennemis ----

    [Fact]
    public void Every_enemy_gets_the_bonuses()
    {
        var data = Load();
        Assert.All(FirstCombat(data, Hard).Enemies, enemy =>
        {
            Assert.Equal(data.Enemies["ash_wolf"].MaxHp * 150 / 100, enemy.MaxHp);
            Assert.Equal(enemy.MaxHp, enemy.Hp);
            Assert.Equal(2, enemy.Get(Status.Strength));
            Assert.Equal(4, enemy.Block);
        });
    }

    [Fact]
    public void The_next_run_finds_the_enemies_unchanged()
    {
        var data = Load();
        FirstCombat(data, Hard);
        Assert.All(FirstCombat(data, difficulty: null).Enemies, enemy =>
        {
            Assert.Equal(data.Enemies["ash_wolf"].MaxHp, enemy.MaxHp);
            Assert.Equal(0, enemy.Get(Status.Strength));
        });
    }

    [Fact]
    public void An_enemy_keeps_its_own_start_effects()
    {
        var wolf = Load().Enemies["ash_wolf"] with { StartEffects = [new BlockEffect(3)] };
        Assert.Equal(3, Hard.Harden(wolf).StartEffects.Count);
    }

    // ---- L'expérience ----

    [Fact]
    public void A_harder_run_gives_more_experience()
    {
        int Lose(DifficultyData? difficulty, int heroPercent = 0)
        {
            var data = Load();
            var run = new Run(data, data.HeroOf(HeroClass.Warrior) with { ExperiencePercent = heroPercent }, seed: 1, difficulty);
            run.Enter(0);
            var combat = run.StartCombat();
            combat.Start();
            while (combat.Outcome == CombatOutcome.Ongoing) combat.EndTurn();
            return run.Experience;
        }

        var normal = Lose(difficulty: null);
        Assert.Equal(normal * 150 / 100, Lose(Hard));
        Assert.Equal(normal * 170 / 100, Lose(Hard, heroPercent: 20)); // Les bonus s'additionnent.
    }

    // ---- Le choix ----

    [Fact]
    public void A_difficulty_waits_for_its_level()
    {
        Assert.False(Hard.IsOpenTo(new LevelState(4, 0, 10)));
        Assert.True(Hard.IsOpenTo(new LevelState(5, 0, 10)));
    }

    [Fact]
    public void Each_difficulty_is_harder_and_pays_more()
    {
        var difficulties = Load().Setup.Difficulties;
        foreach (var (easier, harder) in difficulties.Zip(difficulties.Skip(1)))
        {
            Assert.True(harder.Level > easier.Level);
            Assert.True(harder.EnemyHpPercent > easier.EnemyHpPercent);
            Assert.True(harder.ExperiencePercent > easier.ExperiencePercent);
        }
    }

    [Fact]
    public void The_text_follows_the_numbers()
    {
        var text = Hard.Describe(FirstCombat(Load(), Hard).Enemies[0]);
        Assert.Contains("+50 %", text);
        Assert.Contains("2 Force", text);
    }

    // ---- Les fautes dans setup.json ----

    [Theory]
    [InlineData("""[ { "id": "a", "name": "A", "level": 2 } ]""", "niveau 1")]
    [InlineData("""[ { "id": "a", "name": "A" }, { "id": "b", "name": "B", "level": 99 } ]""", "level")]
    [InlineData("""[ { "id": "a", "name": "A", "enemyHpPercent": -100 } ]""", "enemyHpPercent")]
    [InlineData("""[ { "id": "a", "name": "A", "experiencePercent": -100 } ]""", "experiencePercent")]
    [InlineData("""[ { "id": "a", "name": "A" }, { "id": "a", "name": "B" } ]""", "deux fois")]
    public void Broken_difficulties_are_reported(string difficulties, string expectedInMessage)
    {
        var error = Assert.Throws<InvalidDataException>(() => Load(difficulties));
        Assert.Contains(expectedInMessage, error.Message);
    }
}
