using Deckbuilder.Core;
using Godot;

namespace Deckbuilder;

/// <summary>Le marchand. L'écran montre l'étal et transmet les clics ; Run décide si l'achat est possible.</summary>
public partial class MerchantScreen : Control
{
    private const string MapScene = "res://scenes/Map.tscn";

    [Export] public PackedScene StallScene { get; set; } = null!;

    private readonly List<ShopStall> _stalls = [];

    public override void _Ready()
    {
        if (Game.Run?.CurrentShop is not { } items)
        {
            // L'écran ne s'ouvre que depuis la carte.
            GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, MapScene);
            return;
        }

        var run = Game.Run;
        Decors.Show(this, run.Place);
        GetNode<Button>("%LeaveButton").Pressed += () => GetTree().ChangeSceneToFile(MapScene);

        var buyer = new Player(run.Hero); // Un héros neuf : les textes montrent les valeurs de base.
        foreach (var item in items)
        {
            var stall = StallScene.Instantiate<ShopStall>();
            GetNode(item switch { RelicItem => "%RelicStalls", RemovalItem => "%ServiceStalls", _ => "%CardStalls" }).AddChild(stall);
            stall.Setup(item, buyer);
            stall.Chosen += () => Buy(run, item);
            _stalls.Add(stall);
        }
        Refresh(run);
    }

    private void Buy(Run run, ShopItem item)
    {
        if (!run.CanBuy(item))
        {
            Say(run.Gold < item.Price ? $"Il te manque {item.Price - run.Gold} pièces d'or." : $"Ton deck est déjà au minimum : {Run.SmallestDeck} cartes.");
            return;
        }
        if (item.NeedsCard)
            GetNode<CardList>("%DeckList").ShowCards(run.Deck.Select(data => new Card(data)), new Player(run.Hero),
                "Quelle carte retirer ? Un clic à côté annule.", card => Pay(run, item, card));
        else Pay(run, item, null);
    }

    private void Pay(Run run, ShopItem item, CardData? card)
    {
        run.Buy(item, card);
        Say(card is null ? "Marché conclu !" : $"« {card.Name} » quitte ton deck. Il te reste {run.Deck.Count} cartes.");
        Refresh(run);
    }

    private void Refresh(Run run)
    {
        Game.SaveRun(); // Sinon, quitter ici rembourserait les achats.
        GetNode<Label>("%Hp").Text = $"{run.Hp} / {run.Hero.MaxHp}"; // Une relique peut ajouter des PV.
        GetNode<Label>("%Gold").Text = run.Gold.ToString();
        GetNode<RelicBar>("%Relics").ShowRelics(run);
        foreach (var stall in _stalls) stall.Refresh(run);
    }

    private void Say(string text) => GetNode<Label>("%Message").Text = text;
}
