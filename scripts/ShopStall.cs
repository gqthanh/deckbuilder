using Deckbuilder.Core;
using Godot;

namespace Deckbuilder;

/// <summary>Une place sur l'étal : une carte ou une relique, et son prix dessous. Un clic sur l'article l'achète.</summary>
public partial class ShopStall : VBoxContainer
{
    /// <summary>Émis quand le joueur clique sur l'article.</summary>
    [Signal] public delegate void ChosenEventHandler();

    [Export] public PackedScene CardScene { get; set; } = null!;
    [Export] public PackedScene RelicScene { get; set; } = null!;

    private static readonly Color Dimmed = new(0.6f, 0.6f, 0.65f);

    private ShopItem _item = null!;
    private Control _view = null!;

    /// <summary>À appeler une fois le nœud ajouté à la scène.</summary>
    public void Setup(ShopItem item, Creature buyer)
    {
        _item = item;
        _view = item switch
        {
            CardItem card => ShowCard(card.Card, buyer),
            RelicItem relic => ShowRelic(relic.Relic, buyer),
            RemovalItem => ShowRemoval(),
            _ => throw new ArgumentException($"L'écran ne sait pas montrer {item.GetType().Name}."),
        };
    }

    /// <summary>À rappeler après chaque achat : l'or a baissé, donc d'autres articles sont devenus trop chers.</summary>
    public void Refresh(Run run)
    {
        var affordable = run.CanBuy(_item);
        var price = GetNode<Label>("%Price");
        price.Text = _item.IsSold ? "Vendu" : _item.Price.ToString();
        price.Modulate = affordable || _item.IsSold ? Colors.White : Icons.Pain;
        GetNode<Control>("%Coin").Visible = !_item.IsSold;

        // Transparent, et non caché : un nœud caché rendrait sa place, et tout l'étal bougerait.
        _view.Modulate = _item.IsSold ? Colors.Transparent : affordable ? Colors.White : Dimmed;
        if (_item.IsSold) _view.MouseFilter = MouseFilterEnum.Ignore;
    }

    private CardView ShowCard(CardData data, Creature buyer)
    {
        var view = CardScene.Instantiate<CardView>();
        GetNode("%Slot").AddChild(view); // Avant Setup : _Ready doit avoir eu lieu.
        view.Setup(new Card(data), buyer);
        view.Grabbed += _ => EmitSignal(SignalName.Chosen);
        return view;
    }

    private RelicChoice ShowRelic(RelicData data, Creature buyer)
    {
        var view = RelicScene.Instantiate<RelicChoice>();
        GetNode("%Slot").AddChild(view);
        view.Setup(data, buyer);
        view.Pressed += () => EmitSignal(SignalName.Chosen);
        return view;
    }
    
    
    private Button ShowRemoval()
    {
        var view = new Button
        {
            Text = "Retirer\nune carte\nde ton deck",
            CustomMinimumSize = new Vector2(156, 218), // La taille d'une carte.
            FocusMode = FocusModeEnum.None,
        };
        GetNode("%Slot").AddChild(view);
        view.Pressed += () => EmitSignal(SignalName.Chosen);
        return view;
    }
}
