namespace Deckbuilder.Core;

/// <summary>
/// Une partie : la traversée d'un donjon, étage par étage, avec un deck qui grandit et des PV
/// qui ne reviennent pas tout seuls. Un Combat oublie tout à la fin ; ce qui doit durer vit ici.
/// </summary>
public sealed partial class Run(GameData data, HeroData hero, int seed, DifficultyData? difficulty = null)
{
    /// <summary>Une partie avec le héros de base, sans aucune compétence.</summary>
    public Run(GameData data, HeroClass heroClass, int seed) : this(data, data.HeroOf(heroClass), seed) { }
    
    /// <summary>Le hasard de la salle actuelle. Chaque salle a le sien, prévu d'avance.</summary>
    private Random _random = new(seed);

    /// <summary>La graine de la prochaine salle : le seul nombre à enregistrer pour retrouver le même hasard.</summary>
    private int _nextSeed = new Random(seed).Next();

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
    public HeroData Hero { get; private set; } = hero;
    
    /// <summary>Choisie au départ, elle ne change plus. Par défaut, la première de setup.json.</summary>
    public DifficultyData Difficulty { get; } = difficulty ?? data.Setup.Difficulties[0];

    /// <summary>Les PV du héros entre deux combats.</summary>
    public int Hp { get; private set; } = hero.MaxHp;

    // ---- La carte ---------------------------------------------------------------------

    /// <summary>La carte de cette partie. Elle a son propre hasard : même graine, même carte.</summary>
    /// <summary>La carte du lieu où l'on se trouve.</summary>
    public IReadOnlyList<IReadOnlyList<RoomData>> Map { get; private set; } = CreateMap(data, seed, 0);

    /// <summary>Chaque carte a son propre hasard : même graine, mêmes cartes.</summary>
    private static IReadOnlyList<IReadOnlyList<RoomData>> CreateMap(GameData data, int seed, int place) =>
        data.Setup.Map ?? MapGenerator.Create(data.Setup.Places[place], new Random(seed + place));

    public string EnemyName(string id) => data.Enemies[id].Name;

    /// <summary>La salle choisie à chaque étage déjà visité.</summary>
    public IReadOnlyList<int> Path => _path;

    /// <summary>0 avant d'entrer, puis 1 au premier étage.</summary>
    public int Floor => _path.Count;

    public RoomData? CurrentRoom => Floor == 0 ? null : Map[Floor - 1][_path[^1]];

        // ---- Le voyage --------------------------------------------------------------------

    private bool _wentHome;

    /// <summary>Les étages des lieux déjà quittés. Floor, lui, repart de 0 à chaque lieu.</summary>
    private int _floorsBehind;

    /// <summary>0 pour le premier lieu.</summary>
    public int PlaceIndex { get; private set; }

    public PlaceData Place => data.Setup.Places[PlaceIndex];

    private bool BossBeaten => _roomDone && Floor == Map.Count;

    /// <summary>Le lieu suivant, seulement au moment où il faut choisir : boss vaincu, et partie pas finie.</summary>
    public PlaceData? NextPlace =>
        BossBeaten && !_wentHome && PlaceIndex + 1 < Difficulty.Places ? data.Setup.Places[PlaceIndex + 1] : null;

    /// <summary>Vrai quand tous les lieux de la difficulté sont traversés.</summary>
    public bool IsComplete => BossBeaten && PlaceIndex + 1 == Difficulty.Places;

    /// <summary>Vrai quand le héros rentre vivant : au bout du voyage, ou parce qu'il s'est arrêté après un boss.</summary>
    public bool IsWon => IsComplete || _wentHome;

    /// <summary>Vrai quand la partie est finie, gagnée ou perdue.</summary>
    public bool IsOver => IsWon || Hp == 0;

    /// <summary>Les PV rendus en arrivant dans un nouveau lieu.</summary>
    public int TravelHeal => Hero.MaxHp * data.Setup.TravelHealPercent / 100;

    /// <summary>Continue vers le lieu suivant, avec le même deck et une nouvelle carte.</summary>
    public void Travel()
    {
        if (NextPlace is null) throw new InvalidOperationException("Il n'y a nulle part où aller.");
        RenewRandom();
        _floorsBehind += Map.Count;
        PlaceIndex++;
        Map = CreateMap(data, seed, PlaceIndex);
        _path.Clear();
        ChangeHp(TravelHeal);
    }

