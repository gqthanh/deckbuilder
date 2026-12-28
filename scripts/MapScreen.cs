using Deckbuilder.Core;
using Godot;

namespace Deckbuilder;

/// <summary>
/// La carte du donjon : une colonne par étage, le boss à droite. Comme pour le combat, l'écran
/// ne décide de rien : il dessine l'état de Run et lui transmet la salle cliquée.
/// </summary>
public partial class MapScreen : Control
{
    private static readonly Vector2 RoomSize = new(104, 76);
    private static readonly Color Reachable = new("ffe0a8");
    private static readonly Color Visited = new("8fc4d8");
    private static readonly Color Faded = new(1, 1, 1, 0.35f);

    private Control _rooms = null!;
    private Label _message = null!;
    private CardList _deckList = null!;
    
    public override void _Ready()
    {
        _rooms = GetNode<Control>("%Rooms");
        _message = GetNode<Label>("%Message");
        
        if (Game.Run is null)
        {
            // Pas de partie sans héros.
            GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, "res://scenes/HeroSelect.tscn");
            return;
        }

        _deckList = GetNode<CardList>("%DeckList");
        var deckIcon = GetNode<Control>("%DeckIcon");
        deckIcon.GuiInput += ToggleDeck;
        _deckList.Openers = [deckIcon];
        
        Decors.Show(this, Game.Run.Place);
        GetNode<Label>("Title").Text = Game.Run.Place.Name;
        _message.Text = $"{Game.Run.Difficulty.Name}, lieu {Game.Run.PlaceIndex + 1} sur {Game.Run.Difficulty.Places}. Choisis ta prochaine salle.";
        
