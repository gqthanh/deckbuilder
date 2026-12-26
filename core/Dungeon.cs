namespace Deckbuilder.Core;

/// <summary>La recette d'un étage, telle qu'elle est écrite dans setup.json. Le hasard fait le reste.</summary>
public sealed record FloorData
{
    public required int MinRooms { get; init; }
    public required int MaxRooms { get; init; }

    /// <summary>Le poids de chaque type de salle : à 3 contre 1, un combat sort trois fois plus souvent.</summary>
    public required IReadOnlyDictionary<RoomType, int> Types { get; init; }

    /// <summary>Un type présent à coup sûr dans l'étage. Absent : tout est tiré au hasard.</summary>
    public RoomType? Always { get; init; }

    /// <summary>Les groupes d'ennemis possibles à cet étage.</summary>
    public required IReadOnlyList<IReadOnlyList<string>> Encounters { get; init; }
}

/// <summary>La recette d'un lieu : les étages dans l'ordre, puis le boss.</summary>
public sealed record PlaceData
{
    /// <summary>Aussi le nom de son décor : « forest » cherche decor/forest.tscn.</summary>
    public required string Id { get; init; }
    public required string Name { get; init; }

    public required IReadOnlyList<FloorData> Floors { get; init; }

    /// <summary>Les ennemis du dernier étage, qui s'ajoute après les autres.</summary>
    public required IReadOnlyList<string> Boss { get; init; }
}

/// <summary>
/// Fabrique une carte à partir de la recette. Elle a la même forme qu'une carte écrite à la
/// main : ni Run ni MapScreen ne voient la différence.
/// </summary>
public static class MapGenerator
{
    public static IReadOnlyList<IReadOnlyList<RoomData>> Create(PlaceData place, Random random)
    {
        var floors = place.Floors.Select(floor => CreateRooms(floor, random)).ToList();
        floors.Add([new RoomData { Type = RoomType.Boss, Enemies = place.Boss }]);

        // Les chemins viennent en second : il faut connaître les salles de l'étage suivant.
        for (var floor = 0; floor < floors.Count - 1; floor++)
            Connect(floors[floor], floors[floor + 1].Count, random);
        return floors;
    }

    // ---- Les salles -------------------------------------------------------------------

    private static List<RoomData> CreateRooms(FloorData floor, Random random)
    {
        var types = DrawTypes(floor, random);

        // Mélangés puis pris dans l'ordre : pas deux fois le même combat tant qu'il en reste d'autres.
        var encounters = floor.Encounters.ToArray();
        random.Shuffle(encounters);
        var fights = 0;

        return types.Select(type => new RoomData
        {
            Type = type,
            Enemies = type == RoomType.Combat ? encounters[fights++ % encounters.Length] : [],
        }).ToList();
    }

    private static RoomType[] DrawTypes(FloorData floor, Random random)
    {
        var weights = floor.Types.ToDictionary();
        var types = new RoomType[random.Next(floor.MinRooms, floor.MaxRooms + 1)]; // La borne haute est exclue.
        for (var i = 0; i < types.Length; i++)
        {
            types[i] = i == 0 && floor.Always is { } always ? always : DrawType(weights, random);

            // Seuls les combats peuvent se répéter : un étage n'a jamais deux repos.
            if (types[i] != RoomType.Combat) weights.Remove(types[i]);
        }
        random.Shuffle(types); // Sinon, le type garanti serait toujours en haut.
        return types;
    }

    /// <summary>Le même tirage que celui des raretés : on avance d'un poids à l'autre.</summary>
    private static RoomType DrawType(Dictionary<RoomType, int> weights, Random random)
    {
        var roll = random.Next(weights.Values.Sum());
        foreach (var (type, weight) in weights)
        {
            roll -= weight;
            if (roll < 0) return type;
        }
        throw new InvalidOperationException("Aucun type de salle disponible.");
    }

    // ---- Les chemins ------------------------------------------------------------------

    /// <summary>
    /// Relie un étage au suivant. On part des deux salles du haut et on descend jusqu'aux deux
    /// du bas, d'une salle à gauche, à droite, ou des deux côtés à la fois. Chaque pas ajoute un
    /// chemin. Comme on ne remonte jamais, aucune salle n'est oubliée et rien ne se croise.
    /// </summary>
    private static void Connect(List<RoomData> rooms, int nextCount, Random random)
    {
        var paths = rooms.Select(_ => new List<int>()).ToList();
        int left = 0, right = 0;
        paths[0].Add(0);

        while (left < rooms.Count - 1 || right < nextCount - 1)
        {
            if (left == rooms.Count - 1) right++;
            else if (right == nextCount - 1) left++;
            else
            {
                var step = random.Next(3);
                if (step != 0) left++;
                if (step != 1) right++;
            }
            paths[left].Add(right);
        }

        for (var i = 0; i < rooms.Count; i++) rooms[i] = rooms[i] with { Next = paths[i] };
    }
}
