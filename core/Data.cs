namespace Deckbuilder.Core;

using System.Text.Json.Serialization;

// Les formes exactes des fichiers JSON du dossier data/.

public enum CardType { Attack, Skill, Power }
public enum Rarity { Common, Rare, Epic, Legendary }

// Liste des cards disponibles dans les récompenses de combat.
// Les valeurs doivent être des puissances de 2
[Flags]
public enum RewardPools { None = 0, Common = 1, Warrior = 2, Mage = 4 }

public enum HeroClass { Warrior, Mage }

public sealed record CardData
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required int Cost { get; init; }
    public required CardType Type { get; init; }
    /// <summary>Rareté de la carte, par défaut commune.</summary>
    public Rarity Rarity { get; init; } = Rarity.Common;
    
    /// <summary>
    /// Récompense disponible dans la pool indiqué :
    /// None => indisponible (notamment les cartes de départs)
    /// Common => disponible tout le temps
    /// Warrior => disponible pour le guerrier
    /// Mage => disponible pour le mage
    /// </summary>
    public RewardPools Pools { get; init; } = RewardPools.Common;
    public required string Icon { get; init; }
    /// <summary>Retirée du combat une fois jouée, au lieu d'aller dans la défausse.</summary>
    public bool Exhaust { get; init; }
    public required IReadOnlyList<Effect> Effects { get; init; }

    public bool NeedsTarget => Effects.Any(e => e.NeedsTarget);

    /// <summary>Un pouvoir ne sert qu'une fois par combat.</summary>
    public bool LeavesCombat => Exhaust || Type == CardType.Power;

    public string Describe(Creature source)
    {
        var lines = Effects.Select(e => e.Describe(source)).ToList();
        if (Exhaust) lines.Add("Épuisé.");
        return string.Join("\n", lines);
    }
}

public sealed record EnemyMove
{
    public required string Name { get; init; }
    public required IReadOnlyList<Effect> Effects { get; init; }
    
    /// <summary>0 : toujours connue. Sinon, l'action attend une difficulté dont « secrets » vaut au moins ce nombre.</summary>
    public int Secret { get; init; }
}

public sealed record EnemyData
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required int MaxHp { get; init; }
    public required string Icon { get; init; }
    /// <summary>Jouées dans l'ordre, en boucle.</summary>
    public required IReadOnlyList<EnemyMove> Moves { get; init; }
    
    /// <summary>Remplacent les actions normales quand l'ennemi tombe à la moitié de ses PV. Facultatif.</summary>
    public IReadOnlyList<EnemyMove> EnragedMoves { get; init; } = [];
    
    /// <summary>Joués au début du combat, comme ceux du héros. La difficulté en ajoute.</summary>
    public IReadOnlyList<Effect> StartEffects { get; init; } = [];
}

public sealed record HeroData
{
    public required string Name { get; init; }
    
    public required HeroClass Class { get; init; }
    public required int MaxHp { get; init; }
    public required int Energy { get; init; }
    public required int CardsPerTurn { get; init; }
    public required string Icon { get; init; }

    public required string Description { get; init; } = "";
    
    /// <summary>Ce que la classe sait faire sans carte. Facultatif.</summary>
    public Passive? Passive { get; init; }
    
    /// <summary>Le deck de départ : identifiant de carte et nombre d'exemplaires.</summary>
    public IReadOnlyDictionary<string, int> Deck { get; init; } = new Dictionary<string, int>();
    
    /// <summary>L'arbre de compétences du héros.</summary>
    public IReadOnlyList<SkillData> Skills { get; init; } = [];

    /// <summary>Les cartes gagnées dans l'arbre : elles s'ajoutent à celles des pools.</summary>
    [JsonIgnore]
    public IReadOnlyList<string> UnlockedCards { get; init; } = [];
    
