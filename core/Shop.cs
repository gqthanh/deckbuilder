namespace Deckbuilder.Core;

/// <summary>Ce que vend un marchand, et à quel prix. Le contenu de « shop » dans setup.json.</summary>
public sealed record ShopRules
{
    /// <summary>Le nombre de cartes en vente.</summary>
    public required int Cards { get; init; }

    /// <summary>Le nombre de reliques en vente. Leurs chances sont dans « relicOdds », comme pour les autres sources.</summary>
    public required int Relics { get; init; }

    public required IReadOnlyDictionary<Rarity, int> CardPrices { get; init; }
    public required IReadOnlyDictionary<Rarity, int> RelicPrices { get; init; }
    
    /// <summary>Le prix pour retirer une carte du deck.</summary>
    public required int RemovalPrice { get; init; }
    
    /// <summary>Ce que chaque retrait déjà acheté ajoute au prix du suivant.</summary>
    public int RemovalPriceGrowth { get; init; }
}

/// <summary>
/// Un article sur l'étal. Le cousin de RunEffect : chaque sorte d'article sait se donner à la
/// partie, donc Run.Buy n'a pas besoin de savoir ce qu'il vend.
/// </summary>
public abstract class ShopItem(int price)
{
    public int Price { get; } = price;

    public bool IsSold { get; internal set; }
    
    /// <summary>Vrai si le joueur doit désigner une carte de son deck avant de payer.</summary>
    public virtual bool NeedsCard => false;

    internal virtual bool CanGiveTo(Run run) => true;

    internal abstract void GiveTo(Run run);
}

public sealed class CardItem(CardData card, int price) : ShopItem(price)
{
    public CardData Card { get; } = card;

    internal override void GiveTo(Run run) => run.AddCard(Card);
}

public sealed class RelicItem(RelicData relic, int price) : ShopItem(price)
{
    public RelicData Relic { get; } = relic;

    internal override void GiveTo(Run run) => run.AddRelic(Relic);
}

/// <summary>Un service : retire du deck la carte désignée.</summary>
public sealed class RemovalItem(int price) : ShopItem(price)
{
    public override bool NeedsCard => true;

    internal override bool CanGiveTo(Run run) => run.CanRemoveCard;

    internal override void GiveTo(Run run)
    {
        run.RemoveChosenCard();
        run.RaiseRemovalPrice();
    }
    
}
