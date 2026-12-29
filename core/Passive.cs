using System.Text.Json.Serialization;

namespace Deckbuilder.Core;

/// <summary>
/// Le passif d'une classe, écrit dans setup.json. Il ne se joue pas : le combat le prévient de
/// ce qui arrive, et il décide s'il agit. Comme pour Effect, un nouveau passif demande une
/// classe ici et une ligne [JsonDerivedType].
/// Un passif ne garde aucun état : ce qui change pendant un combat vit dans Combat.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(BerserkerPassive), "berserker")]
[JsonDerivedType(typeof(ColdHeatPassive), "coldHeat")]
public abstract record Passive
{
    public required string Name { get; init; }
    public required string Icon { get; init; }

    public abstract string Describe(Creature wearer);

    /// <summary>Faux si les nombres du JSON n'ont pas de sens.</summary>
    internal abstract bool IsValid { get; }

    // Les moments du combat. Un passif ne remplit que ceux qui l'intéressent.

    /// <summary>Le tour du héros commence.</summary>
    internal virtual void TurnStarted(Combat combat) { }

    /// <summary>Les PV du héros viennent de changer, et il est en vie.</summary>
    internal virtual void HpChanged(Combat combat) { }

    /// <summary>Une action du héros vient de poser du Gel sur au moins un ennemi.</summary>
    internal virtual void EnemyFrozen(Combat combat) { }
}

/// <summary>Plus fort tant qu'il est gravement blessé.</summary>
public sealed record BerserkerPassive(int HpPercent, int Strength, int Thorn) : Passive
{
    public override string Describe(Creature wearer) =>
        $"À {wearer.MaxHp * HpPercent / 100} PV ou moins ({HpPercent} %) : gagne {Status.Strength.Count(Strength)} et {Status.Thorn.Count(Thorn)}.\n" +
        "Le bonus disparaît au-dessus.";

    internal override bool IsValid => HpPercent is > 0 and < 100 && Strength >= 0 && Thorn >= 0 && Strength + Thorn > 0;

    internal override void HpChanged(Combat combat)
    {
        var hero = combat.Player;
        // Des entiers, sans division : 21 PV sur 70 font exactement 30 %, sans arrondi.
        var isWounded = hero.Hp * 100 <= hero.MaxHp * HpPercent;
        if (isWounded == combat.PassiveActive) return; // Rien de neuf : le bonus ne se cumule pas.

        combat.SetPassive(isWounded);
        // On ajoute, puis on retire la même chose : la Force venue d'ailleurs ne bouge pas.
        var sign = isWounded ? 1 : -1;
        combat.ApplyStatus(hero, Status.Strength, sign * Strength);
        combat.ApplyStatus(hero, Status.Thorn, sign * Thorn);
    }
}

/// <summary>Le froid qui brûle : geler tout le monde pose aussi de la Brûlure.</summary>
public sealed record ColdHeatPassive(int Burn) : Passive
{
    public override string Describe(Creature wearer) =>
        $"Quand tu poses du Gel et que tous les ennemis sont gelés, chacun gagne {Status.Burn.Count(Burn)}.\n" +
        "Une fois par tour.";

    internal override bool IsValid => Burn > 0;

    internal override void TurnStarted(Combat combat) => combat.SetPassive(false);

    internal override void EnemyFrozen(Combat combat)
    {
        if (combat.PassiveActive) return; // Déjà servi ce tour.

        var enemies = combat.OpponentsOf(combat.Player); // Seulement les vivants.
        if (enemies.Any(enemy => enemy.Get(Status.Frost) == 0)) return;

        combat.SetPassive(true);
        foreach (var enemy in enemies) combat.ApplyStatus(enemy, Status.Burn, Burn);
    }
}
