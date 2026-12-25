namespace Deckbuilder.Core;

/// <summary>
/// Une partie : la traversée d'un donjon, étage par étage, avec un deck qui grandit et des PV
/// qui ne reviennent pas tout seuls. Un Combat oublie tout à la fin ; ce qui doit durer vit ici.
/// </summary>
public sealed class Run(GameData data, HeroData hero, int seed)
{
    /// <summary>Une partie avec le héros de base, sans aucune compétence.</summary>
    public Run(GameData data, HeroClass heroClass, int seed) : this(data, data.HeroOf(heroClass), seed) { }
    
    private readonly Random _random = new(seed);
    private readonly List<CardData> _deck = data.StartingDeck(hero).ToList();
    /// <summary>
    /// Retient la salle choisie
    /// </summary>
    private readonly List<int> _path = [];
    /// <summary>
    /// Ferme la suite tant que le combat n'est pas gagné.
    /// </summary>
    private bool _roomDone = true;

    public IReadOnlyList<CardData> Deck => _deck;
    public HeroData Hero { get; } = hero;

    /// <summary>Les PV du héros entre deux combats.</summary>
    public int Hp { get; private set; } = hero.MaxHp;

    // ---- La carte ---------------------------------------------------------------------

    public IReadOnlyList<IReadOnlyList<RoomData>> Map => data.Setup.Map;

    public string EnemyName(string id) => data.Enemies[id].Name;

    /// <summary>La salle choisie à chaque étage déjà visité.</summary>
    public IReadOnlyList<int> Path => _path;

    /// <summary>0 avant d'entrer, puis 1 au premier étage.</summary>
    public int Floor => _path.Count;

    public RoomData? CurrentRoom => Floor == 0 ? null : Map[Floor - 1][_path[^1]];

    public bool IsWon => _roomDone && Floor == Map.Count;
    
    /// <summary>Vrai quand la partie est finie, gagnée ou perdue.</summary>
    public bool IsOver => IsWon || Hp == 0;

    /// <summary>Les points de compétence mérités : un étage perdu ne compte pas.</summary>
    public int SkillPoints
    {
        get
        {
            var floorsCleared = _roomDone ? Floor : Floor - 1;
            return floorsCleared * data.Setup.PointsPerFloor + (IsWon ? data.Setup.BossPoints : 0);
        }
    }

    /// <summary>Les salles de l'étage suivant où l'on peut entrer maintenant.</summary>
    public IReadOnlyList<int> AvailableRooms
    {
        get
        {
            if (!_roomDone) return []; // Il faut d'abord gagner le combat en cours.
            return CurrentRoom is null ? Enumerable.Range(0, Map[0].Count).ToList() : CurrentRoom.Next;
        }
    }

    /// <summary>Avance d'un étage. Un repos agit tout de suite ; un combat attend StartCombat.</summary>
    public void Enter(int room)
    {
        if (!AvailableRooms.Contains(room)) throw new InvalidOperationException($"La salle {room} n'est pas accessible.");

        _path.Add(room);
        _roomDone = CurrentRoom!.Type == RoomType.Rest;
        if (_roomDone) Hp = Math.Min(Hero.MaxHp, Hp + RestHeal);
    }

    /// <summary>Les PV rendus par un repos.</summary>
    public int RestHeal => Hero.MaxHp * data.Setup.RestHealPercent / 100;

    /// <summary>Prépare le combat de la salle actuelle, avec les PV et le deck de la partie.</summary>
    public Combat StartCombat()
    {
        if (_roomDone) throw new InvalidOperationException("Il n'y a pas de combat à mener ici.");

        var combat = data.CreateCombat(Hero, _deck, CurrentRoom!.Enemies, _random.Next(), Hp);
        combat.Happened += e =>
        {
            if (e is not CombatEnded ended) return;
            Hp = combat.Player.Hp;
            _roomDone = ended.Victory;
        };
        return combat;
    }

    // ---- Les récompenses ----------------------------------------------------------------

    public void AddCard(CardData card) => _deck.Add(card);

    /// <summary>Tire les cartes proposées après une victoire, toutes différentes.</summary>
    public IReadOnlyList<CardData> DrawRewards()
    {
        // Liste des cartes disponibles
        var pool = data.Cards.Values
            .Where(card => (card.Pools & Hero.Pools) != 0 || Hero.UnlockedCards.Contains(card.Id))
            .ToList();
        var rewards = new List<CardData>();
        while (rewards.Count < data.Setup.RewardCards && pool.Count > 0)
        {
            // La rareté d'abord, puis une carte au hasard parmi celles de cette rareté.
            var rarity = DrawRarity(pool.Select(c => c.Rarity).Distinct().ToList());
            var candidates = pool.Where(c => c.Rarity == rarity).ToList();
            var card = candidates[_random.Next(candidates.Count)];
            pool.Remove(card);
            rewards.Add(card);
        }
        return rewards;
    }

    private Rarity DrawRarity(IReadOnlyList<Rarity> available)
    {
        var roll = _random.Next(available.Sum(Weight));
        foreach (var rarity in available)
        {
            roll -= Weight(rarity);
            if (roll < 0) return rarity;
        }
        throw new InvalidOperationException("Aucune rareté disponible.");
    }

    /// <summary>Les chances de chaque rareté : ici, 60 communes pour 5 légendaires.</summary>
    private static int Weight(Rarity rarity) => rarity switch
    {
        Rarity.Common => 60,
        Rarity.Rare => 25,
        Rarity.Epic => 10,
        _ => 5,
    };
}
