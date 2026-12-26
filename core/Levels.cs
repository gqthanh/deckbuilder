namespace Deckbuilder.Core;

/// <summary>Ce que rapporte une partie, une fois finie. Le contenu de « experience » dans setup.json.</summary>
public sealed record ExperienceRules
{
    /// <summary>Pour toute partie menée jusqu'au bout, même perdue au premier combat.</summary>
    public int PerRun { get; init; } = 20;

    /// <summary>En plus, pour chaque étage franchi.</summary>
    public int PerFloor { get; init; } = 10;

    /// <summary>En plus, pour chaque boss vaincu, si le héros rentre vivant.</summary>
    public int Victory { get; init; } = 60;
}

/// <summary>Le prix de chaque niveau. Le contenu de « levels » dans setup.json.</summary>
public sealed record LevelCurve
{
    public int Max { get; init; } = 20;

    /// <summary>L'expérience à gagner pour passer du niveau 1 au niveau 2.</summary>
    public int First { get; init; } = 40;

    /// <summary>Ce que chaque niveau demande de plus que le précédent.</summary>
    public int Growth { get; init; } = 5;

    /// <summary>L'expérience pour quitter ce niveau.</summary>
    public int CostOf(int level) => First + Growth * (level - 1);

    /// <summary>L'expérience totale pour atteindre ce niveau en partant de zéro.</summary>
    public int TotalFor(int level) => Enumerable.Range(1, level - 1).Sum(CostOf);

    /// <summary>
    /// Le niveau se calcule toujours à partir de l'expérience totale : c'est la seule valeur
    /// enregistrée, donc les deux ne peuvent pas se contredire.
    /// </summary>
    public LevelState StateOf(int experience)
    {
        var level = 1;
        while (level < Max && experience >= CostOf(level))
        {
            experience -= CostOf(level);
            level++;
        }
        // Au niveau maximum, il n'y a plus rien à remplir.
        return level == Max ? new LevelState(level, 0, 0) : new LevelState(level, experience, CostOf(level));
    }
}

/// <summary>Ce qu'affiche la barre : le niveau, et l'avancée vers le suivant.</summary>
/// <param name="Needed">L'expérience demandée par ce niveau. 0 au niveau maximum.</param>
public sealed record LevelState(int Level, int Experience, int Needed)
{
    public bool IsMax => Needed == 0;

    /// <summary>Un point de compétence par augmentation : le niveau 1 n'en donne pas.</summary>
    public int SkillPoints => Level - 1;
}

/// <summary>L'effet d'une partie sur l'expérience totale d'un héros.</summary>
public sealed record ExperienceGain(int Before, int After)
{
    public int Amount => After - Before;
}
