using Deckbuilder.Core;
using Xunit;

namespace Deckbuilder.Tests;

/// <summary>Les actions secrètes : chaque difficulté en révèle de nouvelles.</summary>
public class SecretTests
{
    private static string Read(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", file));
    private static GameData Load() => GameData.Parse(Read("cards.json"), Read("enemies.json"), Read("setup.json"));

    private static EnemyMove Move(string name, int secret, params Effect[] effects) => new() { Name = name, Secret = secret, Effects = effects };

    [Theory]
    [InlineData(0, "A B")]
    [InlineData(1, "A S1 B")]
    [InlineData(2, "A S1 B S2")]
    public void A_difficulty_reveals_the_moves_up_to_its_number(int secrets, string expected)
    {
        var enemy = new EnemyData
        {
            Id = "boss", Name = "Boss", MaxHp = 10, Icon = "",
            Moves = [Move("A", 0, new BlockEffect(1)), Move("S1", 1, new BlockEffect(1)), Move("B", 0, new BlockEffect(1)), Move("S2", 2, new BlockEffect(1))],
        };
        var moves = new DifficultyData { Id = "d", Name = "D", Secrets = secrets }.Harden(enemy).Moves;
        Assert.Equal(expected, string.Join(" ", moves.Select(move => move.Name))); // L'ordre du fichier est gardé.
        Assert.Equal(4, enemy.Moves.Count); // L'ennemi partagé n'a pas changé.
    }

    [Fact]
    public void Fury_gives_the_king_strength_and_armor()
    {
        var data = Load();
        var hard = data.Setup.Difficulties.First(d => d.Secrets == 1);
        var hero = data.HeroOf(HeroClass.Warrior) with { MaxHp = 999 };

        Assert.DoesNotContain(data.CreateCombat(hero, data.StartingDeck(hero), ["ash_king"], seed: 1).Enemies[0].Data.Moves, move => move.Name == "Fureur");

        var combat = data.CreateCombat(hero, data.StartingDeck(hero), ["ash_king"], seed: 1, difficulty: hard);
        combat.Start();
        var king = combat.Enemies[0];
        while (king.NextMove.Name != "Fureur") combat.EndTurn();
        var strength = king.Get(Status.Strength);
        combat.EndTurn();
        Assert.Equal(strength + 4, king.Get(Status.Strength));
        Assert.Equal(16, king.Block);
    }

    [Theory]
    [InlineData("\"secret\": 1", "\"secret\": 9", "aucune difficulté")]
    [InlineData("\"name\": \"Attaque\"", "\"name\": \"Attaque\", \"secret\": -1", "négatif")]
    public void Broken_secrets_are_reported(string from, string to, string expectedInMessage)
    {
        var error = Assert.Throws<InvalidDataException>(() => GameData.Parse(Read("cards.json"), Read("enemies.json").Replace(from, to), Read("setup.json")));
        Assert.Contains(expectedInMessage, error.Message);
    }
    
    [Fact]
    public void Enraged_moves_keep_their_secrets_too()
    {
        var enemy = new EnemyData
        {
            Id = "boss", Name = "Boss", MaxHp = 10, Icon = "", Moves = [Move("A", 0, new BlockEffect(1))],
            EnragedMoves = [Move("B", 0, new BlockEffect(1)), Move("S3", 3, new BlockEffect(1))],
        };
        Assert.Single(new DifficultyData { Id = "d", Name = "D", Secrets = 2 }.Harden(enemy).EnragedMoves);
        Assert.Equal(2, new DifficultyData { Id = "d", Name = "D", Secrets = 3 }.Harden(enemy).EnragedMoves.Count);

        var broken = Read("enemies.json").Replace("\"name\": \"Dernière flamme\"", "\"name\": \"Dernière flamme\", \"secret\": 9");
        var error = Assert.Throws<InvalidDataException>(() => GameData.Parse(Read("cards.json"), broken, Read("setup.json")));
        Assert.Contains("aucune difficulté", error.Message);
    }
}
