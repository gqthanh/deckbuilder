namespace Deckbuilder.Core;

/// <summary>Un nœud de l'arbre, tel qu'il est écrit dans setup.json. Un bonus absent vaut 0.</summary>
public sealed record SkillData
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Icon { get; init; }

    /// <summary>Le prix, en points de compétence.</summary>
    public required int Cost { get; init; }

    /// <summary>La place à l'écran, à partir de 0 : la ligne 0 est en haut, la colonne 0 à gauche.</summary>
    public required int Row { get; init; }
    public required int Column { get; init; }

    /// <summary>Les nœuds à acheter avant celui-ci. Vide : accessible dès le début.</summary>
    public IReadOnlyList<string> Requires { get; init; } = [];

    // ---- Ce que le nœud apporte ----

    public int MaxHp { get; init; }
    public int Energy { get; init; }
    public int CardsPerTurn { get; init; }

    /// <summary>Identifiant d'une carte qui pourra désormais sortir dans les récompenses.</summary>
    public string? Card { get; init; }

    /// <summary>Comme pour les cartes, le texte vient des données : il ne peut pas les contredire.</summary>
    public string Describe(GameData data)
    {
        var lines = new List<string>();
        if (MaxHp > 0) lines.Add($"+{MaxHp} PV maximum");
        if (Energy > 0) lines.Add($"+{Energy} énergie par tour");
        if (CardsPerTurn > 0) lines.Add($"+{CardsPerTurn} carte piochée par tour");
        if (Card is not null) lines.Add($"Carte : {data.Cards[Card].Name}");
        return string.Join("\n", lines);
    }
}

public enum SkillState
{
    /// <summary>Déjà acheté.</summary>
    Owned,
    /// <summary>Achetable tout de suite.</summary>
    Available,
    /// <summary>Il ne manque que des points.</summary>
    TooExpensive,
    /// <summary>Il manque un nœud avant lui.</summary>
    Locked,
}

/// <summary>L'arbre d'un héros : les nœuds viennent de setup.json, les achats de la sauvegarde.</summary>
public sealed class SkillTree(HeroData hero, HeroProgress progress, LevelCurve levels)
{
    public IReadOnlyList<SkillData> Skills => hero.Skills;

    private IEnumerable<SkillData> Owned => hero.Skills.Where(IsOwned);

    /// <summary>
    /// Les points restants sont calculés, jamais enregistrés. Un nœud retiré de setup.json
    /// est ainsi remboursé tout seul, et un prix modifié s'applique aussitôt.
    /// </summary>
    public int Points => Math.Max(0, Level.SkillPoints - Owned.Sum(s => s.Cost));

    public LevelState Level => levels.StateOf(progress.Experience);

    /// <summary>Le héros avec tous ses bonus : c'est lui qui part dans le donjon.</summary>
    public HeroData Hero => hero with
    {
        MaxHp = hero.MaxHp + Owned.Sum(s => s.MaxHp),
        Energy = hero.Energy + Owned.Sum(s => s.Energy),
        CardsPerTurn = hero.CardsPerTurn + Owned.Sum(s => s.CardsPerTurn),
        UnlockedCards = Owned.Select(s => s.Card).OfType<string>().ToList(),
    };

    public SkillState StateOf(SkillData skill)
    {
        if (IsOwned(skill)) return SkillState.Owned;
        if (!skill.Requires.All(progress.Skills.Contains)) return SkillState.Locked;
        return skill.Cost > Points ? SkillState.TooExpensive : SkillState.Available;
    }

    /// <summary>Achète un nœud. Renvoie faux, sans rien changer, s'il n'est pas achetable.</summary>
    public bool Buy(SkillData skill)
    {
        if (StateOf(skill) != SkillState.Available) return false;
        progress.Skills.Add(skill.Id);
        return true;
    }

    private bool IsOwned(SkillData skill) => progress.Skills.Contains(skill.Id);

    public void Reset()
    {
        progress.Skills.Clear();
    }
}
