using Deckbuilder.Core;
using Godot;

namespace Deckbuilder;

/// <summary>
/// Le chef d'orchestre de l'écran de combat. Il transforme les gestes du joueur en appels
/// à Combat, puis rejoue à l'écran les événements que Combat a produits.
/// </summary>
public partial class CombatScreen : Control
{
    /// <summary>Au-delà de cette distance, un clic devient un glisser-déposer.</summary>
    private const float DragThreshold = 12;
    
    private const string MapScene = "res://scenes/Map.tscn";
    private const string HeroSelectScene = "res://scenes/HeroSelect.tscn";
    
    private enum PileListType {
        Draw,
        Discard,
        Exhaust
    }

    [Export] public PackedScene CreatureScene { get; set; } = null!;

    private readonly Dictionary<Creature, CreatureView> _views = [];
    private readonly Queue<CombatEvent> _pending = new();

    private Run _run = null!;
    
    private Combat _combat = null!;
    private HeroView _hero = null!;
    private HandView _hand = null!;
    private TargetArrow _arrow = null!;
    private Button _endTurn = null!;
    private Label _message = null!;
    private Label _energy = null!;
    private Control _drawPile = null!;
    private Control _discardPile = null!;
    private Control _exhaustPile = null!;
    private Tween? _messageTween;

    private bool _animating;
    private CardView? _selected;
    private Vector2 _grabPoint;

    private PileListType _currentPileList = PileListType.Draw;

    // ---- Mise en place ----------------------------------------------------------------

