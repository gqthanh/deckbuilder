using Deckbuilder.Core;
using Xunit;
using Xunit.Abstractions;

namespace Deckbuilder.Tests;

/// <summary>Vérifie les vrais fichiers de data/ : à relancer après chaque carte ajoutée.</summary>
public class GameDataTests
{
    private readonly ITestOutputHelper _output;
    
    public GameDataTests(ITestOutputHelper output) => this._output = output;
    
    private static string Read(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", file));

    private static GameData Load() => GameData.Parse(Read("cards.json"), Read("enemies.json"), Read("setup.json"), Read("events.json"));

    [Fact]
    public void Real_data_files_are_valid() => Assert.NotEmpty(Load().Cards);

    [Fact]
    public void Same_seed_gives_the_same_hand()
    {
        var data = Load();
        Assert.Equal(OpeningHand(data, 42), OpeningHand(data, 42));

        static List<string> OpeningHand(GameData data, int seed)
        {
            var hero = data.Setup.Heroes[0];
            var combat = data.CreateCombat(hero, data.StartingDeck(hero), ["ash_wolf"], seed);
            combat.Start();
            return combat.Hand.Select(c => c.Data.Id).ToList();
        }
    }

    public static TheoryData<HeroClass> Heroes => [.. Load().Setup.Heroes.Select(h => h.Class)];

    [Theory]
    [MemberData(nameof(Heroes))]
    public void Every_run_reaches_an_end(HeroClass heroClass)
    {
        // Un joueur automatique très naïf : il joue tout ce qu'il peut, de gauche à droite,
        // prend la première carte offerte et choisit son chemin au hasard.
        var data = Load();
        var floors = new int[data.Setup.Places[0].Floors.Count + 2]; // Une case pour l'entrée, une par étage et une pour le boss.
        for (var seed = 0; seed < 200; seed++)
        {
            var run = new Run(data, heroClass, seed);
            var choices = new Random(seed);
            while (!run.IsWon && run.Hp > 0)
            {
                run.Enter(run.AvailableRooms[choices.Next(run.AvailableRooms.Count)]);
                if (run.CurrentEvent is { } roomEvent) run.Choose(roomEvent.Choices.First(run.CanChoose), run.Deck[0]);
                if (run.AvailableRooms.Count > 0) continue; // Un repos ou un événement : pas de combat ici.
                PlayNaively(run.StartCombat());
                if (run.Hp > 0) run.AddCard(run.DrawRewards()[0]);
            }
            floors[run.IsWon ? run.Floor : run.Floor - 1]++;
        }
        Assert.True(floors[^1] + floors[^2] > 0, "Personne n'atteint le boss.");
        _output.WriteLine($"Joueur naïf ({heroClass}), 200 donjons, étages franchis : {string.Join(", ", floors.Select((n, i) => $"{i} : {n}"))}");
    }

    private static void PlayNaively(Combat combat)
    {
        combat.Start();
        while (combat.Outcome == CombatOutcome.Ongoing)
        {
            Assert.True(combat.Turn < 100, "Le combat ne se termine pas.");
            var target = combat.Enemies.FirstOrDefault(e => e.IsAlive);
            var card = combat.Hand.FirstOrDefault(c => combat.CanPlay(c, target) == PlayCheck.Ok);
            if (card is null) combat.EndTurn();
            else combat.PlayCard(card, target);
        }
    }

    [Theory]
    [InlineData("\"amout\": 6", "amout")]
    [InlineData("\"amount\": 6, \"scope\": \"partout\"", "ligne")]
    public void Typos_in_json_are_reported(string field, string expectedInMessage)
    {
        var cards = $$"""[ { "id": "a", "name": "A", "cost": 1, "type": "attack", "icon": "", "effects": [ { "type": "damage", {{field}} } ] } ]""";
        var error = Assert.Throws<InvalidDataException>(() => GameData.Parse(cards, "[]", Read("setup.json")));
        Assert.Contains(expectedInMessage, error.Message);
    }

    [Fact]
    public void Unknown_card_in_deck_is_reported()
    {
        var error = Assert.Throws<InvalidDataException>(() => GameData.Parse("[]", Read("enemies.json"), Read("setup.json")));
        Assert.Contains("strike", error.Message);
    }
}
