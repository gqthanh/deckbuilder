using System.Text.Json.Nodes;
using Deckbuilder.Core;
using Xunit;

namespace Deckbuilder.Tests;

/// <summary>Le voyage : changer de lieu après un boss, s'arrêter, et ce que cela rapporte.</summary>
public class TravelTests
{
    private static readonly DifficultyData TwoPlaces = new() { Id = "two", Name = "Deux lieux", Places = 2 };

    private static string Read(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", file));

    /// <summary>Chaque lieu : un repos, puis un boss à 1 PV. Un étage vaut 10, un boss 60, la partie 20.</summary>
    private static GameData Load(Action<JsonNode>? change = null)
    {
        var setup = JsonNode.Parse(Read("setup.json"))!;
        setup["map"] = JsonNode.Parse("""[ [ { "type": "rest", "next": [0] } ], [ { "type": "boss", "enemies": ["ash_king"] } ] ]""");
        setup["experience"] = JsonNode.Parse("""{ "perRun": 20, "perFloor": 10, "victory": 60 }""");
        setup["travelHealPercent"] = 50;
        change?.Invoke(setup);
        var enemies = JsonNode.Parse(Read("enemies.json"))!;
        foreach (var enemy in enemies.AsArray()) enemy!["maxHp"] = 1;
        return GameData.Parse(Read("cards.json"), enemies.ToJsonString(), setup.ToJsonString());
    }

    private static Run NewRun(DifficultyData difficulty, int maxHp = 100)
    {
        var data = Load();
        return new Run(data, data.HeroOf(HeroClass.Warrior) with { MaxHp = maxHp }, seed: 1, difficulty);
    }

    private static void FightBoss(Run run, bool win = true)
    {
        run.Enter(0);
        run.Enter(0);
        var combat = run.StartCombat();
        combat.Start();
        combat.EndTurn(); // Le boss brûle le héros : il n'a plus tous ses PV.
        while (combat.Outcome == CombatOutcome.Ongoing)
        {
            var card = win ? combat.Hand.FirstOrDefault(c => combat.CanPlay(c, combat.Enemies[0]) == PlayCheck.Ok) : null;
            if (card is null) combat.EndTurn();
            else combat.PlayCard(card, combat.Enemies[0]);
        }
    }

    [Fact]
    public void With_one_place_the_boss_ends_the_run()
    {
        var run = NewRun(new() { Id = "one", Name = "Un lieu" });
        FightBoss(run);
        Assert.Null(run.NextPlace);
        Assert.True(run.IsComplete);
        Assert.Equal(20 + 2 * 10 + 60, run.Experience);
    }

    [Fact]
    public void After_a_boss_the_run_waits_for_a_choice()
    {
        var run = NewRun(TwoPlaces);
        Assert.Throws<InvalidOperationException>(run.Travel);
        Assert.Throws<InvalidOperationException>(run.GoHome);
        FightBoss(run);
        Assert.NotNull(run.NextPlace);
        Assert.False(run.IsOver);
        Assert.Equal(0, run.Experience);
    }

    [Fact]
    public void Travelling_opens_a_new_map_and_keeps_the_deck()
    {
        var run = NewRun(TwoPlaces);
        run.AddCard(run.DrawRewards()[0]);
        FightBoss(run);
        var (hp, deck, next) = (run.Hp, run.Deck.Count, run.NextPlace);
        Assert.True(hp < 100);

        run.Travel();
        Assert.Equal(next, run.Place);
        Assert.Equal(0, run.Floor);
        Assert.Equal([0], run.AvailableRooms);
        Assert.Equal(deck, run.Deck.Count);
        Assert.Equal(Math.Min(100, hp + 50), run.Hp);
        Assert.Throws<InvalidOperationException>(run.Travel); // Il faut d'abord battre le boss suivant.
    }

    [Fact]
    public void Going_home_wins_the_run_without_completing_it()
    {
        var run = NewRun(TwoPlaces);
        FightBoss(run);
        run.GoHome();
        Assert.True(run.IsWon);
        Assert.False(run.IsComplete);
        Assert.Null(run.NextPlace);
        Assert.Equal(20 + 2 * 10 + 60, run.Experience);
    }

    [Fact]
    public void The_whole_trip_pays_every_floor_and_every_boss()
    {
        var run = NewRun(TwoPlaces);
        FightBoss(run);
        run.Travel();
        FightBoss(run);
        Assert.True(run.IsComplete);
        Assert.Equal(20 + 4 * 10 + 2 * 60, run.Experience);
    }

    [Fact]
    public void Dying_after_a_boss_keeps_the_floors_but_loses_the_bounty()
    {
        var run = NewRun(TwoPlaces);
        FightBoss(run);
        var announced = run.ExperienceIf(alive: false);
        run.Travel();
        FightBoss(run, win: false);
        Assert.False(run.IsWon);
        Assert.Equal(20 + 3 * 10, run.Experience); // Le premier lieu, puis le repos du second.
        Assert.True(run.Experience >= announced); // L'écran avait promis « au moins ».
    }

    [Fact]
    public void Each_place_has_its_own_map()
    {
        var data = Load(setup => setup.AsObject().Remove("map"));
        var hell = data.Setup.Difficulties[^1];
        Assert.Equal(data.Setup.Places.Count, hell.Places);
        Assert.Equal(data.Setup.Places.Count, data.Setup.Places.Select(place => place.Boss[0]).Distinct().Count());
        Assert.Equal(data.Setup.Places[0].Boss, new Run(data, data.HeroOf(HeroClass.Mage), seed: 1, hell).Map[^1][0].Enemies);
    }

    [Fact]
    public void Broken_trips_are_reported()
    {
        string Error(Action<JsonNode> change) => Assert.Throws<InvalidDataException>(() => Load(change)).Message;
        Assert.Contains("places", Error(setup => setup["difficulties"]![1]!["places"] = 9));
        Assert.Contains("places", Error(setup => setup["difficulties"]![1]!["places"] = 0));
        Assert.Contains("travelHealPercent", Error(setup => setup["travelHealPercent"] = 101));
        Assert.Contains("deux fois", Error(setup => setup["places"]![1]!["id"] = "ruins"));
        Assert.Contains("forest", Error(setup => setup["places"]![1]!["boss"] = new JsonArray("dragon")));
    }
}
