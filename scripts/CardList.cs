using Deckbuilder.Core;
using Godot;

namespace Deckbuilder;

/// <summary>Un panneau qui montre des cartes en grille : une pile pendant un combat, ou le deck sur la carte.</summary>
public partial class CardList : PanelContainer
{
    [Export] public PackedScene CardScene { get; set; } = null!;

    /// <summary>Les icônes qui ouvrent la liste. Elles gèrent leur propre clic : il ne doit pas la fermer ici.</summary>
    public IReadOnlyList<Control> Openers { get; set; } = [];

    /// <param name="owner">Les nombres écrits sur les cartes dépendent de lui : sa Force, par exemple.</param>
    public void ShowCards(IEnumerable<Card> cards, Creature owner)
    {
        var grid = GetNode<Container>("%Grid");
        foreach (var child in grid.GetChildren()) child.QueueFree();

        foreach (var card in cards.OrderBy(card => card.Data.Name, StringComparer.Ordinal))
        {
            var view = CardScene.Instantiate<CardView>();
            grid.AddChild(view); // Avant Setup : _Ready doit avoir eu lieu.
            view.Setup(card, owner);
            view.MouseFilter = MouseFilterEnum.Pass; // Laisse passer la molette.
        }
        Show();
    }

    /// <summary>Un clic en dehors ferme la liste. Un enfant reçoit _Input avant l'écran qui le contient.</summary>
    public override void _Input(InputEvent @event)
    {
        if (!Visible || @event is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } click) return;
        if (Openers.Append(this).Any(control => control.GetGlobalRect().HasPoint(click.Position))) return;

        Hide();
        GetViewport().SetInputAsHandled(); // Le clic ne fait que fermer : l'écran derrière ne le reçoit pas.
    }
}
