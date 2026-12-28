namespace Deckbuilder.Core;

/// <summary>Une difficulté, telle qu'elle est écrite dans setup.json. Tout ce qui est absent ne change rien.</summary>
public sealed record DifficultyData
{
    public required string Id { get; init; }
    public required string Name { get; init; }

    /// <summary>Le niveau de héros à atteindre pour la choisir.</summary>
    public int Level { get; init; } = 1;

    /// <summary>Les PV en plus de chaque ennemi, en pourcentage.</summary>
    public int EnemyHpPercent { get; init; }

    /// <summary>Joués par chaque ennemi au début du combat. Les mêmes briques que pour un équipement.</summary>
    public IReadOnlyList<Effect> EnemyStartEffects { get; init; } = [];

    /// <summary>L'expérience en plus à la fin de la partie, en pourcentage.</summary>
    public int ExperiencePercent { get; init; }
    
    /// <summary>Ce que le repos rend en plus, ou en moins si c'est négatif, en points de pourcentage.</summary>
    public int RestHealPercent { get; init; }
    
    /// <summary>Les actions secrètes que les ennemis connaissent : toutes celles dont « secret » ne dépasse pas ce nombre.</summary>
    public int Secrets { get; init; }
    
    /// <summary>Le nombre de lieux à traverser pour aller au bout.</summary>
    public int Places { get; init; } = 1;

    public bool IsOpenTo(LevelState level) => level.Level >= Level;

    /// <summary>
    /// L'ennemi que ce combat utilisera. Comme pour l'arbre et l'équipement, « with » fabrique
    /// une copie : l'ennemi de enemies.json, partagé par toutes les parties, ne bouge pas.
    /// </summary>
    public EnemyData Harden(EnemyData enemy) => enemy with
    {
        MaxHp = Math.Max(1, enemy.MaxHp * (100 + EnemyHpPercent) / 100),
        StartEffects = [.. enemy.StartEffects, .. EnemyStartEffects],
        Moves = enemy.Moves.Where(move => move.Secret <= Secrets).ToList(),
        EnragedMoves = enemy.EnragedMoves.Where(move => move.Secret <= Secrets).ToList(),
    };

    /// <summary>Écrit à partir des nombres : le texte ne peut pas contredire la règle.</summary>
    /// <param name="enemy">Un ennemi au choix : la description d'un effet demande qui le lance.</param>
    public string Describe(Creature enemy)
    {
        var lines = new List<string>();
        if (EnemyHpPercent != 0) lines.Add($"PV des ennemis : {EnemyHpPercent:+0;-0} %");
        if (EnemyStartEffects.Count > 0) lines.Add("Au début du combat, chaque ennemi : " + string.Join(" ", EnemyStartEffects.Select(e => e.Describe(enemy))));
        if (ExperiencePercent != 0) lines.Add($"Expérience : {ExperiencePercent:+0;-0} %");
        if (RestHealPercent != 0) lines.Add($"PV rendus par un repos : {RestHealPercent:+0;-0} %");
        return lines.Count > 0 ? string.Join("\n", lines) : "Le donjon tel qu'il est.";
    }
}
