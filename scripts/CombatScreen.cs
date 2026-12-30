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
	[Export] public PackedScene RelicChoiceScene { get; set; } = null!;

	private readonly Dictionary<Creature, CreatureView> _views = [];
	private readonly Queue<CombatEvent> _pending = new();

	private Run _run = null!;
	
	private Combat _combat = null!;
	private HeroView _hero = null!;
	private EnemyView? _attacker;
	private HandView _hand = null!;
	private TargetArrow _arrow = null!;
	private Button _endTurn = null!;
	private Label _message = null!;
	private Label _energy = null!;
	private Control _drawPile = null!;
	private Control _discardPile = null!;
	private Control _exhaustPile = null!;
	private CardList _pileList = null!;
	private RelicBar _relics = null!;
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
		_pileList = GetNode<CardList>("%PileList");
		_pileList.Openers = [_drawPile, _discardPile, _exhaustPile];
		_relics = GetNode<RelicBar>("%Relics");
		
		_hand.CardGrabbed += Select;
		_endTurn.Pressed += EndTurn;
		_discardPile.GuiInput += e => TogglePile(e, PileListType.Discard);
		_drawPile.GuiInput += e => TogglePile(e, PileListType.Draw);
		_exhaustPile.GuiInput += e => TogglePile(e, PileListType.Exhaust);
		
		GetNode<Button>("%RestartButton").Pressed += LeaveCombat;
		GetNode<Button>("%TravelButton").Pressed += Travel;
		GetNode<Button>("%GoHomeButton").Pressed += GoHome;
		
		if (Game.Run is null)
		{
			// Le combat ne se lance que depuis la carte.
			GetTree().CallDeferred(SceneTree.MethodName.ChangeSceneToFile, MapScene);
			return;
		}
		_run = Game.Run;
		Decors.Show(this, _run.Place);
		_relics.ShowRelics(_run);
		if (_run.NextPlace is { } next)
		{
			// Retour au choix qui suit un boss : le combat est derrière, il ne reste que le héros.
			HeroViews.AddTo(GetNode("%HeroSlot"), new Player(_run.Hero, _run.Hp)).EnterCombat();
			ShowCrossroads(next);
			return;
		}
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
		_hero.EnterCombat();
		_hero.SetGlow(false, 0);

		foreach (var enemy in _combat.Enemies)
			_views[enemy] = EnemyViews.AddTo(GetNode("%Enemies"), enemy, CreatureScene);

		_combat.Happened += e =>
		{
			if (e is CombatEnded && _run.NextPlace is not null) Game.SaveRun();
		};
		_combat.Happened += _pending.Enqueue;
		_combat.Start();
		PlayEvents();
	}

	// ---- Gestes du joueur ---------------------------------------------------------------

	/// <summary>_Input reçoit tout avant l'interface : on y suit la souris même hors de la carte.</summary>
	public override void _Input(InputEvent @event)
	{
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

			// Un clic sur un bouton est pour le bouton : on repose la carte au lieu de la jouer.
			case InputEventMouseButton { ButtonIndex: MouseButton.Left } when GetViewport().GuiGetHoveredControl() is BaseButton:
				Deselect();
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
				GetViewport().SetInputAsHandled(); // Échap a déjà servi : la pause ne doit pas s'ouvrir aussi.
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
		v.Creature is Enemy { IsAlive: true } && v.Contains(point));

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
				_attacker = null;
				break;

			case EnergyChanged changed:
				_energy.Text = $"{changed.Energy}/{_combat.Player.Data.Energy}";
				break;

			case PilesChanged piles:
				GetNode<Label>("%DrawCount").Text = piles.DrawCount.ToString();
				GetNode<Label>("%DiscardCount").Text = piles.DiscardCount.ToString();
				GetNode<Label>("%ExhaustCount").Text = piles.ExhaustCount.ToString();
				if (_pileList.Visible) _pileList.ShowCards(PileOf(_currentPileList).Pile, _combat.Player);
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
				_attacker = (EnemyView)_views[acting.Enemy];
				await _attacker.Act(acting.Move, _hero);
				break;

			case AttackLanded hit:
				if (hit.Target is Player && _attacker is not null) await _attacker.NextHit(_hero);
				var hitView = _views[hit.Target];
				hitView.Show(hit.After);
				hitView.Flash(hit.HpLost > 0 ? Icons.Pain : Icons.Steel);
				hitView.FloatText(hit.HpLost > 0 ? $"-{hit.HpLost}" : "Paré", hit.HpLost > 0 ? Icons.Pain : Icons.Steel);
				if (hit.HpLost > 0) hitView.Recoil(hit.HpLost);
				else hitView.Guard();
				await Wait(0.22);
				break;

			case BurnTicked burn:
				_views[burn.Target].Show(burn.After);
				_views[burn.Target].Flash(Icons.Ember);
				_views[burn.Target].FloatText($"-{burn.HpLost}", Icons.Ember);
				await Wait(0.35);
				break;
			
			case Healed heal:
				_views[heal.Target].Show(heal.After);
				_views[heal.Target].FloatText($"+{heal.Amount}", Icons.Heal);
				await Wait(0.2);
				break;

			case BlockChanged block:
				_views[block.Target].Show(block.After);
				if (block.Gained <= 0) break;
				_views[block.Target].FloatText($"+{block.Gained}", Icons.Steel);
				_views[block.Target].Guard();
				await Wait(0.2);
				break;

			case StatusChanged status:
				_views[status.Target].Show(status.After);
				if (status.Change <= 0) break;
				_views[status.Target].FloatText(status.Status.Name(), Icons.Of(status.Status).Color);
				await Wait(0.2);
				break;
			
			case RelicTicked tick:
				_relics.Tick(tick);
				if (tick.Acted) await Wait(0.15);
				break;

			case PassiveChanged passive:
				_relics.ShowPassive(passive.Active);
				if (passive.Passive is BerserkerPassive) _hero.SetGlow(passive.Active, 0.6f);
				if (!passive.Active) break;
				Say($"{passive.Passive.Name} !");
				await Wait(0.25);
				break;

			case CreatureDied died:
				_views[died.Creature].Die();
				await Wait(died.Creature is Player ? 0.8 : 0.3);
				break;

			case CombatEnded ended:
				await Wait(0.4);
				_pileList.Hide();
				
				if (_run.IsOver) await ShowEnd();
				else if (_run.NextPlace is not null) ShowCrossroads(_run.NextPlace);
				else ShowRewards($"Étage {_run.Floor} franchi avec {_run.Hp} PV.{FoundGoldText()}{FoundRelicText()}");
				break;
		}
	}
	
	/// <summary>L'attaque du héros, si la carte en montre une. Rend la main à l'impact.</summary>
	private async Task ShowAttack(CardData card)
	{
		if (card.Type == CardType.Power) _hero.Gather();
		if (card.Type != CardType.Attack && !_hero.CastsSkills) return;

		// La file contient déjà tout ce que la carte vient de faire : on y lit qui elle touche.
		var targets = _pending
			.TakeWhile(e => e is not RelicTicked { Relic.Data.Trigger: RelicTrigger.AttackPlayed or RelicTrigger.SkillPlayed })
			.TakeWhile(e => e is not PassiveChanged { Passive: ColdHeatPassive })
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
				StokeBurnEffect => Elements.Fire,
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
	
	/// <summary>La partie est finie, gagnée ou perdue : on enregistre, puis on montre ce qu'elle rapporte.</summary>
	private async Task ShowEnd()
	{
		var gain = Game.FinishRun();
		var earned = $"Expérience gagnée : {gain.Amount}.";
		if (_run.IsComplete) ShowOverlay("Victoire totale", $"{_combat.Enemies[0].Name} était le dernier boss. Il te reste {_run.Hp} PV. {earned}");
		else if (_run.IsWon) ShowOverlay("Retour au camp", $"Le voyage s'arrête ici. Il te reste {_run.Hp} PV. {earned}");
		else ShowOverlay("Défaite", $"{_run.Place.Name}, étage {_run.Floor}, tour {_combat.Turn}. {earned}");

		await ShowExperience(gain);
	}
	
	private string FoundGoldText() => _run.FoundGold > 0 ? $" Tu ramasses {_run.FoundGold} pièces d'or." : "";

	/// <summary>Ce que l'élite gardait. La barre, elle, montre la relique tout de suite.</summary>
	private string FoundRelicText()
	{
		if (_run.FoundRelic is not { } relic) return "";
		_relics.ShowRelics(_run);
		return $"\nRelique trouvée : {relic.Name}. {relic.Describe(new Player(_run.Hero))}\n";
	}
	
	/// <summary>Après un boss, s'il reste un lieu : continuer, ou s'arrêter là.</summary>
	private void ShowCrossroads(PlaceData next)
	{
		var boss = _run.EnemyName(_run.CurrentRoom!.Enemies[0]);
		ShowOverlay($"Boss vaincu : {boss}",
			$"{FoundGoldText()} Rentrer maintenant te rapporte {_run.ExperienceIf(alive: true)} d'expérience.\n".TrimStart() +
			$"Continuer te rend {_run.TravelHeal} PV, t'offre une relique de boss et peut rapporter plus. Mais si tu tombes en route, tu perds la prime des boss : il te restera au moins {_run.ExperienceIf(alive: false)}.");
		GetNode<Button>("%TravelButton").Text = $"Continuer : {next.Name}";
		GetNode<Control>("%Crossroads").Show();
		GetNode<Control>("%RestartButton").Hide();
	}

	private void Travel()
	{
		LeaveCrossroads();
		_run.Travel();

		var relics = _run.DrawBossRelics();
		if (relics.Count > 0) ShowBossRelics(relics);
		else ShowTravelRewards();
	}

	/// <summary>Le trésor du boss : une seule relique à garder, puis la carte habituelle.</summary>
	private void ShowBossRelics(IReadOnlyList<RelicData> relics)
	{
		ShowOverlay("Trésor du boss", "Tu ne peux emporter qu'une seule relique.");
		GetNode<Control>("%RestartButton").Hide(); // Ici, il n'y a aucune raison de refuser.

		var choices = GetNode<Container>("%Rewards");
		foreach (var relic in relics)
		{
			var view = RelicChoiceScene.Instantiate<RelicChoice>();
			choices.AddChild(view); // Avant Setup : _Ready doit avoir eu lieu.
			view.Setup(relic, new Player(_run.Hero));
			view.Pressed += () => ChooseRelic(relic);
		}
		choices.Show();
	}

	private void ChooseRelic(RelicData relic)
	{
		_run.AddRelic(relic);
		_relics.ShowRelics(_run);
		foreach (var child in GetNode("%Rewards").GetChildren()) child.QueueFree();
		GetNode<Control>("%RestartButton").Show();
		ShowTravelRewards();
	}

	private void ShowTravelRewards() =>
		ShowRewards($"En route vers un nouveau lieu : {_run.Place.Name}. Tu as {_run.Hp} PV.", Rarity.Rare);

	private async void GoHome()
	{
		LeaveCrossroads();
		_run.GoHome();
		await ShowEnd();
	}

	private void LeaveCrossroads()
	{
		GetNode<Control>("%Crossroads").Hide();
		GetNode<Control>("%RestartButton").Show();
	}

	/// <summary>L'écran de victoire : une carte à choisir, puis retour à la carte du lieu.</summary>
	private void ShowRewards(string text, Rarity atLeast = Rarity.Common)
	{
		ShowOverlay("Victoire", $"{text} Choisis une carte pour ton deck.");
		GetNode<Button>("%RestartButton").Text = "Continuer sans carte";

		// Un héros neuf : les cartes affichent leurs valeurs de base, sans la Force du combat fini.
		var hero = new Player(_run.Hero);
		var rewards = GetNode<Container>("%Rewards");
		foreach (var data in _run.DrawRewards(atLeast))
		{
			var view = _hand.CardScene.Instantiate<CardView>();
			rewards.AddChild(view); // Avant Setup : _Ready doit avoir eu lieu.
			view.Setup(new Card(data), hero);
			view.Grabbed += ChooseReward;
		}
		rewards.Show();
	}
	
	/// <summary>Remplit la barre, puis annonce ce que les niveaux ont rapporté.</summary>
	private async Task ShowExperience(ExperienceGain gain)
	{
		var bar = GetNode<ExperienceBar>("%Experience");
		var levels = Game.Levels;
		bar.Show();
		await bar.Play(gain, levels);

		var points = levels.StateOf(gain.After).SkillPoints - levels.StateOf(gain.Before).SkillPoints;
		if (points > 0) GetNode<Label>("%OverlayText").Text += $"\nPoints de compétence gagnés : {points}.";
		var items = Game.LoadoutOf(_run.Hero).UnlockedBy(gain);
		if (items.Count > 0) GetNode<Label>("%OverlayText").Text += $"\nÉquipements débloqués : {string.Join(", ", items.Select(item => item.Name))}.";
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

	/// <summary>Une minuterie ignore la pause, sauf si on lui dit le contraire.</summary>
	private SignalAwaiter Wait(double seconds) =>
		ToSignal(GetTree().CreateTimer(seconds, processAlways: false), SceneTreeTimer.SignalName.Timeout);
	
	private void TogglePile(InputEvent @event, PileListType type)
	{
		if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }) return;

		var closing = _pileList.Visible && _currentPileList == type;
		_pileList.Hide();
		if (closing) return;

		var (pile, emptyMessage) = PileOf(type);
		if (pile.Count == 0)
		{
			Say(emptyMessage);
			return;
		}

		_currentPileList = type;
		_pileList.ShowCards(pile, _combat.Player);
	}

	private (IReadOnlyList<Card> Pile, string EmptyMessage) PileOf(PileListType type) => type switch
	{
		PileListType.Draw => (_combat.DrawPile, "La pile de pioche est vide."),
		PileListType.Discard => (_combat.DiscardPile, "La pile de défausse est vide."),
		_ => (_combat.ExhaustPile, "La pile d'exil est vide."),
	};
}