    /// <summary>S'arrête après un boss : la partie est gagnée, mais pas terminée.</summary>
    public void GoHome()
    {
        if (NextPlace is null) throw new InvalidOperationException("On ne s'arrête qu'après un boss.");
        _wentHome = true;
    }

    /// <summary>L'expérience méritée. Rien avant la fin : une partie abandonnée ne rapporte pas.</summary>
    public int Experience => IsOver ? ExperienceIf(IsWon) : 0;

    /// <summary>
    /// Ce que vaudrait la partie si elle s'arrêtait ici. Les étages franchis comptent toujours ;
    /// la prime des boss, seulement si le héros rentre vivant.
    /// </summary>
    public int ExperienceIf(bool alive)
    {
        var rules = data.Setup.Experience;
        var floorsCleared = _floorsBehind + (_roomDone ? Floor : Floor - 1); // Un étage perdu ne compte pas.
        var bosses = PlaceIndex + (BossBeaten ? 1 : 0);
        var experience = rules.PerRun + floorsCleared * rules.PerFloor + (alive ? bosses * rules.Victory : 0);
        return experience * (100 + Hero.ExperiencePercent + Difficulty.ExperiencePercent) / 100;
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
    
    /// <summary>Passe au hasard prévu d'avance, et prévoit le suivant.</summary>
    private void RenewRandom()
    {
        _random = new Random(_nextSeed);
        _nextSeed = _random.Next();
    }

    /// <summary>Avance d'un étage. Un repos agit tout de suite ; un combat attend StartCombat, un événement attend Choose.</summary>
    public void Enter(int room)
    {
        if (!AvailableRooms.Contains(room)) throw new InvalidOperationException($"La salle {room} n'est pas accessible.");

        _path.Add(room);
        RenewRandom();
        FoundRelic = null;
        FoundGold = 0;
        _roomDone = CurrentRoom!.Type is RoomType.Rest or RoomType.Treasure or RoomType.Merchant;
        CurrentShop = CurrentRoom.Type == RoomType.Merchant ? OpenShop() : null;
        if (CurrentRoom.Type == RoomType.Rest) ChangeHp(RestHeal);
        if (CurrentRoom.Type == RoomType.Treasure)
        {
            GainRandomCard(Rarity.Rare);
            GainRandomRelic(RelicSource.Treasure);
            FindGold();
        }
        if (CurrentRoom.Type == RoomType.Event) CurrentEvent = NextEvent();
    }
    
    // Les effets d'un événement passent par ici. « internal » : l'écran peut lire, mais pas tricher.
    internal void ChangeHp(int amount) => Hp = Math.Clamp(Hp + amount, 1, Hero.MaxHp);
    
    internal void RaiseMaxHp(int amount) {
        Hero = Hero with { MaxHp = Math.Max(Hero.MaxHp + amount, 1) };
        ChangeHp(Math.Max(amount, 0)); // Un gain soigne d'autant. Une perte ramène seulement les PV sous le nouveau maximum.
    }

    /// <summary>Les PV rendus par un repos.</summary>
    public int RestHeal => Hero.MaxHp * (data.Setup.RestHealPercent + Difficulty.RestHealPercent) / 100;

    /// <summary>Prépare le combat de la salle actuelle, avec les PV et le deck de la partie.</summary>
    public Combat StartCombat()
    {
        if (_roomDone || CurrentEvent is not null) throw new InvalidOperationException("Il n'y a pas de combat à mener ici.");

        var combat = data.CreateCombat(Hero, _deck, CurrentRoom!.Enemies, _random.Next(), Hp, Difficulty, _relics);
        combat.Happened += e =>
        {
            if (e is not CombatEnded ended) return;
            Hp = combat.Player.Hp;
            _roomDone = ended.Victory;
            if (ended.Victory) FindGold();
            if (ended.Victory && CurrentRoom.Type == RoomType.Elite) GainRandomRelic(RelicSource.Elite);
        };
        return combat;
    }
    
    // ---- Les événements -----------------------------------------------------------------

    private readonly Queue<RoomEvent> _events = [];

    /// <summary>L'événement qui attend une réponse, ou null.</summary>
    public RoomEvent? CurrentEvent { get; private set; }

    /// <summary>Comme une pioche : on ne revoit un événement qu'après avoir vu tous les autres.</summary>
    private RoomEvent NextEvent()
    {
        if (_events.Count == 0)
            foreach (var roomEvent in data.Events.Values.OrderBy(_ => _random.Next()))
                _events.Enqueue(roomEvent);
        return _events.Dequeue();
    }

    public bool CanChoose(EventChoice choice) =>
        CurrentEvent is not null && CurrentEvent.Choices.Contains(choice) && choice.Effects.All(effect => effect.CanApply(this));

    /// <param name="card">La carte désignée, si le choix en demande une.</param>
    public IReadOnlyList<string> Choose(EventChoice choice, CardData? card = null)
    {
        if (!CanChoose(choice)) throw new InvalidOperationException("Ce choix n'est pas possible ici.");
        SetChosenCard(choice.NeedsCard, card);
        
        var results = choice.Effects.Select(effect => effect.Apply(this)).ToList();
        CurrentEvent = null;
        _roomDone = true;
        return results;
    }

    internal CardData GainRandomCard(Rarity atLeast)
    {
        var card = DrawCard(RewardPool().Where(c => c.Rarity >= atLeast).ToList());
        _deck.Add(card);
        return card;
    }

    internal IEnumerable<CardData> StartingCardsLeft => _deck.Where(card => Hero.Deck.ContainsKey(card.Id));

    internal CardData ForgetRandomCard()
    {
        var cards = StartingCardsLeft.ToList();
        var card = cards[_random.Next(cards.Count)];
        _deck.Remove(card); // Un seul exemplaire : les autres restent.
        return card;
    }
    
        // ---- Les reliques -------------------------------------------------------------------

    private readonly List<RelicData> _relics = [];

    public IReadOnlyList<RelicData> Relics => _relics;

    /// <summary>La relique trouvée dans la salle actuelle, ou null. Sert à l'annoncer.</summary>
    public RelicData? FoundRelic { get; private set; }

    /// <summary>Ses bonus vont dans la copie du héros de cette partie : la suivante repart sans eux.</summary>
    public void AddRelic(RelicData relic)
    {
        _relics.Add(relic);
        FoundRelic = relic;
        Hero = Hero with { Energy = Hero.Energy + relic.Energy, CardsPerTurn = Hero.CardsPerTurn + relic.CardsPerTurn };
        if (relic.MaxHp > 0) RaiseMaxHp(relic.MaxHp);
    }

    /// <summary>Null quand il ne reste rien à trouver à cet endroit.</summary>
    internal RelicData? GainRandomRelic(RelicSource source)
    {
        var relic = DrawRelic(source, RelicPool());
        if (relic is not null) AddRelic(relic);
        return relic;
    }

    /// <summary>Les reliques proposées après un boss. Le joueur en garde une.</summary>
    public IReadOnlyList<RelicData> DrawBossRelics() => DrawRelics(RelicSource.Boss, data.Setup.BossRelics);

    /// <summary>Plusieurs reliques toutes différentes. Moins que demandé s'il n'en reste pas assez.</summary>
    private List<RelicData> DrawRelics(RelicSource source, int count)
    {
        var pool = RelicPool();
        var choices = new List<RelicData>();
        while (choices.Count < count && DrawRelic(source, pool) is { } relic)
        {
            pool.Remove(relic);
            choices.Add(relic);
        }
        return choices;
    }

    /// <summary>Les reliques que ce héros peut porter et n'a pas encore.</summary>
    private List<RelicData> RelicPool() => data.Relics.Values
        .Where(relic => (relic.Class is null || relic.Class == Hero.Class) && !_relics.Contains(relic))
        .ToList();

    /// <summary>Comme pour les cartes : la rareté d'abord, puis une relique au hasard dans cette rareté.</summary>
    private RelicData? DrawRelic(RelicSource source, List<RelicData> pool)
    {
        // Une rareté épuisée sort du tirage, et les autres se partagent sa place.
        var odds = data.Setup.RelicOdds.GetValueOrDefault(source, new Dictionary<Rarity, int>())
            .Where(entry => pool.Any(relic => relic.Rarity == entry.Key)).ToDictionary();
        if (odds.Count == 0) return null;

        var rarity = _random.Draw(odds);
        var candidates = pool.Where(relic => relic.Rarity == rarity).ToList();
        return candidates[_random.Next(candidates.Count)];
    }
    
    // ---- L'or ---------------------------------------------------------------------------

    /// <summary>L'or de cette partie. Il disparaît avec elle.</summary>
    public int Gold { get; private set; }

    /// <summary>L'or trouvé dans la salle actuelle. Sert à l'annoncer, comme FoundRelic.</summary>
    public int FoundGold { get; private set; }

    private void FindGold()
    {
        if (!data.Setup.Gold.TryGetValue(CurrentRoom!.Type, out var range)) return;
        FoundGold = _random.Next(range.Min, range.Max + 1); // La borne haute est exclue.
        Gold += FoundGold;
    }
    
    internal void ChangeGold(int amount) => Gold += amount;
    
    // ---- Le marchand --------------------------------------------------------------------

    /// <summary>L'étal du marchand, ou null ailleurs. Il est tiré une seule fois, à l'entrée.</summary>
    public IReadOnlyList<ShopItem>? CurrentShop { get; private set; }

    public bool CanBuy(ShopItem item) =>
        CurrentShop is not null && CurrentShop.Contains(item) && !item.IsSold && Gold >= item.Price && item.CanGiveTo(this);

    /// <param name="card">La carte désignée, si l'article en demande une.</param>
    public void Buy(ShopItem item, CardData? card = null)
    {
        if (!CanBuy(item)) throw new InvalidOperationException("Cet achat n'est pas possible.");
        SetChosenCard(item.NeedsCard, card);

        Gold -= item.Price;
        item.IsSold = true;
        item.GiveTo(this);
    }

    private List<ShopItem> OpenShop()
    {
        var shop = data.Setup.Shop;
        return
        [
            .. DrawCards(shop.Cards).Select(card => new CardItem(card, shop.CardPrices[card.Rarity])),
            .. DrawRelics(RelicSource.Merchant, shop.Relics).Select(relic => new RelicItem(relic, shop.RelicPrices[relic.Rarity])),
            new RemovalItem(shop.RemovalPrice + _removalsBought * shop.RemovalPriceGrowth),
        ];
    }
    
    // ---- Retirer une carte --------------------------------------------------------------

    /// <summary>On ne descend pas en dessous : de quoi remplir une main de départ.</summary>
    public const int SmallestDeck = 5;

    /// <summary>La carte désignée pour l'achat ou le choix en cours.</summary>
    private CardData? _chosenCard;

    public bool CanRemoveCard => _deck.Count > SmallestDeck;

    /// <summary>À appeler avant de faire payer quoi que ce soit : une erreur ici ne doit rien coûter.</summary>
    private void SetChosenCard(bool needed, CardData? card)
    {
        if (needed && (card is null || !_deck.Contains(card))) throw new ArgumentException("Il faut désigner une carte du deck.");
        _chosenCard = card;
    }

    internal CardData RemoveChosenCard()
    {
        var card = _chosenCard!;
        _deck.Remove(card); // Un seul exemplaire : les autres restent.
        return card;
    }
    
    
    private int _removalsBought;

    internal void RaiseRemovalPrice() => _removalsBought++;

    // ---- Les récompenses ----------------------------------------------------------------

    public void AddCard(CardData card) => _deck.Add(card);

    /// <summary>Tire les cartes proposées après une victoire.</summary>
    public IReadOnlyList<CardData> DrawRewards(Rarity atLeast = Rarity.Common) => DrawCards(data.Setup.RewardCards, atLeast);

    /// <summary>Plusieurs cartes toutes différentes. Moins que demandé s'il n'y en a pas assez.</summary>
    private List<CardData> DrawCards(int count, Rarity atLeast = Rarity.Common)
    {
        var pool = RewardPool().Where(card => card.Rarity >= atLeast).ToList();
        var cards = new List<CardData>();
        while (cards.Count < count && pool.Count > 0)
        {
            var card = DrawCard(pool);
            pool.Remove(card);
            cards.Add(card);
        }
        return cards;
    }
    
    /// <summary>Les cartes que ce héros peut gagner.</summary>
    private List<CardData> RewardPool() => data.Cards.Values
        .Where(card => (card.Pools & Hero.Pools) != 0 || Hero.UnlockedCards.Contains(card.Id))
        .ToList();

    /// <summary>La rareté d'abord, puis une carte au hasard parmi celles de cette rareté.</summary>
    private CardData DrawCard(IReadOnlyList<CardData> pool)
    {
        var rarity = DrawRarity(pool.Select(c => c.Rarity).Distinct().ToList());
        var candidates = pool.Where(c => c.Rarity == rarity).ToList();
        return candidates[_random.Next(candidates.Count)];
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
