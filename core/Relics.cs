namespace Deckbuilder.Core;

/// <summary>Le moment du combat où une relique agit.</summary>
public enum RelicTrigger { None, CombatStart, TurnStart, AttackPlayed, SkillPlayed, EnemyDied, Victory, PassiveAwake }

/// <summary>D'où vient une relique. Chaque source a ses propres chances, dans setup.json.</summary>
public enum RelicSource { Elite, Treasure, Event, Boss, Merchant }

/// <summary>
/// Une relique, telle qu'elle est écrite dans relics.json. Elle dure toute la partie, et rien
/// au-delà. Elle a des bonus permanents, ou des effets à un moment du combat, ou les deux.
/// </summary>
public sealed record RelicData
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Icon { get; init; }

    /// <summary>La même échelle que pour les cartes.</summary>
    public required Rarity Rarity { get; init; }

    /// <summary>La seule classe qui peut la trouver. Absente : toutes.</summary>
    public HeroClass? Class { get; init; }

    // ---- Les bonus permanents ----

    public int MaxHp { get; init; }
    public int Energy { get; init; }
    public int CardsPerTurn { get; init; }

    // ---- Les effets en combat ----

    public RelicTrigger Trigger { get; init; }

    /// <summary>3 : la relique n'agit qu'une fois sur trois. Le compte repart de zéro à chaque combat.</summary>
    public int Every { get; init; } = 1;

    /// <summary>Les mêmes briques que sur les cartes.</summary>
    public IReadOnlyList<Effect> Effects { get; init; } = [];

    public string Describe(Creature wearer)
    {
        var lines = new List<string>();
        if (MaxHp > 0) lines.Add($"+{MaxHp} PV maximum.");
        if (Energy > 0) lines.Add($"+{Energy} énergie par tour.");
        if (CardsPerTurn > 0) lines.Add($"+{CardsPerTurn} carte{(CardsPerTurn > 1 ? "s" : "")} par tour.");
        if (Effects.Count > 0) lines.Add($"{When} : {string.Join(" ", Effects.Select(e => e.Describe(wearer)))}");
        return string.Join("\n", lines);
    }

    private string When => (Trigger, Every) switch
    {
        (RelicTrigger.CombatStart, _) => "Début du combat",
        (RelicTrigger.TurnStart, 1) => "À chaque tour",
        (RelicTrigger.TurnStart, _) => $"Tous les {Every} tours",
        (RelicTrigger.AttackPlayed, 1) => "À chaque attaque jouée",
        (RelicTrigger.AttackPlayed, _) => $"Toutes les {Every} attaques jouées",
        (RelicTrigger.SkillPlayed, 1) => "À chaque compétence jouée",
        (RelicTrigger.SkillPlayed, _) => $"Toutes les {Every} compétences jouées",
        (RelicTrigger.EnemyDied, 1) => "À chaque ennemi vaincu",
        (RelicTrigger.EnemyDied, _) => $"Tous les {Every} ennemis vaincus",
        (RelicTrigger.Victory, _) => "Combat gagné",
        (RelicTrigger.PassiveAwake, 1) => "Quand ton passif s'éveille",
        (RelicTrigger.PassiveAwake, _) => $"Tous les {Every} éveils de ton passif",
        _ => Trigger.ToString(),
    };
}

/// <summary>Une relique pendant un combat. Elle est à RelicData ce que Card est à CardData : elle ajoute le compteur.</summary>
public sealed class Relic(RelicData data)
{
    public RelicData Data { get; } = data;

    public int Count { get; private set; }

    /// <summary>Compte un moment de plus. Vrai quand c'est le bon : le compteur repart alors de zéro.</summary>
    internal bool Tick()
    {
        Count = (Count + 1) % Data.Every;
        return Count == 0;
    }
}
