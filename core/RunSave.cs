using System.Text.Json;
using System.Text.Json.Serialization;

namespace Deckbuilder.Core;

/// <summary>
/// La photo d'une partie, prête à devenir du texte. Elle ne garde que des valeurs et des
/// identifiants : une carte ou une relique est relue dans data/ au retour.
/// </summary>
public sealed record RunSave
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        AllowOutOfOrderMetadataProperties = true,
        WriteIndented = true,
    };

    public required string Difficulty { get; init; }
    public required HeroSave Hero { get; init; }
    public required int Hp { get; init; }
    public required int Gold { get; init; }

    public required IReadOnlyList<string> Deck { get; init; }
    public required IReadOnlyList<string> Relics { get; init; }

    // ---- Le voyage ----

    public required int PlaceIndex { get; init; }
    public required int FloorsBehind { get; init; }

    /// <summary>La carte entière, et pas seulement sa graine : modifier setup.json ne change pas une partie en cours.</summary>
    public required IReadOnlyList<IReadOnlyList<RoomData>> Map { get; init; }
    public required IReadOnlyList<int> Path { get; init; }
    
    /// <summary>La salle où le joueur vient d'entrer, ou null s'il est encore sur la carte.</summary>
    public int? Entering { get; init; }

    // ---- Le hasard ----

    public required int Seed { get; init; }
    public required int NextSeed { get; init; }

    /// <summary>Les événements pas encore vus, dans l'ordre où ils sortiront.</summary>
    public required IReadOnlyList<string> Events { get; init; }

    // ---- Le marchand ----

    public required int RemovalsBought { get; init; }

    /// <summary>L'étal de la salle actuelle, ou null ailleurs.</summary>
    public IReadOnlyList<ShopItemSave>? Shop { get; init; }

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    /// <exception cref="JsonException">Le texte n'est pas une partie lisible.</exception>
    public static RunSave Parse(string json) =>
        JsonSerializer.Deserialize<RunSave>(json, Options) ?? throw new JsonException("La partie est vide.");
}

/// <summary>Ce que l'arbre, les équipements, les reliques et les événements ont changé chez le héros.</summary>
public sealed record HeroSave
{
    public required HeroClass Class { get; init; }
    public required int MaxHp { get; init; }
    public required int Energy { get; init; }
    public required int CardsPerTurn { get; init; }
    public required int ExperiencePercent { get; init; }
    public required IReadOnlyList<string> UnlockedCards { get; init; }
    public required IReadOnlyList<Effect> StartEffects { get; init; }
}

/// <summary>Un article sur l'étal. Ni carte ni relique : c'est le retrait d'une carte.</summary>
public sealed record ShopItemSave(string? Card, string? Relic, int Price, bool IsSold);

// La suite de Run.cs. « partial » permet d'écrire une même classe dans plusieurs fichiers : ici,
// tout ce qui parle de sauvegarde, avec un accès normal aux champs privés de la partie.
public sealed partial class Run
{
    /// <summary>
    /// Vrai entre deux salles, et au carrefour qui suit un boss. Un combat ou un événement en
    /// cours ne s'enregistre pas.
    /// </summary>
    public bool CanSave => _roomDone && !IsOver;

    public RunSave Save()
    {
        if (!CanSave) throw new InvalidOperationException("La partie ne s'enregistre qu'entre deux salles.");
        return new RunSave
        {
            Difficulty = Difficulty.Id,
            Hero = new HeroSave
            {
                Class = Hero.Class,
                MaxHp = Hero.MaxHp,
                Energy = Hero.Energy,
                CardsPerTurn = Hero.CardsPerTurn,
                ExperiencePercent = Hero.ExperiencePercent,
                UnlockedCards = Hero.UnlockedCards,
                StartEffects = Hero.StartEffects,
            },
            Hp = Hp,
            Gold = Gold,
            Deck = _deck.Select(card => card.Id).ToList(),
            Relics = _relics.Select(relic => relic.Id).ToList(),
            PlaceIndex = PlaceIndex,
            FloorsBehind = _floorsBehind,
            Map = Map,
            Path = _path.ToList(),
            Seed = seed,
            NextSeed = _nextSeed,
            Events = _events.Select(roomEvent => roomEvent.Id).ToList(),
            RemovalsBought = _removalsBought,
            Shop = CurrentShop?.Select(SaveItem).ToList(),
        };
    }

