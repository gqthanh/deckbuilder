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
    public IReadOnlyDictionary<string, RoomEvent> Events { get; }
    
    public IReadOnlyDictionary<string, EquipmentData> Equipment { get; }
    
    public IReadOnlyDictionary<string, RelicData> Relics { get; }
    
    public CombatSetup Setup { get; }

    private GameData(List<CardData> cards, List<EnemyData> enemies, CombatSetup setup, List<RoomEvent> events, List<EquipmentData> equipment, List<RelicData> relics)
    {
        Cards = Index(cards, c => c.Id, "cards.json");
        Enemies = Index(enemies, e => e.Id, "enemies.json");
        Events = Index(events, e => e.Id, "events.json");
        Equipment = Index(equipment, e => e.Id, "equipment.json");
        Relics = Index(relics, r => r.Id, "relics.json");
        Setup = setup;
        Validate();
    }

    /// <param name="equipmentJson">Facultatif, pour les tests qui ne parlent pas d'équipements.</param>
    /// <param name="relicsJson">Facultatif aussi. Sans reliques, il n'y en a simplement aucune à trouver.</param>
    public static GameData Parse(string cardsJson, string enemiesJson, string setupJson, string eventsJson = "[]", string equipmentJson = "[]", string relicsJson = "[]") => new(
        Read<List<CardData>>(cardsJson, "cards.json"),
        Read<List<EnemyData>>(enemiesJson, "enemies.json"),
        Read<CombatSetup>(setupJson, "setup.json"),
        Read<List<RoomEvent>>(eventsJson, "events.json"),
        Read<List<EquipmentData>>(equipmentJson, "equipment.json"),
        Read<List<RelicData>>(relicsJson, "relics.json"));
    
    public HeroData HeroOf(HeroClass heroClass) => Setup.Heroes.First(h => h.Class == heroClass);

    /// <summary>Le deck de départ d'un héros, un élément par exemplaire.</summary>
    public IEnumerable<CardData> StartingDeck(HeroData hero) =>
        hero.Deck.SelectMany(entry => Enumerable.Repeat(Cards[entry.Key], entry.Value));

    /// <summary>Un combat au choix. Sans <paramref name="heroHp"/>, le héros a tous ses PV.</summary>
    public Combat CreateCombat(HeroData hero, IEnumerable<CardData> deck, IEnumerable<string> enemies, int seed, int? heroHp = null, DifficultyData? difficulty = null, IEnumerable<RelicData>? relics = null) => new(
        hero,
        deck,
        enemies.Select(id => (difficulty ?? Setup.Difficulties[0]).Harden(Enemies[id])),
        seed,
        heroHp,
        relics);

    private void Validate()
    {
        foreach (var card in Cards.Values)
            Require(card.Effects.Count > 0 && card.Cost >= 0, $"cards.json : « {card.Id} » doit avoir un coût positif et au moins un effet.");

        foreach (var enemy in Enemies.Values)
            Require(enemy.Moves.Any(move => move.Secret == 0) && enemy.MaxHp > 0, $"enemies.json : « {enemy.Id} » doit avoir des PV et au moins une action qui n'est pas secrète.");

        Require(Setup.Heroes.Count > 0, "setup.json : il faut au moins un héros.");
        Require(Setup.Heroes.DistinctBy(h => h.Class).Count() == Setup.Heroes.Count, "setup.json : deux héros ont la même classe.");
        foreach (var hero in Setup.Heroes) ValidateHero(hero);

        ValidateLevels();
        ValidateDifficulties();
        Require(Setup.RewardCards > 0, "setup.json : « rewardCards » doit valoir au moins 1.");
        Require(Setup.RestHealPercent is > 0 and <= 100, "setup.json : « restHealPercent » doit être entre 1 et 100.");
        Require(Setup.TravelHealPercent is >= 0 and <= 100, "setup.json : « travelHealPercent » doit être entre 0 et 100.");
        foreach (var place in Index(Setup.Places.ToList(), place => place.Id, "setup.json, lieux").Values) ValidatePlace(place);
        if (Setup.Map is not null) ValidateMap(Setup.Map);
        ValidateGold();
        ValidateEvents();
        ValidateEquipment();
        ValidateRelics();
        if (Relics.Count > 0) ValidateRelicOdds();
        ValidateShop();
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
        Require(hero.Passive?.IsValid ?? true, $"setup.json, « {hero.Name} » : le passif « {hero.Passive?.Name} » a un nombre qui n'a pas de sens.");
        ValidateSkills(hero);
    }
    
    /// <summary>Un niveau gratuit ferait tourner le calcul du niveau pour rien : on le refuse ici.</summary>
    private void ValidateLevels()
    {
        var (levels, experience) = (Setup.Levels, Setup.Experience);
        Require(levels.Max >= 2, "setup.json, « levels » : « max » doit valoir au moins 2.");
        Require(levels.First > 0 && levels.Growth >= 0, "setup.json, « levels » : « first » doit valoir au moins 1, et « growth » au moins 0.");
        Require(experience.PerRun >= 0 && experience.PerFloor >= 0, "setup.json, « experience » : aucune valeur ne peut être négative.");
        Require(experience.Victory > 0, "setup.json, « experience » : « victory » doit valoir au moins 1, pour qu'une victoire rapporte plus qu'une défaite.");
    }
    
    /// <summary>Un héros débutant doit toujours avoir une difficulté à sa portée.</summary>
    private void ValidateDifficulties()
    {
        var difficulties = Index(Setup.Difficulties.ToList(), d => d.Id, "setup.json, difficultés");
        Require(difficulties.Values.Any(d => d.Level == 1), "setup.json, difficultés : il en faut au moins une ouverte dès le niveau 1.");
        foreach (var difficulty in difficulties.Values)
        {
            var name = $"setup.json, difficulté « {difficulty.Id} »";
            Require(difficulty.Level >= 1 && difficulty.Level <= Setup.Levels.Max, $"{name} : « level » doit être entre 1 et {Setup.Levels.Max}, le niveau maximum.");
            Require(difficulty.EnemyHpPercent > -100, $"{name} : « enemyHpPercent » doit rester au-dessus de -100, sinon les ennemis n'ont plus de PV.");
            Require(Setup.RestHealPercent + difficulty.RestHealPercent is > 0 and <= 100, $"{name} : avec « restHealPercent », un repos doit rendre entre 1 et 100 % des PV.");
            Require(difficulty.ExperiencePercent > -100, $"{name} : « experiencePercent » doit rester au-dessus de -100, sinon la partie ne rapporte rien.");
            Require(difficulty.Places >= 1 && difficulty.Places <= Setup.Places.Count, $"{name} : « places » doit être entre 1 et {Setup.Places.Count}, le nombre de lieux.");
        }
        var secrets = difficulties.Values.Max(d => d.Secrets);
        foreach (var enemy in Enemies.Values)
        {
            IReadOnlyList<EnemyMove> moves = [.. enemy.Moves, .. enemy.EnragedMoves];
            Require(moves.All(move => move.Secret >= 0), $"enemies.json : « {enemy.Id} » a un « secret » négatif.");
            Require(moves.All(move => move.Secret <= secrets), $"enemies.json : « {enemy.Id} » a une action secrète qu'aucune difficulté ne révèle.");
        }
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
    
    /// <summary>Une recette impossible à suivre doit être signalée ici, pas découverte en jouant.</summary>
    private void ValidatePlace(PlaceData place)
    {
        var floors = place.Floors;
        Require(floors.Count > 0, $"setup.json, lieu « {place.Id} » : il faut au moins un étage avant le boss.");
        RequireEnemies(place.Boss, $"setup.json, lieu « {place.Id} », boss");
        for (var i = 0; i < floors.Count; i++)
        {
            var floor = floors[i];
            var name = $"setup.json, lieu « {place.Id} », étage {i + 1}";
            Require(floor.MinRooms >= 1 && floor.MinRooms <= floor.MaxRooms, $"{name} : « minRooms » doit valoir au moins 1, et pas plus que « maxRooms ».");
            Require(floor.MaxRooms <= 5, $"{name} : l'écran n'a la place que pour 5 salles.");
            Require(floor.Types.Values.All(weight => weight > 0), $"{name} : un poids doit valoir au moins 1. Pour écarter un type, retire-le.");
            Require(floor.Types.ContainsKey(RoomType.Combat), $"{name} : il faut un poids pour « combat », le seul type qui peut se répéter.");
            Require(!floor.Types.ContainsKey(RoomType.Boss) && floor.Always != RoomType.Boss, $"{name} : le boss a déjà son propre étage.");
            Require(place.Elites.Count > 0 || (!floor.Types.ContainsKey(RoomType.Elite) && floor.Always != RoomType.Elite), $"{name} : une salle d'élite demande une liste « elites » dans le lieu.");
            Require(floor.Encounters.Count > 0, $"{name} : « encounters » est vide.");
            foreach (var enemies in floor.Encounters) RequireEnemies(enemies, name);
            foreach (var enemies in place.Elites) RequireEnemies(enemies, $"setup.json, lieu « {place.Id} », élites");
        }
    }
    
    /// <summary>Un événement ne doit jamais bloquer la partie, quel que soit l'état du héros.</summary>
    private void ValidateEvents()
    {
        foreach (var roomEvent in Events.Values)
        {
            var name = $"events.json, « {roomEvent.Id} »";
            Require(roomEvent.Choices.Any(choice => !choice.Effects.Any(effect => effect.IsCost)), $"{name} : il faut au moins un choix sans prix à payer.");
            Require(roomEvent.Choices.All(choice => choice.Effects.Count(effect => effect is RemoveCardEffect or ForgetCardEffect) <= 1), $"{name} : un choix ne peut contenir qu'un seul « removeCard » ou « forgetCard ».");
            
            foreach (var gain in roomEvent.Choices.SelectMany(choice => choice.Effects).OfType<GainCardEffect>())
            foreach (var hero in Setup.Heroes)
                Require(Cards.Values.Any(card => (card.Pools & hero.Pools) != 0 && card.Rarity >= gain.AtLeast), $"{name} : aucune carte assez rare pour « {hero.Name} ».");
        }
    }
    
    /// <summary>Un équipement impossible à porter ou sans effet doit être signalé au lancement.</summary>
    private void ValidateEquipment()
    {
        foreach (var item in Equipment.Values)
        {
            var name = $"equipment.json, « {item.Id} »";
            Require(item.Level >= 1 && item.Level <= Setup.Levels.Max, $"{name} : « level » doit être entre 1 et {Setup.Levels.Max}, le niveau maximum.");
            Require(item.MaxHp > 0 || item.Energy > 0 || item.CardsPerTurn > 0 || item.ExperiencePercent > 0 || item.StartEffects.Count > 0, $"{name} : il n'apporte rien.");
            // Au début du combat, le joueur n'a encore désigné personne.
            Require(!item.StartEffects.Any(effect => effect.NeedsTarget), $"{name} : un effet de départ ne peut pas viser une cible. Ajoute « \"scope\": \"allOpponents\" » ou « \"self\" ».");
        }
    }
    
    /// <summary>Une relique sans effet, ou qui n'agirait jamais, doit être signalée au lancement.</summary>
    private void ValidateRelics()
    {
        foreach (var relic in Relics.Values)
        {
            var name = $"relics.json, « {relic.Id} »";
            Require(relic.MaxHp > 0 || relic.Energy > 0 || relic.CardsPerTurn > 0 || relic.Effects.Count > 0, $"{name} : elle n'apporte rien.");
            Require((relic.Trigger == RelicTrigger.None) == (relic.Effects.Count == 0), $"{name} : « trigger » et « effects » vont ensemble.");
            Require(relic.Every >= 1, $"{name} : « every » doit valoir au moins 1.");
            // Une relique agit seule : personne n'a désigné d'ennemi.
            Require(!relic.Effects.Any(effect => effect.NeedsTarget), $"{name} : un effet ne peut pas viser une cible. Ajoute « \"scope\": \"allOpponents\" » ou « \"self\" ».");
        }
    }
    
    private void ValidateRelicOdds()
    {
        foreach (var source in Enum.GetValues<RelicSource>())
        {
            var name = $"setup.json, « relicOdds », « {JsonNamingPolicy.CamelCase.ConvertName(source.ToString())} »";
            Require(Setup.RelicOdds.ContainsKey(source), $"{name} : il manque cette source.");

            var odds = Setup.RelicOdds[source];
            Require(odds.Count > 0 && odds.Values.All(weight => weight > 0), $"{name} : il faut au moins une rareté, et chaque poids doit valoir au moins 1.");
            Require(source == RelicSource.Boss || !odds.ContainsKey(Rarity.Legendary), $"{name} : seul un boss donne une relique légendaire.");
        }
        Require(Setup.BossRelics > 0, "setup.json : « bossRelics » doit valoir au moins 1.");
    }
    
    private void ValidateGold()
    {
        foreach (var (type, range) in Setup.Gold)
        {
            var name = $"setup.json, « gold », « {JsonNamingPolicy.CamelCase.ConvertName(type.ToString())} »";
            Require(type is RoomType.Combat or RoomType.Elite or RoomType.Boss or RoomType.Treasure, $"{name} : seuls les combats et les coffres donnent de l'or.");
            Require(range.Min >= 0 && range.Min <= range.Max, $"{name} : « min » doit valoir au moins 0, et pas plus que « max ».");
        }
    }
    
    private void ValidateShop()
    {
        var shop = Setup.Shop;
        Require(shop.Cards is >= 1 and <= 6, "setup.json, « shop » : « cards » doit être entre 1 et 6, la place sur l'étal.");
        Require(shop.Relics is >= 0 and <= 2, "setup.json, « shop » : « relics » doit être entre 0 et 2, la place sur l'étal.");
        Require(shop.RemovalPrice > 0, "setup.json, « shop » : « removalPrice » doit valoir au moins 1.");
        RequirePrices(shop.CardPrices, Enum.GetValues<Rarity>(), "cardPrices");
        if (Setup.RelicOdds.TryGetValue(RelicSource.Merchant, out var odds)) RequirePrices(shop.RelicPrices, odds.Keys, "relicPrices");
    }

    /// <summary>Chaque rareté qui peut sortir doit avoir son prix.</summary>
    private static void RequirePrices(IReadOnlyDictionary<Rarity, int> prices, IEnumerable<Rarity> rarities, string field)
    {
        foreach (var rarity in rarities)
            Require(prices.GetValueOrDefault(rarity) > 0, $"setup.json, « shop », « {field} » : il faut un prix d'au moins 1 pour la rareté {rarity}.");
    }

    private void RequireEnemies(IReadOnlyList<string> enemies, string name)
    {
        Require(enemies.Count > 0, $"{name} : un groupe d'ennemis est vide.");
        foreach (var id in enemies)
            Require(Enemies.ContainsKey(id), $"{name} : l'ennemi « {id} » n'existe pas dans enemies.json.");
    }
    
    /// <summary>Une carte impossible à terminer doit être signalée ici, pas découverte en jouant.</summary>
    private void ValidateMap(IReadOnlyList<IReadOnlyList<RoomData>> map)
    {
        Require(map.Count > 0, "setup.json : la carte doit avoir au moins un étage.");

        for (var floor = 0; floor < map.Count; floor++)
        {
            var rooms = map[floor];
            var isLast = floor == map.Count - 1;
            Require(rooms.Count > 0, $"setup.json : l'étage {floor + 1} n'a aucune salle.");

            for (var i = 0; i < rooms.Count; i++)
            {
                var room = rooms[i];
                var name = $"setup.json, étage {floor + 1}, salle {i}";

                Require(isLast == (room.Type == RoomType.Boss), $"{name} : le boss doit être au dernier étage, et seulement là.");
                Require((room.Type is RoomType.Combat or RoomType.Elite or RoomType.Boss) == (room.Enemies.Count > 0), $"{name} : il faut des ennemis dans un combat, et aucun ailleurs.");
                foreach (var id in room.Enemies)
                    Require(Enemies.ContainsKey(id), $"{name} : l'ennemi « {id} » n'existe pas dans enemies.json.");

                Require(isLast == (room.Next.Count == 0), $"{name} : « next » est obligatoire, sauf au dernier étage.");
                foreach (var next in room.Next)
                    Require(next >= 0 && next < map[floor + 1].Count, $"{name} : la salle {next} n'existe pas à l'étage suivant.");

                Require(floor == 0 || map[floor - 1].Any(r => r.Next.Contains(i)), $"{name} : aucun chemin n'y mène.");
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
