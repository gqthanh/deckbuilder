using Deckbuilder.Core;
using Xunit;

namespace Deckbuilder.Tests;

/// <summary>Vérifie les vrais fichiers de data/ : à relancer après chaque carte ajoutée.</summary>
public class GameDataTests
{
    private static string Read(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", file));

    private static GameData Load() => GameData.Parse(Read("cards.json"), Read("enemies.json"), Read("setup.json"));

    [Fact]
    public void Real_data_files_are_valid() => Assert.NotEmpty(Load().Cards);

    [Fact]
    public void Same_seed_gives_the_same_hand()
    {
        var data = Load();
        Assert.Equal(OpeningHand(data, 42), OpeningHand(data, 42));

        static List<string> OpeningHand(GameData data, int seed)
        {
            var combat = data.CreateCombat(seed);
            combat.Start();
            return combat.Hand.Select(c => c.Data.Id).ToList();
        }
    }

    [Fact]
    public void Every_combat_reaches_an_end()
    {
        // Un joueur automatique très naïf : il joue tout ce qu'il peut, de gauche à droite.
        var data = Load();
        var wins = 0;
        for (var seed = 0; seed < 200; seed++)
        {
            var combat = data.CreateCombat(seed);
            combat.Start();
            while (combat.Outcome == CombatOutcome.Ongoing)
            {
                Assert.True(combat.Turn < 100, "Le combat ne se termine pas.");
                var target = combat.Enemies.FirstOrDefault(e => e.IsAlive);
                var card = combat.Hand.FirstOrDefault(c => combat.CanPlay(c, target) == PlayCheck.Ok);
                if (card is null) combat.EndTurn();
                else combat.PlayCard(card, target);
            }
            if (combat.Outcome == CombatOutcome.Victory) wins++;
        }
        Assert.True(wins > 0, "Le combat est impossible à gagner.");
        Console.WriteLine($"Joueur naïf : {wins} victoires sur 200.");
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
