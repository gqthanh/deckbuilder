namespace Deckbuilder.Core;

/// <summary>Une place sur le héros : un seul équipement à la fois dans chacune.</summary>
public enum EquipmentSlot { Weapon, Armor, Trinket }

public static class EquipmentText
{
    public static string Name(this EquipmentSlot slot) => slot switch
    {
        EquipmentSlot.Weapon => "Arme",
        EquipmentSlot.Armor => "Armure",
        EquipmentSlot.Trinket => "Bijou",
        _ => slot.ToString(),
    };
}

/// <summary>Un équipement, tel qu'il est écrit dans equipment.json. Un bonus absent vaut 0.</summary>
public sealed record EquipmentData
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Icon { get; init; }
    public required EquipmentSlot Slot { get; init; }

    /// <summary>Le niveau à atteindre pour le porter.</summary>
    public required int Level { get; init; }

    /// <summary>La seule classe qui peut le porter. Absente : toutes.</summary>
    public HeroClass? Class { get; init; }

    // ---- Ce que l'équipement apporte ----

    public int MaxHp { get; init; }
    public int Energy { get; init; }
    public int CardsPerTurn { get; init; }
    
    /// <summary>L'expérience en plus à la fin de la partie, en pourcentage.</summary>
    public int ExperiencePercent { get; init; }

    /// <summary>Joués au début de chaque combat. Ce sont les mêmes briques que sur les cartes.</summary>
    public IReadOnlyList<Effect> StartEffects { get; init; } = [];

    public string Describe(Creature wearer)
    {
        var lines = new List<string>();
        if (MaxHp > 0) lines.Add($"+{MaxHp} PV maximum");
        if (Energy > 0) lines.Add($"+{Energy} énergie par tour");
        if (CardsPerTurn > 0) lines.Add($"+{CardsPerTurn} carte piochée par tour");
        if (StartEffects.Count > 0) lines.Add("Début du combat : " + string.Join(" ", StartEffects.Select(e => e.Describe(wearer))));
        if (ExperiencePercent > 0) lines.Add($"+{ExperiencePercent} % d'expérience");
        return string.Join("\n", lines);
    }
}

public enum EquipmentState
{
    /// <summary>Porté en ce moment.</summary>
    Worn,
    /// <summary>Le niveau suffit : un clic le met.</summary>
    Available,
    /// <summary>Le héros n'a pas encore le niveau.</summary>
    LevelTooLow,
}

/// <summary>Le cousin de SkillTree : les équipements viennent de equipment.json, ce qui est porté de la sauvegarde.</summary>
public sealed class Loadout(HeroData hero, HeroProgress progress, GameData data)
{
    public LevelState Level => data.Setup.Levels.StateOf(progress.Experience);

    /// <summary>Les places vides que le joueur pourrait remplir tout de suite.</summary>
    public int FreeSlots => Enum.GetValues<EquipmentSlot>().Count(slot =>
        Items.Any(item => item.Slot == slot && StateOf(item) == EquipmentState.Available) &&
        !Worn.Any(item => item.Slot == slot));

    /// <summary>Tout ce que cette classe pourra porter un jour, du plus simple au plus puissant.</summary>
    public IReadOnlyList<EquipmentData> Items { get; } = data.Equipment.Values
        .Where(item => item.Class is null || item.Class == hero.Class)
        .OrderBy(item => item.Level)
        .ToList();

    private IEnumerable<EquipmentData> Worn => Items.Where(item => StateOf(item) == EquipmentState.Worn);

    /// <summary>Le héros avec ses équipements en plus : c'est lui qui part dans le donjon.</summary>
    public HeroData Hero => hero with
    {
        MaxHp = hero.MaxHp + Worn.Sum(item => item.MaxHp),
        Energy = hero.Energy + Worn.Sum(item => item.Energy),
        CardsPerTurn = hero.CardsPerTurn + Worn.Sum(item => item.CardsPerTurn),
        StartEffects = Worn.SelectMany(item => item.StartEffects).ToList(),
        ExperiencePercent = Worn.Sum(item => item.ExperiencePercent),
    };

    /// <summary>
    /// Le niveau passe avant la sauvegarde : si tu relèves le niveau d'un objet dans le JSON,
    /// un héros trop faible ne le porte plus, sans rien perdre d'autre.
    /// </summary>
    public EquipmentState StateOf(EquipmentData item)
    {
        if (item.Level > Level.Level) return EquipmentState.LevelTooLow;
        return progress.Equipment.GetValueOrDefault(item.Slot) == item.Id ? EquipmentState.Worn : EquipmentState.Available;
    }

    /// <summary>Met l'équipement à la place de l'ancien, ou l'enlève s'il est déjà porté.</summary>
    public bool Toggle(EquipmentData item)
    {
        switch (StateOf(item))
        {
            case EquipmentState.LevelTooLow: return false;
            case EquipmentState.Worn: progress.Equipment.Remove(item.Slot); break;
            default: progress.Equipment[item.Slot] = item.Id; break;
        }
        return true;
    }

    /// <summary>Ce que ce gain d'expérience vient de rendre portable.</summary>
    public IReadOnlyList<EquipmentData> UnlockedBy(ExperienceGain gain)
    {
        var (before, after) = (data.Setup.Levels.StateOf(gain.Before).Level, data.Setup.Levels.StateOf(gain.After).Level);
        return Items.Where(item => item.Level > before && item.Level <= after).ToList();
    }
}
