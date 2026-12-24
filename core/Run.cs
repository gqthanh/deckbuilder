namespace Deckbuilder.Core;

/// <summary>
/// Une partie : une suite de combats joués avec un deck qui grandit. Un Combat oublie tout
/// à la fin ; ce qui doit durer d'un combat à l'autre vit ici.
/// </summary>
public sealed class Run(GameData data, int seed)
{
    private readonly Random _random = new(seed);
    private readonly List<CardData> _deck = data.StartingDeck.ToList();

    public IReadOnlyList<CardData> Deck => _deck;

    /// <summary>1 pour le premier combat.</summary>
    public int CombatNumber { get; private set; }

    public Combat NextCombat()
    {
        CombatNumber++;
        return data.CreateCombat(_deck, _random.Next());
    }

    public void AddCard(CardData card) => _deck.Add(card);

    /// <summary>Tire les cartes proposées après une victoire, toutes différentes.</summary>
    public IReadOnlyList<CardData> DrawRewards()
    {
        // Liste des cartes disponibles
        var pool = data.Cards.Values.Where(card => (card.Pools & data.Setup.Hero.Pools) != 0).ToList();
        var rewards = new List<CardData>();
        while (rewards.Count < data.Setup.RewardCards && pool.Count > 0)
        {
            // La rareté d'abord, puis une carte au hasard parmi celles de cette rareté.
            var rarity = DrawRarity(pool.Select(c => c.Rarity).Distinct().ToList());
            var candidates = pool.Where(c => c.Rarity == rarity).ToList();
            var card = candidates[_random.Next(candidates.Count)];
            pool.Remove(card);
            rewards.Add(card);
        }
        return rewards;
    }

    private Rarity DrawRarity(IReadOnlyList<Rarity> available)
    {
        var roll = _random.Next(available.Sum(Weight));
        foreach (var rarity in available)
        {
            roll -= Weight(rarity);
            if (roll < 0) return rarity;
        }
        throw new InvalidOperationException("Aucune rareté disponible.");
    }

    /// <summary>Les chances de chaque rareté : ici, 60 communes pour 5 légendaires.</summary>
    private static int Weight(Rarity rarity) => rarity switch
    {
        Rarity.Common => 60,
        Rarity.Rare => 25,
        Rarity.Epic => 10,
        _ => 5,
    };
}
