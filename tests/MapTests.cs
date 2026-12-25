using System.Text.Json.Nodes;
using Deckbuilder.Core;
using Xunit;

namespace Deckbuilder.Tests;

/// <summary>Le donjon : la carte, les chemins, les PV conservés, les repos et le boss.</summary>
public class MapTests
{
    // ---- Une carte minuscule, indépendante de celle de setup.json ----

    // Étage 1 : un combat ou un repos. Étage 2 : un repos, seulement après le combat, ou un combat. Étage 3 : le boss.
    private const string SmallMap = """
        [ [ { "type": "combat", "enemies": ["ash_wolf"], "next": [0, 1] }, { "type": "rest", "next": [1] } ],
          [ { "type": "rest", "next": [0] }, { "type": "combat", "enemies": ["fire_bat"], "next": [0] } ],
          [ { "type": "boss", "enemies": ["ash_king"] } ] ]
        """;

    private static string Read(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", file));

    /// <summary>Les vraies données, avec une autre carte et des ennemis à 1 PV pour gagner à coup sûr.</summary>
    private static GameData Load(string map = SmallMap)
    {
        var setup = JsonNode.Parse(Read("setup.json"))!;
        setup["map"] = JsonNode.Parse(map);
        var enemies = JsonNode.Parse(Read("enemies.json"))!;
        foreach (var enemy in enemies.AsArray()) enemy!["maxHp"] = 1;
        return GameData.Parse(Read("cards.json"), enemies.ToJsonString(), setup.ToJsonString());
    }

    // ---- Étape 2 : la description de la carte ----

    [Theory]
    [InlineData("""[ [ { "type": "combat", "enemies": ["ash_wolf"] } ] ]""", "boss")]
    [InlineData("""[ [ { "type": "boss", "enemies": ["dragon"] } ] ]""", "dragon")]
    [InlineData("""[ [ { "type": "boss" } ] ]""", "ennemis")]
    [InlineData("""[ [ { "type": "rest" } ], [ { "type": "boss", "enemies": ["ash_king"] } ] ]""", "next")]
    [InlineData("""[ [ { "type": "rest", "next": [1] } ], [ { "type": "boss", "enemies": ["ash_king"] } ] ]""", "salle 1")]
    [InlineData("""[ [ { "type": "rest", "next": [0] } ], [ { "type": "rest", "next": [0] }, { "type": "rest", "next": [0] } ], [ { "type": "boss", "enemies": ["ash_king"] } ] ]""", "aucun chemin")]
    public void Broken_maps_are_reported(string map, string expectedInMessage)
    {
        var error = Assert.Throws<InvalidDataException>(() => Load(map));
        Assert.Contains(expectedInMessage, error.Message);
    }

    // ---- Étape 3 : le parcours ----

    [Fact]
    public void Paths_limit_the_next_rooms()
    {
        var run = new Run(Load(), HeroClass.Warrior, seed: 1);
        Assert.Equal([0, 1], run.AvailableRooms);
        run.Enter(1); // Le repos, qui ne mène qu'à la salle 1.
        Assert.Equal([1], run.AvailableRooms);
        Assert.Throws<InvalidOperationException>(() => run.Enter(0));
    }

    [Fact]
    public void A_combat_must_be_won_before_moving_on()
    {
        var run = new Run(Load(), HeroClass.Warrior, seed: 1);
        run.Enter(0);
        Assert.Empty(run.AvailableRooms);
        Win(run.StartCombat());
        Assert.Equal([0, 1], run.AvailableRooms);
        Assert.Throws<InvalidOperationException>(() => run.StartCombat()); // On ne refait pas un combat gagné.
    }

    [Fact]
    public void Each_room_has_its_own_enemies()
    {
        var run = new Run(Load(), HeroClass.Warrior, seed: 1);
        run.Enter(0);
        var first = run.StartCombat();
        Win(first);
        run.Enter(1);
        Assert.Equal("ash_wolf", Assert.Single(first.Enemies).Data.Id);
        Assert.Equal("fire_bat", Assert.Single(run.StartCombat().Enemies).Data.Id);
    }

    [Fact]
    public void Hp_are_kept_and_a_rest_heals_without_passing_the_maximum()
    {
        var data = Load();
        var max = data.HeroOf(HeroClass.Warrior).MaxHp;
        var run = new Run(data, HeroClass.Warrior, seed: 1);
        run.Enter(0);
        var combat = run.StartCombat();
        Win(combat);
        var hurt = run.Hp;
        Assert.Equal(combat.Player.Hp, hurt);
        Assert.InRange(hurt, 1, max - 1);

        run.Enter(0); // Le repos.
        Assert.Equal(Math.Min(max, hurt + max * data.Setup.RestHealPercent / 100), run.Hp);
        run.Enter(0); // Le boss.
        Assert.Equal(run.Hp, run.StartCombat().Player.Hp);

        var rested = new Run(data, HeroClass.Warrior, seed: 1);
        rested.Enter(1);
        Assert.Equal(max, rested.Hp);
    }

    [Fact]
    public void Beating_the_boss_wins_the_run()
    {
        var run = new Run(Load(), HeroClass.Warrior, seed: 1);
        foreach (var room in new[] { 1, 1, 0 })
        {
            run.Enter(room);
            Assert.False(run.IsWon);
            if (run.CurrentRoom!.Type != RoomType.Rest) Win(run.StartCombat());
        }
        Assert.True(run.IsWon);
        Assert.Empty(run.AvailableRooms);
    }

    [Fact]
    public void The_chosen_card_is_in_every_following_combat()
    {
        var data = Load();
        var run = new Run(data, HeroClass.Warrior, seed: 1);
        run.Enter(0);
        var first = run.StartCombat();
        var size = first.DrawPile.Count;
        Win(first);

        var chosen = run.DrawRewards()[0];
        run.AddCard(chosen);
        run.Enter(1);
        var second = run.StartCombat();
        Assert.Equal(size + 1, second.DrawPile.Count);
        Assert.Contains(second.DrawPile, card => card.Data == chosen);
        Assert.Equal(size, new Run(data, HeroClass.Warrior, seed: 1).Deck.Count); // Une nouvelle partie repart du deck de base.
    }

    /// <summary>Encaisse un tour, puis joue tout ce qui est jouable jusqu'à la victoire.</summary>
    private static void Win(Combat combat)
    {
        combat.Start();
        combat.EndTurn();
        while (combat.Outcome == CombatOutcome.Ongoing)
        {
            var target = combat.Enemies.FirstOrDefault(e => e.IsAlive);
            var card = combat.Hand.FirstOrDefault(c => combat.CanPlay(c, target) == PlayCheck.Ok);
            if (card is null) combat.EndTurn();
            else combat.PlayCard(card, target);
        }
        Assert.Equal(CombatOutcome.Victory, combat.Outcome);
    }
    
    [Fact]
    public void A_treasure_gives_a_rare_card_without_a_fight()
    {
        var data = Load("""[ [ { "type": "treasure", "next": [0] } ], [ { "type": "boss", "enemies": ["ash_king"] } ] ]""");
        var run = new Run(data, HeroClass.Warrior, seed: 1);
        var size = run.Deck.Count;
        run.Enter(0);
        Assert.Equal(size + 1, run.Deck.Count);
        Assert.True(run.Deck[^1].Rarity >= Rarity.Rare);
        Assert.Equal([0], run.AvailableRooms);
    }
}
