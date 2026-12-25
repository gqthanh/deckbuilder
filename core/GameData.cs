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
    
    public HeroData HeroOf(HeroClass heroClass) => Setup.Heroes.First(h => h.Class == heroClass);

    /// <summary>Le deck de départ d'un héros, un élément par exemplaire.</summary>
    public IEnumerable<CardData> StartingDeck(HeroData hero) =>
        hero.Deck.SelectMany(entry => Enumerable.Repeat(Cards[entry.Key], entry.Value));

    /// <summary>Un combat au choix. Sans <paramref name="heroHp"/>, le héros a tous ses PV.</summary>
    public Combat CreateCombat(HeroData hero, IEnumerable<CardData> deck, IEnumerable<string> enemies, int seed, int? heroHp = null) => new(
        hero,
        deck,
        enemies.Select(id => Enemies[id]),
        seed,
        heroHp);

    private void Validate()
    {
        foreach (var card in Cards.Values)
            Require(card.Effects.Count > 0 && card.Cost >= 0, $"cards.json : « {card.Id} » doit avoir un coût positif et au moins un effet.");

        foreach (var enemy in Enemies.Values)
            Require(enemy.Moves.Count > 0 && enemy.MaxHp > 0, $"enemies.json : « {enemy.Id} » doit avoir des PV et au moins une action.");

        Require(Setup.Heroes.Count > 0, "setup.json : il faut au moins un héros.");
        Require(Setup.Heroes.DistinctBy(h => h.Class).Count() == Setup.Heroes.Count, "setup.json : deux héros ont la même classe.");
        foreach (var hero in Setup.Heroes) ValidateHero(hero);

        Require(Setup.RewardCards > 0, "setup.json : « rewardCards » doit valoir au moins 1.");
        ValidateMap();
    }

    private void ValidateHero(HeroData hero)
    {
        Require(hero.MaxHp > 0, $"setup.json : « {hero.Name} » doit avoir des PV.");
        Require(hero.Deck.Count > 0, $"setup.json : « {hero.Name} » n'a pas de deck de départ.");
        foreach (var (id, count) in hero.Deck)
        {
            Require(Cards.ContainsKey(id), $"setup.json, « {hero.Name} » : la carte « {id} » n'existe pas dans cards.json.");
            Require(count > 0, $"setup.json, « {hero.Name} » : la carte « {id} » doit avoir au moins un exemplaire.");
        }
        Require(Cards.Values.Any(c => (c.Pools & hero.Pools) != 0), $"cards.json : aucune carte dans les pools de « {hero.Name} ».");
        ValidateSkills(hero);
    }
    
    /// <summary>Un nœud impossible à acheter ou sans effet doit être signalé au lancement.</summary>
    private void ValidateSkills(HeroData hero)
    {
        var skills = Index(hero.Skills.ToList(), s => s.Id, $"setup.json, arbre de « {hero.Name} »");
        foreach (var skill in hero.Skills)
        {
            var name = $"setup.json, arbre de « {hero.Name} », nœud « {skill.Id} »";
            Require(skill.Cost > 0, $"{name} : « cost » doit valoir au moins 1.");
            Require(skill.Row >= 0 && skill.Column >= 0, $"{name} : « row » et « column » commencent à 0.");
            Require(skill.MaxHp > 0 || skill.Energy > 0 || skill.CardsPerTurn > 0 || skill.Card is not null, $"{name} : il n'apporte rien.");
            Require(hero.Skills.Count(s => s.Row == skill.Row && s.Column == skill.Column) == 1, $"{name} : un autre nœud occupe la même place.");

            foreach (var id in skill.Requires)
            {
                Require(skills.ContainsKey(id), $"{name} : le nœud requis « {id} » n'existe pas.");
                // Toujours plus haut : deux nœuds ne peuvent donc pas s'attendre l'un l'autre.
                Require(skills[id].Row < skill.Row, $"{name} : le nœud requis « {id} » doit être sur une ligne plus haute.");
            }

            if (skill.Card is null) continue;
            Require(Cards.ContainsKey(skill.Card), $"{name} : la carte « {skill.Card} » n'existe pas dans cards.json.");
            Require((Cards[skill.Card].Pools & hero.Pools) == 0, $"{name} : la carte « {skill.Card} » est déjà dans les récompenses, mets ses « pools » à « none ».");
        }
    }
    
    /// <summary>Une carte impossible à terminer doit être signalée ici, pas découverte en jouant.</summary>
    private void ValidateMap()
    {
        Require(Setup.RestHealPercent is > 0 and <= 100, "setup.json : « restHealPercent » doit être entre 1 et 100.");
        Require(Setup.Map.Count > 0, "setup.json : la carte doit avoir au moins un étage.");

        for (var floor = 0; floor < Setup.Map.Count; floor++)
        {
            var rooms = Setup.Map[floor];
            var isLast = floor == Setup.Map.Count - 1;
            Require(rooms.Count > 0, $"setup.json : l'étage {floor + 1} n'a aucune salle.");

            for (var i = 0; i < rooms.Count; i++)
            {
                var room = rooms[i];
                var name = $"setup.json, étage {floor + 1}, salle {i}";

                Require(isLast == (room.Type == RoomType.Boss), $"{name} : le boss doit être au dernier étage, et seulement là.");
                Require((room.Type == RoomType.Rest) == (room.Enemies.Count == 0), $"{name} : il faut des ennemis dans un combat, et aucun dans un repos.");
                foreach (var id in room.Enemies)
                    Require(Enemies.ContainsKey(id), $"{name} : l'ennemi « {id} » n'existe pas dans enemies.json.");

                Require(isLast == (room.Next.Count == 0), $"{name} : « next » est obligatoire, sauf au dernier étage.");
                foreach (var next in room.Next)
                    Require(next >= 0 && next < Setup.Map[floor + 1].Count, $"{name} : la salle {next} n'existe pas à l'étage suivant.");

                Require(floor == 0 || Setup.Map[floor - 1].Any(r => r.Next.Contains(i)), $"{name} : aucun chemin n'y mène.");
            }
        }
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
