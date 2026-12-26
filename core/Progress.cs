using System.Text.Json;
using System.Text.Json.Serialization;

namespace Deckbuilder.Core;

/// <summary>Ce qu'un héros garde d'une partie à l'autre.</summary>
public sealed class HeroProgress
{
    /// <summary>Toute l'expérience gagnée depuis le début. Le niveau et les points s'en déduisent.</summary>
    public int Experience { get; set; }

    /// <summary>
    /// Les points de l'ancien système, lus dans une sauvegarde d'avant les niveaux.
    /// Une fois convertis ils valent 0, et une valeur nulle n'est pas réécrite.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Earned { get; set; }

    /// <summary>Les identifiants des nœuds achetés.</summary>
    public List<string> Skills { get; init; } = [];
    
    /// <summary>L'identifiant de l'équipement porté à chaque place.</summary>
    public Dictionary<EquipmentSlot, string> Equipment { get; init; } = [];
    
    /// <summary>Les identifiants des difficultés déjà gagnées.</summary>
    public List<string> Won { get; init; } = [];

    /// <summary>Retient une victoire. La seconde sur la même difficulté ne change rien.</summary>
    public void Win(string difficultyId)
    {
        if (!Won.Contains(difficultyId)) Won.Add(difficultyId);
    }
}

/// <summary>
/// La sauvegarde entre les parties. Core sait la transformer en texte et la relire ;
/// l'endroit où ce texte est rangé regarde Godot (voir Game.cs).
/// </summary>
public sealed class Progress
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        WriteIndented = true,
    };

    public Dictionary<HeroClass, HeroProgress> Heroes { get; init; } = [];

    /// <summary>La progression d'une classe, créée vide à la première demande.</summary>
    public HeroProgress Of(HeroClass heroClass)
    {
        if (!Heroes.TryGetValue(heroClass, out var progress))
            Heroes[heroClass] = progress = new HeroProgress();
        return progress;
    }
    
    /// <summary>Un ancien point devient un niveau : personne ne perd ce qu'il avait acheté.</summary>
    public void ConvertOldPoints(LevelCurve levels)
    {
        foreach (var hero in Heroes.Values.Where(h => h.Earned > 0))
        {
            hero.Experience += levels.TotalFor(Math.Min(hero.Earned + 1, levels.Max));
            hero.Earned = 0;
        }
    }

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    /// <exception cref="JsonException">Le texte n'est pas une sauvegarde lisible.</exception>
    public static Progress Parse(string json) =>
        JsonSerializer.Deserialize<Progress>(json, Options) ?? throw new JsonException("La sauvegarde est vide.");
}
