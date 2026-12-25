using Deckbuilder.Core;
using Godot;

namespace Deckbuilder;

/// <summary>Le niveau d'un héros et sa barre d'expérience. Réutilisée telle quelle par trois écrans.</summary>
public partial class ExperienceBar : HBoxContainer
{
	private Label _level = null!;
	private ProgressBar _bar = null!;
	private Label _amount = null!;
	private int _shownLevel;

	public override void _Ready()
	{
		_level = GetNode<Label>("%Level");
		_bar = GetNode<ProgressBar>("%Bar");
		_amount = GetNode<Label>("%Amount");
	}

	public void Display(LevelState state)
	{
		_shownLevel = state.Level;
		_level.Text = $"Niveau {state.Level}";
		_amount.Text = state.IsMax ? "Maximum" : $"{state.Experience} / {state.Needed}";
		// Au maximum, « Needed » vaut 0 : on montre une barre pleine.
		_bar.MaxValue = state.IsMax ? 1 : state.Needed;
		_bar.Value = state.IsMax ? 1 : state.Experience;
	}

	/// <summary>
	/// Fait défiler l'expérience totale, et non la valeur de la barre : à chaque image, on
	/// recalcule l'état. La barre repart donc seule de zéro à chaque niveau franchi.
	/// </summary>
	public async Task Play(ExperienceGain gain, LevelCurve levels)
	{
		Display(levels.StateOf(gain.Before));
		var tween = CreateTween();
		tween.TweenMethod(Callable.From<int>(total => Step(levels.StateOf(total))), gain.Before, gain.After, 1.5)
			.SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
		await ToSignal(tween, Tween.SignalName.Finished);
	}

	private void Step(LevelState state)
	{
		var leveledUp = state.Level > _shownLevel;
		Display(state);
		if (!leveledUp) return;

		_level.PivotOffset = _level.Size / 2;
		_level.Scale = Vector2.One * 1.5f;
		CreateTween().TweenProperty(_level, "scale", Vector2.One, 0.4)
			.SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
	}
}