    /// <summary>L'expérience en plus à la fin de la partie, en pourcentage. Vient des équipements portés.</summary>
    [JsonIgnore]
    public int ExperiencePercent { get; init; }
    
    /// <summary>Joués au début de chaque combat : ils viennent des équipements portés.</summary>
    [JsonIgnore]
    public IReadOnlyList<Effect> StartEffects { get; init; } = [];
    
    /// <summary>Les pools où ce héros gagne ses cartes, déduits de sa classe.</summary>
    [JsonIgnore]
    public RewardPools Pools => RewardPools.Common | Class switch
    {
        HeroClass.Warrior => RewardPools.Warrior,
        HeroClass.Mage => RewardPools.Mage,
        _ => throw new InvalidOperationException($"La classe {Class} n'a pas de pool."),
    };
}

public enum RoomType { Combat, Rest, Boss, Event, Treasure, Elite, Merchant }

/// <summary>Une salle de la carte.</summary>
public sealed record RoomData
{
    public required RoomType Type { get; init; }

    /// <summary>Identifiants des ennemis. Vide pour un repos.</summary>
    public IReadOnlyList<string> Enemies { get; init; } = [];

    /// <summary>Les salles accessibles ensuite : leur position dans l'étage suivant, à partir de 0.</summary>
    public IReadOnlyList<int> Next { get; init; } = [];
}

/// <summary>Le contenu de setup.json : qui se bat contre qui, avec quel deck.</summary>
public sealed record CombatSetup
{
    /// <summary>Un héros par classe, dans l'ordre de l'écran de choix.</summary>
    public required IReadOnlyList<HeroData> Heroes { get; init; }

    /// <summary>Nombre de cartes proposées après une victoire.</summary>
    public int RewardCards { get; init; } = 3;
    
    /// <summary>Le poids de chaque rareté de relique, selon l'endroit où on la trouve.</summary>
    public IReadOnlyDictionary<RelicSource, IReadOnlyDictionary<Rarity, int>> RelicOdds { get; init; } =
        new Dictionary<RelicSource, IReadOnlyDictionary<Rarity, int>>();

    /// <summary>Le nombre de reliques parmi lesquelles choisir après un boss.</summary>
    public int BossRelics { get; init; } = 3;
    
    /// <summary>L'or gagné dans chaque type de salle. Un type absent n'en donne pas.</summary>
    public required IReadOnlyDictionary<RoomType, GoldRange> Gold { get; init; }
    
    /// <summary>Ce que vend le marchand.</summary>
    public required ShopRules Shop { get; init; }
    
    /// <summary>L'expérience que rapporte une partie finie.</summary>
    public ExperienceRules Experience { get; init; } = new();

    /// <summary>L'expérience que demande chaque niveau.</summary>
    public LevelCurve Levels { get; init; } = new();
    
    /// <summary>Les difficultés, de la plus facile à la plus dure. Sans elles, le jeu reste comme avant.</summary>
    public IReadOnlyList<DifficultyData> Difficulties { get; init; } = [new() { Id = "normal", Name = "Normale" }];
    
    /// <summary>PV rendus par un repos, en pourcentage des PV maximum.</summary>
    public int RestHealPercent { get; init; } = 30;

    /// <summary>Les PV rendus en arrivant dans un nouveau lieu, en pourcentage des PV maximum.</summary>
    public int TravelHealPercent { get; init; } = 50;

    /// <summary>Les lieux, dans l'ordre du voyage. La difficulté décide combien on en traverse.</summary>
    public required IReadOnlyList<PlaceData> Places { get; init; }

    /// <summary>Une carte écrite à la main, qui remplace celle de chaque lieu si elle est présente. Pratique pour un essai.</summary>
    public IReadOnlyList<IReadOnlyList<RoomData>>? Map { get; init; }
    
    /// <summary>Une somme tirée au hasard entre deux bornes, comprises toutes les deux.</summary>
    public sealed record GoldRange(int Min, int Max);
}

