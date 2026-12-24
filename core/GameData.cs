using System.Text.Json;
using System.Text.Json.Serialization;

namespace Deckbuilder.Core;

/// <summary>Toutes les données du jeu, lues depuis du texte JSON et vérifiées une fois pour toutes.</summary>
public sealed class GameData
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        AllowOutOfOrderMetadataProperties = true,
        // Une faute de frappe dans un nom de champ devient une erreur au lieu d'être ignorée.
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
    };

    public IReadOnlyDictionary<string, CardData> Cards { get; }
    public IReadOnlyDictionary<string, EnemyData> Enemies { get; }
    public CombatSetup Setup { get; }

    private GameData(List<CardData> cards, List<EnemyData> enemies, CombatSetup setup)
    {
        Cards = Index(cards, c => c.Id, "cards.json");
        Enemies = Index(enemies, e => e.Id, "enemies.json");
        Setup = setup;
        Validate();
    }

    public static GameData Parse(string cardsJson, string enemiesJson, string setupJson) => new(
        Read<List<CardData>>(cardsJson, "cards.json"),
        Read<List<EnemyData>>(enemiesJson, "enemies.json"),
        Read<CombatSetup>(setupJson, "setup.json"));

    /// <summary>Le deck de setup.json, un élément par exemplaire.</summary>
    public IEnumerable<CardData> StartingDeck =>
        Setup.Deck.SelectMany(entry => Enumerable.Repeat(Cards[entry.Key], entry.Value));

    /// <summary>Prépare le combat décrit par setup.json. Même graine, même mélange.</summary>
    public Combat CreateCombat(int seed) => CreateCombat(StartingDeck, seed);

    /// <summary>Le même combat, avec un autre deck que celui de départ.</summary>
    public Combat CreateCombat(IEnumerable<CardData> deck, int seed) => new(
        Setup.Hero,
        deck,
        Setup.Enemies.Select(id => Enemies[id]),
        seed);

    private void Validate()
    {
        foreach (var card in Cards.Values)
            Require(card.Effects.Count > 0 && card.Cost >= 0, $"cards.json : « {card.Id} » doit avoir un coût positif et au moins un effet.");

        foreach (var enemy in Enemies.Values)
            Require(enemy.Moves.Count > 0 && enemy.MaxHp > 0, $"enemies.json : « {enemy.Id} » doit avoir des PV et au moins une action.");

        foreach (var (id, count) in Setup.Deck)
        {
            Require(Cards.ContainsKey(id), $"setup.json : la carte « {id} » n'existe pas dans cards.json.");
            Require(count > 0, $"setup.json : la carte « {id} » doit avoir au moins un exemplaire.");
        }

        foreach (var id in Setup.Enemies)
            Require(Enemies.ContainsKey(id), $"setup.json : l'ennemi « {id} » n'existe pas dans enemies.json.");

        Require(Setup.Enemies.Count > 0, "setup.json : il faut au moins un ennemi.");
        Require(Setup.RewardCards > 0, "setup.json : « rewardCards » doit valoir au moins 1.");
        Require(Cards.Values.Any(c => (c.Pools & Setup.Hero.Pools) != 0), "cards.json : aucune carte dans les pools du héros.");
    }

    private static T Read<T>(string json, string file)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, Options) ?? throw new InvalidDataException($"{file} est vide.");
        }
        catch (JsonException e)
        {
            throw new InvalidDataException($"{file}, ligne {e.LineNumber + 1} : {e.Message}", e);
        }
    }

    private static Dictionary<string, T> Index<T>(List<T> items, Func<T, string> id, string file)
    {
        var index = new Dictionary<string, T>();
        foreach (var item in items)
            Require(index.TryAdd(id(item), item), $"{file} : l'identifiant « {id(item)} » est utilisé deux fois.");
        return index;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidDataException(message);
    }
}
