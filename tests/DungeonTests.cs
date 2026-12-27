using System.Text.Json.Nodes;
using Deckbuilder.Core;
using Xunit;

namespace Deckbuilder.Tests;

/// <summary>La carte au hasard. Un tirage peut avoir de la chance : on vérifie donc 500 cartes à chaque fois.</summary>
public class DungeonTests
{
    private static string Read(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", file));

    private static GameData Load(Action<JsonNode>? change = null)
    {
        var setup = JsonNode.Parse(Read("setup.json"))!;
        change?.Invoke(setup["places"]![0]!);
        return GameData.Parse(Read("cards.json"), Read("enemies.json"), setup.ToJsonString());
    }

    private static IEnumerable<IReadOnlyList<IReadOnlyList<RoomData>>> Maps(GameData data) =>
        Enumerable.Range(0, 500).Select(seed => MapGenerator.Create(data.Setup.Places[0], new Random(seed)));

    [Fact]
    public void Every_room_has_a_way_in_and_a_way_out()
    {
        foreach (var map in Maps(Load()))
            for (var floor = 0; floor < map.Count - 1; floor++)
            {
                Assert.All(map[floor], room => Assert.NotEmpty(room.Next));
                // Les chemins d'un étage mènent à toutes les salles du suivant, et à aucune autre.
                var reached = map[floor].SelectMany(room => room.Next).Distinct().Order();
                Assert.Equal(Enumerable.Range(0, map[floor + 1].Count), reached);
            }
    }

    [Fact]
    public void Paths_never_cross()
    {
        foreach (var map in Maps(Load()))
            foreach (var floor in map)
                for (var room = 1; room < floor.Count; room++)
                    Assert.True(floor[room - 1].Next.Max() <= floor[room].Next.Min());
    }

    [Fact]
    public void The_recipe_is_followed()
    {
        var dungeon = Load().Setup.Places[0];
        foreach (var map in Maps(Load()))
        {
            Assert.Equal(dungeon.Floors.Count + 1, map.Count);
            Assert.Equal(RoomType.Boss, Assert.Single(map[^1]).Type);
            for (var i = 0; i < dungeon.Floors.Count; i++)
            {
                var recipe = dungeon.Floors[i];
                Assert.InRange(map[i].Count, recipe.MinRooms, recipe.MaxRooms);
                if (recipe.Always is { } always) Assert.Contains(map[i], room => room.Type == always);
                Assert.All(map[i], room => Assert.Equal(room.Type is RoomType.Combat or RoomType.Elite, room.Enemies.Count > 0));
                Assert.All(map[i].Where(room => room.Type != RoomType.Combat).CountBy(room => room.Type),
                    count => Assert.Equal(1, count.Value));
            }
        }
    }

    [Fact]
    public void The_seed_decides_the_map()
    {
        var data = Load();
        Assert.Equal(Describe(1), Describe(1));
        Assert.True(Enumerable.Range(0, 50).Select(Describe).Distinct().Count() > 40);

        string Describe(int seed) => string.Join(" | ", new Run(data, HeroClass.Warrior, seed).Map
            .Select(floor => string.Join(" ; ", floor.Select(r => $"{r.Type} {string.Join(",", r.Enemies)} > {string.Join(",", r.Next)}"))));
    }

    [Theory]
    [InlineData("minRooms", "0", "minRooms")]
    [InlineData("maxRooms", "1", "maxRooms")]
    [InlineData("maxRooms", "9", "5 salles")]
    [InlineData("types", """{ "rest": 1 }""", "combat")]
    [InlineData("types", """{ "combat": 1, "rest": 0 }""", "poids")]
    [InlineData("types", """{ "combat": 1, "boss": 1 }""", "boss")]
    [InlineData("always", "\"boss\"", "boss")]
    [InlineData("encounters", "[]", "encounters")]
    [InlineData("encounters", """[ ["dragon"] ]""", "dragon")]
    public void Broken_recipes_are_reported(string field, string value, string expectedInMessage)
    {
        var error = Assert.Throws<InvalidDataException>(() => Load(dungeon => dungeon["floors"]![1]![field] = JsonNode.Parse(value)));
        Assert.Contains(expectedInMessage, error.Message);
        Assert.Contains("étage 2", error.Message);
    }
}
