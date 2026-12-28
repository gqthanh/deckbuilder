using System.Text.Json.Nodes;
using Deckbuilder.Core;
using Xunit;

namespace Deckbuilder.Tests;

/// <summary>Les salles d'élite : un combat plus dur, avec une relique au bout.</summary>
public class EliteTests
{
    private static string Read(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", file));

    private static GameData Load(Action<JsonNode>? change = null)
    {
        var setup = JsonNode.Parse(Read("setup.json"))!;
        change?.Invoke(setup);
        return GameData.Parse(Read("cards.json"), Read("enemies.json"), setup.ToJsonString(), relicsJson: Read("relics.json"));
    }

    private static Run EnterElite()
    {
        var data = Load(setup => setup["map"] = JsonNode.Parse("""[ [ { "type": "elite", "enemies": ["mist_ogre"], "next": [0] } ], [ { "type": "boss", "enemies": ["ash_king"] } ] ]"""));
        var run = new Run(data, data.HeroOf(HeroClass.Warrior) with { MaxHp = 999 }, seed: 1);
        run.Enter(0);
        return run;
    }

    [Fact]
    public void Beating_an_elite_gives_a_relic()
    {
        var run = EnterElite();
        var combat = run.StartCombat();
        combat.Start();
        Assert.Empty(run.Relics);
        while (combat.Outcome == CombatOutcome.Ongoing)
        {
            var card = combat.Hand.FirstOrDefault(c => combat.CanPlay(c, combat.Enemies[0]) == PlayCheck.Ok);
            if (card is null) combat.EndTurn();
            else combat.PlayCard(card, combat.Enemies[0]);
        }
        Assert.Equal(run.FoundRelic, Assert.Single(run.Relics));
        Assert.Equal([0], run.AvailableRooms);

        run.Enter(0);
        Assert.Null(run.FoundRelic); // L'annonce ne sert qu'une fois, la relique reste.
        Assert.Single(run.Relics);
    }

    [Fact]
    public void Every_place_has_elites_and_never_two_on_a_floor()
    {
        foreach (var place in Load().Setup.Places)
        {
            var maps = Enumerable.Range(0, 300).Select(seed => MapGenerator.Create(place, new Random(seed))).ToList();
            Assert.Contains(maps, map => map.Any(floor => floor.Any(room => room.Type == RoomType.Elite)));
            foreach (var floor in maps.SelectMany(map => map))
            {
                Assert.True(floor.Count(room => room.Type == RoomType.Elite) <= 1);
                Assert.All(floor.Where(room => room.Type == RoomType.Elite), room => Assert.Contains(room.Enemies, place.Elites));
            }
        }
    }

    [Fact]
    public void An_elite_room_without_elites_is_reported()
    {
        var error = Assert.Throws<InvalidDataException>(() => Load(setup => setup["places"]![1]!.AsObject().Remove("elites")));
        Assert.Contains("forest", error.Message);
        Assert.Contains("elites", error.Message);
    }
    
    [Fact]
    public void The_wyvern_changes_its_moves_below_half_hp()
    {
        var data = Load();
        var hero = data.HeroOf(HeroClass.Warrior) with { MaxHp = 999 };
        var blow = new CardData { Id = "t", Name = "T", Cost = 0, Type = CardType.Attack, Icon = "", Effects = [new DamageEffect(50)] };
        var combat = data.CreateCombat(hero, Enumerable.Repeat(blow, 10), ["hell_wyvern"], seed: 1);
        combat.Start();
        var wyvern = combat.Enemies[0];
        combat.PlayCard(combat.Hand[0], wyvern);
        Assert.Equal("Souffle de soufre", wyvern.NextMove.Name); // Elle tient ce qu'elle a annoncé.
        combat.EndTurn();
        Assert.Equal("Frénésie", wyvern.NextMove.Name);
    }
    
    [Fact]
    public void An_unknown_elite_is_reported()
    {
        var error = Assert.Throws<InvalidDataException>(() => Load(setup => setup["places"]![1]!["elites"] = new JsonArray(new JsonArray("dragon"))));
        Assert.Contains("dragon", error.Message);
    }
}
