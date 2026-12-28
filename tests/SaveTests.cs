using System.Text.Json;
using System.Text.Json.Nodes;
using Deckbuilder.Core;
using Xunit;

namespace Deckbuilder.Tests;

/// <summary>Enregistrer une partie, la relire, et ne voir aucune différence.</summary>
public class SaveTests
{
    private static string Read(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", file));

    private static GameData Load(Action<JsonNode>? change = null)
    {
        var setup = JsonNode.Parse(Read("setup.json"))!;
        change?.Invoke(setup);
        return GameData.Parse(Read("cards.json"), Read("enemies.json"), setup.ToJsonString(), Read("events.json"), Read("equipments.json"), Read("relics.json"));
    }

    /// <summary>L'aller-retour complet, par le texte, comme dans le vrai fichier.</summary>
    private static Run Reload(GameData data, Run run) => Run.Restore(data, RunSave.Parse(run.Save().ToJson()));

    public static TheoryData<HeroClass> Heroes => [HeroClass.Warrior, HeroClass.Mage];

    [Theory]
    [MemberData(nameof(Heroes))]
    public void A_run_reloaded_before_every_room_plays_the_same(HeroClass heroClass)
    {
        var data = Load();
        var (places, merchants) = (0, 0);
        for (var seed = 0; seed < 40; seed++)
        {
            var straight = Play(data, heroClass, seed, reload: false);
            var reloaded = Play(data, heroClass, seed, reload: true);
            Assert.Equal(straight.Journal, reloaded.Journal);
            places = Math.Max(places, straight.Run.PlaceIndex + 1);
            merchants += straight.Journal.Count(line => line.StartsWith("Merchant"));
        }
        // Sans cela, le test pourrait réussir sans rien vérifier.
        Assert.Equal(4, places);
        Assert.True(merchants > 0);
    }

    /// <summary>Un joueur automatique très solide, qui achète, prend tout et va jusqu'en Enfer.</summary>
    private static (Run Run, List<string> Journal) Play(GameData data, HeroClass heroClass, int seed, bool reload)
    {
        var hero = data.HeroOf(heroClass) with { MaxHp = 2000, ExperiencePercent = 10, UnlockedCards = ["cleave"], StartEffects = [new BlockEffect(5)] };
        var run = new Run(data, hero, seed, data.Setup.Difficulties[^1]);
        var choices = new Random(seed);
        var journal = new List<string>();
        while (true)
        {
            if (reload) run = Reload(data, run);
            run.Enter(run.AvailableRooms[choices.Next(run.AvailableRooms.Count)]);
            if (run.CurrentEvent is { } roomEvent) run.Choose(roomEvent.Choices.First(run.CanChoose), run.Deck[0]);
            else if (run.CurrentShop is { } shop)
                foreach (var item in shop.Reverse().Where(run.CanBuy).ToList())
                    if (run.CanBuy(item)) run.Buy(item, run.Deck[0]);

            if (!run.CanSave) Fight(run);
            journal.Add($"{run.CurrentRoom!.Type} {run.Hp}/{run.Hero.MaxHp} or {run.Gold} xp {run.ExperienceIf(alive: true)} : " +
                        string.Join(",", run.Deck.Select(c => c.Id).Concat(run.Relics.Select(r => r.Id))));
            if (run.IsOver) return (run, journal);
            if (run.NextPlace is null) continue;

            if (reload) run = Reload(data, run);
            run.Travel();
            run.AddRelic(run.DrawBossRelics()[0]);
            run.AddCard(run.DrawRewards(Rarity.Rare)[0]);
        }
    }

    private static void Fight(Run run)
    {
        var combat = run.StartCombat();
        combat.Start();
        while (combat.Outcome == CombatOutcome.Ongoing)
        {
            Assert.True(combat.Turn < 500, "Le combat ne se termine pas.");
            var target = combat.Enemies.FirstOrDefault(e => e.IsAlive);
            var card = combat.Hand.FirstOrDefault(c => combat.CanPlay(c, target) == PlayCheck.Ok);
            if (card is null) combat.EndTurn();
            else combat.PlayCard(card, target);
        }
        if (combat.Outcome == CombatOutcome.Victory && !run.IsOver && run.NextPlace is null) run.AddCard(run.DrawRewards()[0]);
    }

    [Fact]
    public void Coming_back_replays_the_same_fight()
    {
        // Le joueur quitte en plein combat : il repart de la carte, et retrouve la même pioche.
        var data = Load();
        var run = new Run(data, HeroClass.Warrior, seed: 3);
        var save = run.Save().ToJson();
        Assert.Equal(OpeningHand(run), OpeningHand(Run.Restore(data, RunSave.Parse(save))));

        static List<string> OpeningHand(Run run)
        {
            run.Enter(0);
            var combat = run.StartCombat();
            combat.Start();
            return combat.Hand.Select(card => card.Data.Id).ToList();
        }
    }

    [Fact]
    public void A_sold_item_stays_sold()
    {
        var data = Load(setup =>
        {
            setup["map"] = JsonNode.Parse("""[ [ { "type": "treasure", "next": [0] } ], [ { "type": "merchant", "next": [0] } ], [ { "type": "boss", "enemies": ["ash_king"] } ] ]""");
            setup["gold"]!["treasure"] = new JsonObject { ["min"] = 999, ["max"] = 999 };
        });
        var run = new Run(data, HeroClass.Warrior, seed: 1);
        run.Enter(0);
        run.Enter(0);
        run.Buy(run.CurrentShop![0]);
        run.Buy(run.CurrentShop[^1], run.Deck[0]);

        var back = Reload(data, run);
        Assert.Equal(run.CurrentShop.Select(i => (i.GetType(), i.Price, i.IsSold)), back.CurrentShop!.Select(i => (i.GetType(), i.Price, i.IsSold)));
        Assert.Equal(run.Gold, back.Gold);
        Assert.False(back.CanBuy(back.CurrentShop![0]));
    }

    [Fact]
    public void Nothing_is_saved_in_the_middle_of_a_room()
    {
        var run = new Run(Load(), HeroClass.Warrior, seed: 1);
        Assert.True(run.CanSave);
        run.Enter(0); // Le premier étage n'a que des combats.
        Assert.False(run.CanSave);
        Assert.Throws<InvalidOperationException>(run.Save);
    }

    [Fact]
    public void A_card_that_no_longer_exists_is_reported()
    {
        var data = Load();
        var save = new Run(data, HeroClass.Warrior, seed: 1).Save() with { Deck = ["ghost"] };
        Assert.Contains("ghost", Assert.Throws<InvalidDataException>(() => Run.Restore(data, save)).Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("{ \"hp\": 12")]
    public void A_broken_file_is_reported(string json) => Assert.ThrowsAny<JsonException>(() => RunSave.Parse(json));
    
    [Fact]
    public void A_started_fight_cannot_be_escaped()
    {
        var data = Load();
        var run = new Run(data, HeroClass.Warrior, seed: 3);
        var save = run.Save() with { Entering = 1 };
        run.Enter(1);

        var back = Run.Restore(data, RunSave.Parse(save.ToJson()));
        Assert.Equal([1], back.Path);
        Assert.False(back.CanSave); // Le combat attend, impossible de choisir une autre salle.
        Assert.Equal(run.CurrentRoom!.Enemies, back.CurrentRoom!.Enemies);
    }
    
    [Fact]
    public void A_place_beyond_the_difficulty_is_reported()
    {
        // Une partie d'Enfer au 4e lieu, puis « places » passe de 4 à 3 dans setup.json.
        var save = new Run(Load(), Load().HeroOf(HeroClass.Warrior), seed: 1, Load().Setup.Difficulties[^1]).Save() with { PlaceIndex = 3 };
        var data = Load(setup => setup["difficulties"]!.AsArray()[^1]!["places"] = 3);
        Assert.Throws<InvalidDataException>(() => Run.Restore(data, save));
    }
    
    
    /// <summary>Une partie arrêtée au premier carrefour, dans une difficulté à deux lieux. Le boss n'a qu'un PV.</summary>
    private static (GameData Data, Run Run) BeatFirstBoss()
    {
        var setup = JsonNode.Parse(Read("setup.json"))!;
        setup["map"] = JsonNode.Parse("""[ [ { "type": "boss", "enemies": ["ash_king"] } ] ]""");
        var enemies = JsonNode.Parse(Read("enemies.json"))!;
        foreach (var enemy in enemies.AsArray()) enemy!["maxHp"] = 1;
        var data = GameData.Parse(Read("cards.json"), enemies.ToJsonString(), setup.ToJsonString(), relicsJson: Read("relics.json"));

        var run = new Run(data, data.HeroOf(HeroClass.Warrior), seed: 5, data.Setup.Difficulties.First(d => d.Places == 2));
        run.Enter(0);
        Fight(run);
        return (data, run);
    }

    [Fact]
    public void The_choice_after_a_boss_is_saved()
    {
        var (data, run) = BeatFirstBoss();
        Assert.NotNull(run.NextPlace);

        var back = Reload(data, run);
        Assert.Equal(run.NextPlace, back.NextPlace);
        Assert.Equal((run.Hp, run.Gold), (back.Hp, back.Gold));
        Assert.Empty(back.AvailableRooms); // Le boss est derrière : il n'y a plus de salle, seulement un choix.
        Assert.Equal(run.ExperienceIf(alive: true), back.ExperienceIf(alive: true));

        back.GoHome();
        Assert.True(back.IsWon);
    }

    [Fact]
    public void Coming_back_offers_the_same_boss_relics()
    {
        var (data, run) = BeatFirstBoss();
        var back = Reload(data, run);
        Assert.Equal(TravelAndDraw(run), TravelAndDraw(back));

        static List<string> TravelAndDraw(Run run)
        {
            run.Travel();
            return [.. run.DrawBossRelics().Select(relic => relic.Id), .. run.DrawRewards(Rarity.Rare).Select(card => card.Id)];
        }
    }

    [Fact]
    public void A_journey_shortened_by_the_settings_is_reported()
    {
        var (data, run) = BeatFirstBoss();
        var save = run.Save() with { Difficulty = data.Setup.Difficulties.First(d => d.Places == 1).Id };
        Assert.Throws<InvalidDataException>(() => Run.Restore(data, save));
    }
}