    /// <summary>Refait la partie à partir de sa photo.</summary>
    /// <exception cref="InvalidDataException">La partie parle d'une carte, d'une relique ou d'un ennemi qui n'existe plus.</exception>
    public static Run Restore(GameData data, RunSave save)
    {
        var hero = data.HeroOf(save.Hero.Class) with
        {
            MaxHp = save.Hero.MaxHp,
            Energy = save.Hero.Energy,
            CardsPerTurn = save.Hero.CardsPerTurn,
            ExperiencePercent = save.Hero.ExperiencePercent,
            UnlockedCards = save.Hero.UnlockedCards,
            StartEffects = save.Hero.StartEffects,
        };
        var difficulty = data.Setup.Difficulties.FirstOrDefault(d => d.Id == save.Difficulty) ?? throw Missing(save.Difficulty);
        if (save.PlaceIndex >= difficulty.Places) throw new InvalidDataException($"La partie enregistrée est au lieu {save.PlaceIndex + 1}, mais « {difficulty.Name} » n'en compte plus que {difficulty.Places}.");
        foreach (var enemy in save.Map.SelectMany(floor => floor).SelectMany(room => room.Enemies)) Find(data.Enemies, enemy);

        var run = new Run(data, hero, save.Seed, difficulty)
        {
            Hp = save.Hp,
            Gold = save.Gold,
            PlaceIndex = save.PlaceIndex,
            Map = save.Map,
            CurrentShop = save.Shop?.Select(item => RestoreItem(data, item)).ToList(),
            _floorsBehind = save.FloorsBehind,
            _nextSeed = save.NextSeed,
            _removalsBought = save.RemovalsBought,
        };
        run._deck.Clear(); // Le constructeur y a mis le deck de départ.
        run._deck.AddRange(save.Deck.Select(id => Find(data.Cards, id)));
        run._path.AddRange(save.Path);
        // Directement dans la liste, sans AddRelic : leurs bonus sont déjà dans les nombres du héros.
        run._relics.AddRange(save.Relics.Select(id => Find(data.Relics, id)));
        foreach (var id in save.Events) run._events.Enqueue(Find(data.Events, id));
        if (save.Entering is { } room) run.Enter(room); // Même graine : la même salle, au début.
        // Au carrefour, si « places » a baissé dans setup.json, le voyage serait déjà terminé.
        if (run.IsOver) throw new InvalidDataException("La partie enregistrée est déjà finie.");
        return run;
    }

    private static ShopItemSave SaveItem(ShopItem item) => item switch
    {
        CardItem card => new ShopItemSave(card.Card.Id, null, card.Price, card.IsSold),
        RelicItem relic => new ShopItemSave(null, relic.Relic.Id, relic.Price, relic.IsSold),
        RemovalItem => new ShopItemSave(null, null, item.Price, item.IsSold),
        _ => throw new NotSupportedException($"{item.GetType().Name} ne sait pas encore s'enregistrer."),
    };

    private static ShopItem RestoreItem(GameData data, ShopItemSave save)
    {
        ShopItem item = save switch
        {
            { Card: { } card } => new CardItem(Find(data.Cards, card), save.Price),
            { Relic: { } relic } => new RelicItem(Find(data.Relics, relic), save.Price),
            _ => new RemovalItem(save.Price),
        };
        item.IsSold = save.IsSold;
        return item;
    }

    private static T Find<T>(IReadOnlyDictionary<string, T> all, string id) =>
        all.TryGetValue(id, out var found) ? found : throw Missing(id);

    private static InvalidDataException Missing(string id) => new($"La partie enregistrée utilise « {id} », qui n'existe plus dans data/.");
}
