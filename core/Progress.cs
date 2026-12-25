using System.Text.Json;
using System.Text.Json.Serialization;

namespace Deckbuilder.Core;

/// <summary>Ce qu'un héros garde d'une partie à l'autre.</summary>
public sealed class HeroProgress
{
    /// <summary>Tous les points gagnés depuis le début, dépensés ou non.</summary>
    public int Earned { get; set; }

    /// <summary>Les identifiants des nœuds achetés.</summary>
    public List<string> Skills { get; init; } = [];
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

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    /// <exception cref="JsonException">Le texte n'est pas une sauvegarde lisible.</exception>
    public static Progress Parse(string json) =>
        JsonSerializer.Deserialize<Progress>(json, Options) ?? throw new JsonException("La sauvegarde est vide.");
}
