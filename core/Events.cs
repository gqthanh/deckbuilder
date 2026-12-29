namespace Deckbuilder.Core;

/// <summary>
/// Ce qui vient de se passer. Les règles se résolvent d'un coup ; l'affichage rejoue
/// ensuite ces événements à son rythme.
/// </summary>
public abstract record CombatEvent;

public sealed record PlayerTurnStarted(int Turn) : CombatEvent;
public sealed record EnergyChanged(int Energy) : CombatEvent;
public sealed record DeckShuffled : CombatEvent;
public sealed record PilesChanged(int DrawCount, int DiscardCount, int ExhaustCount) : CombatEvent;
public sealed record CardDrawn(Card Card) : CombatEvent;
public sealed record CardPlayed(Card Card, Creature? Target) : CombatEvent;
public sealed record HandDiscarded : CombatEvent;
public sealed record EnemyActing(Enemy Enemy, EnemyMove Move) : CombatEvent;
public sealed record AttackLanded(Creature Target, int HpLost, int Blocked, CreatureState After) : CombatEvent;
public sealed record BurnTicked(Creature Target, int HpLost, CreatureState After) : CombatEvent;
public sealed record Healed(Creature Target, int Amount, CreatureState After) : CombatEvent;
public sealed record BlockChanged(Creature Target, int Gained, CreatureState After) : CombatEvent;
public sealed record StatusChanged(Creature Target, Status Status, int Change, CreatureState After) : CombatEvent;
public sealed record CreatureDied(Creature Creature) : CombatEvent;
public sealed record CombatEnded(bool Victory) : CombatEvent;
/// <param name="Count">Le compteur à cet instant. Relic.Count, lui, aura déjà changé quand l'écran le lira.</param>
public sealed record RelicTicked(Relic Relic, int Count, bool Acted) : CombatEvent;

/// <summary>Le passif du héros s'éveille ou s'éteint. Ses effets suivent, dans leurs propres événements.</summary>
public sealed record PassiveChanged(Passive Passive, bool Active) : CombatEvent;