        ShowMap(Game.Run!);
    }

    /// <summary>Efface tout et redessine : la carte est petite, c'est plus simple que de la mettre à jour.</summary>
    private void ShowMap(Run run)
    {
        Game.SaveRun(); // La carte se redessine chaque fois que la partie avance : c'est le bon moment.
        GetNode<Label>("%Hp").Text = $"{run.Hp} / {run.Hero.MaxHp}";
        GetNode<Label>("%Gold").Text = run.Gold.ToString();
        GetNode<Label>("%Deck").Text = run.Deck.Count.ToString();
        GetNode<RelicBar>("%Relics").ShowRelics(run);
        foreach (var child in _rooms.GetChildren()) child.QueueFree();

        // Les chemins d'abord : les salles, ajoutées après, passent devant.
        for (var floor = 0; floor < run.Map.Count - 1; floor++)
            for (var room = 0; room < run.Map[floor].Count; room++)
                foreach (var next in run.Map[floor][room].Next)
                    AddPath(run, floor, room, next);

        for (var floor = 0; floor < run.Map.Count; floor++)
            for (var room = 0; room < run.Map[floor].Count; room++)
                AddRoom(run, floor, room);
    }

    private void AddPath(Run run, int floor, int from, int to)
    {
        var walked = IsVisited(run, floor, from) && IsVisited(run, floor + 1, to);
        var open = floor == run.Floor - 1 && IsVisited(run, floor, from) && run.AvailableRooms.Contains(to);
        _rooms.AddChild(new Line2D
        {
            Points = [Center(run, floor, from), Center(run, floor + 1, to)],
            Width = walked || open ? 5 : 3,
            DefaultColor = walked ? Visited : open ? Reachable : Faded,
            Antialiased = true,
        });
    }

    private void AddRoom(Run run, int floor, int index)
    {
        var room = run.Map[floor][index];
        var reachable = floor == run.Floor && run.AvailableRooms.Contains(index);
        var canReturn = run.CurrentShop is not null && floor == run.Floor - 1 && IsVisited(run, floor, index);
        var (icon, tooltip) = room.Type switch
        {
            RoomType.Rest => ("campfire", $"Repos : rend {run.RestHeal} PV."),
            RoomType.Event => ("uncertainty", "Événement : tu ne sauras qu'en entrant."),
            RoomType.Treasure => ("open-treasure-chest", "Trésor : une carte rare ou mieux, et une relique."),
            RoomType.Elite => ("horned-helm", $"Élite : {EnemyNames(run, room)}. Un combat dur, une relique au bout."),
            RoomType.Merchant => ("shop", "Marchand : des cartes et des reliques contre ton or."),
            RoomType.Boss => ("crowned-skull", $"Boss : {EnemyNames(run, room)}"),
            _ => ("crossed-swords", $"Combat : {EnemyNames(run, room)}"),
        };

        var button = new Button
        {
            Icon = Icons.Load(icon),
            ExpandIcon = true,
            IconAlignment = HorizontalAlignment.Center,
            TooltipText = tooltip,
            Disabled = !reachable && !canReturn,
            FocusMode = FocusModeEnum.None,
            Size = RoomSize,
            Position = Center(run, floor, index) - RoomSize / 2,
        };
        // Un bouton désactivé a sa propre couleur d'icône : on y montre le chemin déjà fait.
        button.AddThemeColorOverride("icon_normal_color", Reachable);
        button.AddThemeColorOverride("icon_disabled_color", IsVisited(run, floor, index) ? Visited : Faded);
        button.Pressed += () =>
        {
            if (canReturn) GetTree().ChangeSceneToFile("res://scenes/Merchant.tscn");
            else Enter(run, index);
        };
        _rooms.AddChild(button);
        if (reachable) Pulse(button);
    }

    private void Enter(Run run, int room)
    {
        var hpBefore = run.Hp;
        Game.SaveRun(entering: room);
        run.Enter(room);

        switch (run.CurrentRoom!.Type)
        {
            case RoomType.Rest:
                _message.Text = $"Tu te reposes près du feu : +{run.Hp - hpBefore} PV.";
                ShowMap(run);
                break;
            
            case RoomType.Treasure:
                _message.Text = $"Dans le coffre, tu trouves la carte : {run.Deck[^1].Name}.";
                if (run.FoundRelic is { } relic)
                    _message.Text += $"\nEt une relique : {relic.Name}. {relic.Describe(new Player(run.Hero))}";
                if (run.FoundGold > 0) _message.Text += $"\nTu ramasses aussi {run.FoundGold} pièces d'or.";
                ShowMap(run);
                break;
            
            case RoomType.Merchant:
                GetTree().ChangeSceneToFile("res://scenes/Merchant.tscn");
                break;
            
            case RoomType.Event:
                GetTree().ChangeSceneToFile("res://scenes/Event.tscn");
                break;

            default:
                GetTree().ChangeSceneToFile("res://scenes/Combat.tscn");
                break;
        }
    }
    
    /// <summary>Un clic sur l'icône ouvre la liste du deck, un second la referme.</summary>
    private void ToggleDeck(InputEvent @event)
    {
        if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }) return;

        if (_deckList.Visible)
        {
            _deckList.Hide();
            return;
        }
        // Hors combat, le deck n'est fait que de données : on fabrique des cartes et un héros neufs, juste pour l'affichage.
        var run = Game.Run!;
        _deckList.ShowCards(run.Deck.Select(data => new Card(data)), new Player(run.Hero));
    }

    // ---- Petits utilitaires -----------------------------------------------------------

    private static bool IsVisited(Run run, int floor, int room) => floor < run.Floor && run.Path[floor] == room;

    private static string EnemyNames(Run run, RoomData room) =>
        string.Join(", ", room.Enemies.Select(run.EnemyName));

    /// <summary>Répartit les étages en largeur et les salles d'un étage en hauteur.</summary>
    private Vector2 Center(Run run, int floor, int room) => new(
        _rooms.Size.X * (floor + 0.5f) / run.Map.Count,
        _rooms.Size.Y * (room + 0.5f) / run.Map[floor].Count);

    private static void Pulse(Control control)
    {
        control.PivotOffset = control.Size / 2;
        // Le tween appartient au bouton : il s'arrête avec lui.
        var tween = control.CreateTween().SetLoops().SetTrans(Tween.TransitionType.Sine);
        tween.TweenProperty(control, "scale", Vector2.One * 1.07f, 0.7);
        tween.TweenProperty(control, "scale", Vector2.One, 0.7);
    }
}
