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
    /// None => indisponible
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
}

public sealed record EnemyData
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required int MaxHp { get; init; }
    public required string Icon { get; init; }
    /// <summary>Jouées dans l'ordre, en boucle.</summary>
    public required IReadOnlyList<EnemyMove> Moves { get; init; }
}

public sealed record HeroData
{
    public required string Name { get; init; }
    
    public required HeroClass Class { get; init; }
    public required int MaxHp { get; init; }
    public required int Energy { get; init; }
    public required int CardsPerTurn { get; init; }
    public required string Icon { get; init; }
    
    /// <summary>Les pools où ce héros gagne ses cartes, déduits de sa classe.</summary>
    [JsonIgnore]
    public RewardPools Pools => RewardPools.Common | Class switch
    {
        HeroClass.Warrior => RewardPools.Warrior,
        HeroClass.Mage => RewardPools.Mage,
        _ => throw new InvalidOperationException($"La classe {Class} n'a pas de pool."),
    };
}

/// <summary>Le contenu de setup.json : qui se bat contre qui, avec quel deck.</summary>
public sealed record CombatSetup
{
    public required HeroData Hero { get; init; }
    /// <summary>Identifiant de carte et nombre d'exemplaires.</summary>
    public required IReadOnlyDictionary<string, int> Deck { get; init; }
    public required IReadOnlyList<string> Enemies { get; init; }

    /// <summary>Nombre de cartes proposées après une victoire.</summary>
    public int RewardCards { get; init; } = 3;
}
