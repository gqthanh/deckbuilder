namespace Deckbuilder.Core;

public static class RandomExtensions
{
    /// <summary>
    /// Tire une clé selon son poids : on lance un dé aussi grand que la somme, puis on avance
    /// d'un poids à l'autre. À 3 contre 1, la première sort trois fois plus souvent.
    /// </summary>
    internal static T Draw<T>(this Random random, IReadOnlyDictionary<T, int> weights)
    {
        var roll = random.Next(weights.Values.Sum());
        foreach (var (key, weight) in weights)
        {
            roll -= weight;
            if (roll < 0) return key;
        }
        throw new InvalidOperationException("Il n'y a rien à tirer.");
    }
}
