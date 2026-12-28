using System.Text.Json.Nodes;
using Deckbuilder.Core;
using Xunit;

namespace Deckbuilder.Tests;

/// <summary>L'or : où il se gagne, et combien.</summary>
public class GoldTests
{
    private static string Read(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", file));

    /// <summary>Un combat, une élite, un coffre, un repos, puis le boss. Les ennemis ont 1 PV.</summary>
    private static GameData Load(Action<JsonNode>? change = null)
    {
        var setup = JsonNode.Parse(Read("setup.json"))!;
        setup["map"] = JsonNode.Parse("""
            [ [ { "type": "combat", "enemies": ["ash_wolf"], "next": [0] } ],
              [ { "type": "elite", "enemies": ["mist_ogre"], "next": [0] } ],
              [ { "type": "treasure", "next": [0] } ],
              [ { "type": "rest", "next": [0] } ],
              [ { "type": "boss", "enemies": ["ash_king"] } ] ]
            """);
        change?.Invoke(setup);
        var enemies = JsonNode.Parse(Read("enemies.json"))!;
        foreach (var enemy in enemies.AsArray()) enemy!["maxHp"] = 1;
        return GameData.Parse(Read("cards.json"), enemies.ToJsonString(), setup.ToJsonString());
    }

    private static void Win(Run run)
    {
        var combat = run.StartCombat();
        combat.Start();
        while (combat.Outcome == CombatOutcome.Ongoing)
        {
            var card = combat.Hand.FirstOrDefault(c => combat.CanPlay(c, combat.Enemies[0]) == PlayCheck.Ok);
            if (card is null) combat.EndTurn();
            else combat.PlayCard(card, combat.Enemies[0]);
        }
        Assert.Equal(CombatOutcome.Victory, combat.Outcome);
    }

    [Fact]
    public void Each_room_pays_its_own_price()
    {
        var data = Load();
        for (var seed = 0; seed < 50; seed++)
        {
            var run = new Run(data, data.HeroOf(HeroClass.Warrior) with { MaxHp = 999 }, seed);
            var total = 0;
            while (!run.IsOver && run.NextPlace is null)
            {
                run.Enter(0);
                Assert.True(run.CurrentRoom!.Type == RoomType.Treasure || run.FoundGold == 0); // Rien avant la victoire.
                if (run.CurrentRoom.Enemies.Count > 0) Win(run);

                if (data.Setup.Gold.TryGetValue(run.CurrentRoom.Type, out var range)) Assert.InRange(run.FoundGold, range.Min, range.Max);
                else Assert.Equal(0, run.FoundGold);
                total += run.FoundGold;
                Assert.Equal(total, run.Gold);
            }
            Assert.True(run.Gold > 0);
        }
    }

    [Fact]
    public void A_new_run_starts_without_gold() => Assert.Equal(0, new Run(Load(), HeroClass.Warrior, seed: 1).Gold);

    [Theory]
    [InlineData("combat", """{ "min": 9, "max": 5 }""", "« min »")]
    [InlineData("combat", """{ "min": -1, "max": 5 }""", "« min »")]
    [InlineData("rest", """{ "min": 1, "max": 5 }""", "« rest »")]
    public void Broken_gold_is_reported(string room, string range, string expectedInMessage)
    {
        var error = Assert.Throws<InvalidDataException>(() => Load(setup => setup["gold"]![room] = JsonNode.Parse(range)));
        Assert.Contains(expectedInMessage, error.Message);
    }
}
