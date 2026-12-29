using System.Text.Json.Nodes;
using Deckbuilder.Core;
using Xunit;

namespace Deckbuilder.Tests;

/// <summary>L'expérience d'une partie, les niveaux, et la reprise d'une ancienne sauvegarde.</summary>
public class LevelTests
{
    // Niveau 2 à 10, niveau 3 à 10 + 15 = 25, niveau 4 (le dernier) à 25 + 20 = 45.
    private static readonly LevelCurve Curve = new() { Max = 4, First = 10, Growth = 5 };

    private static string Read(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", file));

    /// <summary>Un repos, puis un boss à 1 PV.</summary>
    private static GameData Load(string experience = """{ "perRun": 20, "perFloor": 10, "victory": 60 }""", string levels = "{}")
    {
        var setup = JsonNode.Parse(Read("setup.json"))!;
        setup["experience"] = JsonNode.Parse(experience);
        setup["levels"] = JsonNode.Parse(levels);
        setup["map"] = JsonNode.Parse("""[ [ { "type": "rest", "next": [0] } ], [ { "type": "boss", "enemies": ["ash_king"] } ] ]""");
        foreach (var hero in setup["heroes"]!.AsArray()) hero!.AsObject().Remove("passive"); // Les Épines du Berserker tueraient le boss.
        var enemies = JsonNode.Parse(Read("enemies.json"))!;
        foreach (var enemy in enemies.AsArray()) enemy!["maxHp"] = 1;
        return GameData.Parse(Read("cards.json"), enemies.ToJsonString(), setup.ToJsonString());
    }

    private static Run Finish(bool victory, HeroData? hero = null)
    {
        var data = Load();
        var run = new Run(data, hero ?? data.HeroOf(HeroClass.Warrior), seed: 1);
        run.Enter(0);
        run.Enter(0);
        var combat = run.StartCombat();
        combat.Start();
        while (combat.Outcome == CombatOutcome.Ongoing)
        {
            var card = victory ? combat.Hand.FirstOrDefault(c => combat.CanPlay(c, combat.Enemies[0]) == PlayCheck.Ok) : null;
            if (card is null) combat.EndTurn();
            else combat.PlayCard(card, combat.Enemies[0]);
        }
        return run;
    }

    // ---- L'expérience d'une partie ----

    [Fact]
    public void A_won_run_gives_more_than_a_lost_one()
    {
        Assert.Equal(20 + 2 * 10 + 60, Finish(victory: true).Experience);
        Assert.Equal(20 + 1 * 10, Finish(victory: false).Experience); // L'étage du boss n'est pas franchi.
    }

    [Fact]
    public void Nothing_is_earned_before_the_end()
    {
        var run = new Run(Load(), HeroClass.Warrior, seed: 1);
        Assert.Equal(0, run.Experience);
        run.Enter(0);
        Assert.Equal(0, run.Experience);
    }

    // ---- Les niveaux ----

    [Theory]
    [InlineData(0, 1, 0, 10)]
    [InlineData(9, 1, 9, 10)]
    [InlineData(10, 2, 0, 15)]
    [InlineData(24, 2, 14, 15)]
    [InlineData(25, 3, 0, 20)]
    [InlineData(45, 4, 0, 0)] // Niveau maximum : la barre n'attend plus rien.
    [InlineData(9999, 4, 0, 0)]
    public void Experience_fills_one_level_after_the_other(int total, int level, int experience, int needed) =>
        Assert.Equal(new LevelState(level, experience, needed), Curve.StateOf(total));

    [Fact]
    public void Each_level_up_gives_one_skill_point()
    {
        for (var level = 1; level <= Curve.Max; level++)
            Assert.Equal(level - 1, Curve.StateOf(Curve.TotalFor(level)).SkillPoints);
    }

    [Theory]
    [InlineData("{}", """{ "max": 1 }""", "max")]
    [InlineData("{}", """{ "first": 0 }""", "first")]
    [InlineData("""{ "perFloor": -1 }""", "{}", "négative")]
    [InlineData("""{ "victory": 0 }""", "{}", "victory")]
    public void Broken_rules_are_reported(string experience, string levels, string expectedInMessage)
    {
        var error = Assert.Throws<InvalidDataException>(() => Load(experience, levels));
        Assert.Contains(expectedInMessage, error.Message);
    }

    // ---- L'ancienne sauvegarde ----

    [Fact]
    public void Old_points_become_levels_only_once()
    {
        var progress = Progress.Parse("""{ "heroes": { "warrior": { "earned": 2, "skills": ["tough_skin"] } } }""");
        progress.ConvertOldPoints(Curve);
        progress.ConvertOldPoints(Curve);

        var warrior = progress.Of(HeroClass.Warrior);
        Assert.Equal(2, Curve.StateOf(warrior.Experience).SkillPoints);
        Assert.Equal(["tough_skin"], warrior.Skills);
        Assert.DoesNotContain("earned", progress.ToJson());
    }

    [Fact]
    public void Old_points_beyond_the_last_level_stop_there()
    {
        var progress = Progress.Parse("""{ "heroes": { "mage": { "earned": 500, "skills": [] } } }""");
        progress.ConvertOldPoints(Curve);
        Assert.Equal(Curve.Max, Curve.StateOf(progress.Of(HeroClass.Mage).Experience).Level);
    }
}