    public override void _Ready()
    {
        _hand = GetNode<HandView>("%Hand");
        _arrow = GetNode<TargetArrow>("%TargetArrow");
        _endTurn = GetNode<Button>("%EndTurnButton");
        _message = GetNode<Label>("%Message");
        _energy = GetNode<Label>("%EnergyText");
        _drawPile = GetNode<Control>("%DrawPile");
        _discardPile = GetNode<Control>("%DiscardPile");
        _exhaustPile = GetNode<Control>("%ExhaustPile");
        
        _hand.CardGrabbed += Select;
        _endTurn.Pressed += EndTurn;
        _discardPile.GuiInput += e => TogglePile(e, PileListType.Discard);
        _drawPile.GuiInput += e => TogglePile(e, PileListType.Draw);
        _exhaustPile.GuiInput += e => TogglePile(e, PileListType.Exhaust);
        
        // GetNode<Button>("%RestartButton").Pressed += () => GetTree().ReloadCurrentScene();
        GetNode<Button>("%RestartButton").Pressed += LeaveCombat;
        
        if (Game.Run is null)
        {
            // Le combat ne se lance que depuis la carte.
            GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, MapScene);
            return;
        }
        _run = Game.Run;
        StartCombat();
    }

    private void StartCombat()
    {
        _combat = _run.StartCombat();

        // var hero = GetNode<CreatureView>("%Hero");
        // hero.Setup(_combat.Player, _combat.Player.Data.Icon, new Color("f0b98a"));
        // _views[_combat.Player] = hero;
        _hero = HeroViews.AddTo(GetNode("%HeroSlot"), _combat.Player);
        _views[_combat.Player] = _hero;

        foreach (var enemy in _combat.Enemies)
        {
            var view = CreatureScene.Instantiate<CreatureView>();
            GetNode("%Enemies").AddChild(view);
            view.Setup(enemy, enemy.Data.Icon, new Color("b9a9b8"));
            _views[enemy] = view;
        }

        _combat.Happened += _pending.Enqueue;
        _combat.Start();
        PlayEvents();
    }

    // ---- Gestes du joueur ---------------------------------------------------------------

    /// <summary>_Input reçoit tout avant l'interface : on y suit la souris même hors de la carte.</summary>
    public override void _Input(InputEvent @event)
    {
        if (ClosePileOnOutsideClick(@event)) return;
        if (@event is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.E }) EndTurn();
        if (_selected is null)
        {
            // Retenu avant que la carte ne reçoive le clic, pour mesurer un éventuel glissement.
            if (@event is InputEventMouseButton { Pressed: true } press) _grabPoint = press.Position;
            return;
        }

        switch (@event)
        {
            case InputEventMouseMotion motion:
                Aim(motion.Position);
                break;

            // Deux façons de jouer : glisser-déposer, ou cliquer la carte puis la cible.
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } click:
                var isDrop = !click.Pressed && click.Position.DistanceTo(_grabPoint) > DragThreshold;
                if (isDrop || click.Pressed) DropSelected(click.Position);
                if (click.Pressed) GetViewport().SetInputAsHandled();
                break;

            case InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true }:
            case InputEventKey { Keycode: Key.Escape, Pressed: true }:
                Deselect();
                break;
        }
    }

    private void Select(CardView view)
    {
        if (_animating || _combat.Outcome != CombatOutcome.Ongoing) return;
        if (view.Card.Data.Cost > _combat.Energy)
        {
            Say("Pas assez d'énergie.");
            return;
        }

        _selected = view;
        view.SetLifted(true);
    }

    private void Aim(Vector2 mouse)
    {
        if (!_selected!.Card.Data.NeedsTarget)
        {
            _selected.Follow(mouse);
            return;
        }

        var target = EnemyAt(mouse);
        foreach (var view in _views.Values) view.Highlighted = view == target;
        _arrow.Point(_selected.ArrowOrigin, mouse, target is not null);
    }

    private void DropSelected(Vector2 mouse)
    {
        var card = _selected!.Card;
        var target = EnemyAt(mouse)?.Creature;
        var droppedOnHand = mouse.Y > _hand.GlobalPosition.Y;
        Deselect();

        if (droppedOnHand) return;
        if (_combat.PlayCard(card, card.Data.NeedsTarget ? target : null) == PlayCheck.TargetRequired)
            Say("Choisis un ennemi.");
        PlayEvents();
    }

    private void Deselect()
    {
        _selected?.SetLifted(false);
        _selected = null;
        _arrow.Hide();
        foreach (var view in _views.Values) view.Highlighted = false;
    }

    private void EndTurn()
    {
        if (_animating || _combat is null || _combat.Outcome != CombatOutcome.Ongoing) return;
        Deselect();
        _combat.EndTurn();
        PlayEvents();
    }

    private CreatureView? EnemyAt(Vector2 point) => _views.Values.FirstOrDefault(v =>
        v.Creature is Enemy { IsAlive: true } && v.GetGlobalRect().HasPoint(point));

    // ---- Affichage de ce qui s'est passé ------------------------------------------------

    /// <summary>
    /// Les règles ont déjà tout calculé ; ici, on le raconte. Chaque « await » rend la main à
    /// Godot, qui continue d'afficher des images pendant l'attente.
    /// </summary>
    private async void PlayEvents()
    {
        if (_animating) return;
        _animating = true;
        _endTurn.Disabled = true;

        while (_pending.TryDequeue(out var e)) await Play(e);

        _animating = false;
        Refresh();
    }

    private async Task Play(CombatEvent e)
    {
        switch (e)
        {
            case PlayerTurnStarted started:
                GetNode<Label>("%TurnLabel").Text = $"Tour {started.Turn}";
                break;

            case EnergyChanged changed:
                _energy.Text = $"{changed.Energy}/{_combat.Player.Data.Energy}";
                break;

            case PilesChanged piles:
                GetNode<Label>("%DrawCount").Text = piles.DrawCount.ToString();
                GetNode<Label>("%DiscardCount").Text = piles.DiscardCount.ToString();
                GetNode<Label>("%ExhaustCount").Text = piles.ExhaustCount.ToString();
                if (GetNode<Control>("%PileList").Visible) ShowPile(PileOf(_currentPileList).Pile);
                break;

            case DeckShuffled:
                Say("La défausse est remélangée.");
                break;

            case CardDrawn drawn:
                _hand.Add(drawn.Card, _combat.Player, _drawPile.GlobalPosition);
                await Wait(0.08);
                break;

            case CardPlayed played:
                if (played.Card.Data.LeavesCombat) _hand.Dissolve(played.Card);
                else _hand.Remove(played.Card, _discardPile.GlobalPosition);
                await ShowAttack(played.Card.Data);
                break;

            case HandDiscarded:
                _hand.Clear(_discardPile.GlobalPosition);
                await Wait(0.3);
                break;

            case EnemyActing acting:
                _views[acting.Enemy].HideIntent();
                Say($"{acting.Enemy.Name} : {acting.Move.Name}");
                await Wait(0.25);
                await _views[acting.Enemy].Lunge(-1);
                break;

            case AttackLanded hit:
                var hitView = _views[hit.Target];
                hitView.Show(hit.After);
                hitView.Flash(hit.HpLost > 0 ? Icons.Pain : Icons.Steel);
                hitView.FloatText(hit.HpLost > 0 ? $"-{hit.HpLost}" : "Paré", hit.HpLost > 0 ? Icons.Pain : Icons.Steel);
                await Wait(0.22);
                break;

            case BurnTicked burn:
                _views[burn.Target].Show(burn.After);
                _views[burn.Target].Flash(Icons.Ember);
                _views[burn.Target].FloatText($"-{burn.HpLost}", Icons.Ember);
                await Wait(0.35);
                break;

            case BlockChanged block:
                _views[block.Target].Show(block.After);
                if (block.Gained <= 0) break;
                _views[block.Target].FloatText($"+{block.Gained}", Icons.Steel);
                await Wait(0.2);
                break;

            case StatusChanged status:
                _views[status.Target].Show(status.After);
                if (status.Change <= 0) break;
                _views[status.Target].FloatText(status.Status.Name(), Icons.Of(status.Status).Color);
                await Wait(0.2);
                break;

            case CreatureDied died:
                await _views[died.Creature].Die();
                break;

            case CombatEnded ended:
                await Wait(0.4);
                GetNode<Control>("%PileList").Hide();
                if (!_run.IsOver)
                {
                    ShowRewards();
                    break;
                }
                var points = $"Points de compétence gagnés : {Game.FinishRun()}.";
                if (_run.IsWon) ShowOverlay("Donjon terminé", $"{_combat.Enemies[0].Name} est vaincu. Il te reste {_run.Hp} PV. {points}");
                else ShowOverlay("Défaite", $"Étage {_run.Floor}, tour {_combat.Turn}. {points}");
                // ShowOverlay(ended.Victory ? "Victoire" : "Défaite", ended.Victory
                //     ? $"Combat gagné en {_combat.Turn} tours, avec {_combat.Player.Hp} PV restants."
                //     : $"Tu as tenu {_combat.Turn} tours.");
                break;
        }
    }
    
    /// <summary>L'attaque du héros, si la carte en montre une. Rend la main à l'impact.</summary>
    private async Task ShowAttack(CardData card)
    {
        if (card.Type != CardType.Attack && !_hero.CastsSkills) return;

        // La file contient déjà tout ce que la carte vient de faire : on y lit qui elle touche.
        var targets = _pending
            .Select(e => e switch
            {
                AttackLanded hit => hit.Target,
                StatusChanged status => status.Target,
                _ => null,
            })
            .OfType<Enemy>().Distinct().Select(enemy => _views[enemy]).ToList();
        if (targets.Count == 0) return;

        await _hero.Attack(targets, ElementsOf(card));
    }
    
    /// <summary>Ce que la carte pose décide de l'effet : feu, glace, ou les deux.</summary>
    private static Elements ElementsOf(CardData card)
    {
        var elements = Elements.None;
        foreach (var effect in card.Effects)
            elements |= effect switch
            {
                StatusEffect { Status: Status.Burn } => Elements.Fire,
                StatusEffect { Status: Status.Frost } => Elements.Ice,
                ThermalShockEffect => Elements.Fire | Elements.Ice,
                ShatterEffect => Elements.Ice,
                _ => Elements.None,
            };
        return elements;
    }

    /// <summary>Remet tout l'écran d'accord avec l'état réel du combat.</summary>
    private void Refresh()
    {
        var ongoing = _combat.Outcome == CombatOutcome.Ongoing;
        _endTurn.Disabled = !ongoing;
        _hand.Refresh(_combat, ongoing);
        foreach (var enemy in _combat.Enemies.Where(e => e.IsAlive))
            _views[enemy].ShowIntent(enemy, _combat.Player);
    }
    
    /// <summary>L'écran de victoire : une carte à choisir, puis le combat suivant.</summary>
    private void ShowRewards()
    {
        ShowOverlay("Victoire", $"Étage {_run!.Floor} franchi avec {_run.Hp} PV. Choisis une carte pour ton deck.");
        GetNode<Button>("%RestartButton").Text = "Continuer sans carte";

        // Un héros neuf : les cartes affichent leurs valeurs de base, sans la Force du combat fini.
        var hero = new Player(_combat.Player.Data);
        var rewards = GetNode<Container>("%Rewards");
        foreach (var data in _run.DrawRewards())
        {
            var view = _hand.CardScene.Instantiate<CardView>();
            rewards.AddChild(view); // Avant Setup : _Ready doit avoir eu lieu.
            view.Setup(new Card(data), hero);
            view.Grabbed += ChooseReward;
        }
        rewards.Show();
    }

    private void ChooseReward(CardView view)
    {
        _run!.AddCard(view.Card.Data);
        LeaveCombat();
    }

    /// <summary>Après une victoire, la partie continue. Sinon, on choisit un nouveau héros.</summary>
    private void LeaveCombat()
    {
        GetTree().ChangeSceneToFile(_run.IsOver ? HeroSelectScene : MapScene);
    }

    private void ShowOverlay(string title, string text)
    {
        GetNode<Label>("%OverlayTitle").Text = title;
        GetNode<Label>("%OverlayText").Text = text;
        GetNode<Control>("%Overlay").Show();
    }

    private void Say(string text)
    {
        _message.Text = text;
        _message.Modulate = Colors.White;
        _messageTween?.Kill();
        _messageTween = CreateTween();
        _messageTween.TweenProperty(_message, "modulate:a", 0f, 0.4).SetDelay(1.4);
    }

    private SignalAwaiter Wait(double seconds) =>
        ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
    
    private void TogglePile(InputEvent @event, PileListType type)
    {
        if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }) return;

        var list = GetNode<Control>("%PileList");
        var closing = list.Visible && _currentPileList == type;
        list.Hide();
        if (closing) return;

        var (pile, emptyMessage) = PileOf(type);
        if (pile.Count == 0)
        {
            Say(emptyMessage);
            return;
        }

        _currentPileList = type;
        ShowPile(pile);
        list.Show();
    }
    
    private void ShowPile(IEnumerable<Card> pile)
    {
        var grid = GetNode<Container>("%PileGrid");
        foreach (var child in grid.GetChildren()) child.QueueFree();

        foreach (var card in pile.OrderBy(card => card.Data.Name, StringComparer.Ordinal))
        {
            var view = _hand.CardScene.Instantiate<CardView>();
            grid.AddChild(view); // Avant Setup : _Ready doit avoir eu lieu.
            view.Setup(card, _combat.Player);
            view.MouseFilter = MouseFilterEnum.Pass; // Laisse passer la molette.
        }
    }

    private (IReadOnlyList<Card> Pile, string EmptyMessage) PileOf(PileListType type) => type switch
    {
        PileListType.Draw => (_combat.DrawPile, "La pile de pioche est vide."),
        PileListType.Discard => (_combat.DiscardPile, "La pile de défausse est vide."),
        _ => (_combat.ExhaustPile, "La pile d'exil est vide."),
    };
    
    /// <summary>Ferme la liste si le clic tombe en dehors, et renvoie vrai dans ce cas.</summary>
    private bool ClosePileOnOutsideClick(InputEvent @event)
    {
        if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } click) return false;

        var list = GetNode<Control>("%PileList");
        if (!list.Visible) return false;

        // Les icônes des piles gèrent déjà leur propre clic : fermer, ou passer à une autre pile.
        Control[] keepOpen = [list, _drawPile, _discardPile, _exhaustPile];
        if (keepOpen.Any(control => control.GetGlobalRect().HasPoint(click.Position))) return false;

        list.Hide();
        GetViewport().SetInputAsHandled(); // Le clic ne fait que fermer : il ne prend pas la carte dessous.
        return true;
    }
}
