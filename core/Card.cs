namespace Deckbuilder.Core;

/// <summary>
/// Un exemplaire précis d'une carte. Classe et non record : deux « Frappe » du deck
/// partagent les mêmes données mais sont deux objets distincts.
/// </summary>
public sealed class Card(CardData data)
{
    public CardData Data { get; } = data;
}
