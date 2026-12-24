using System.Text.Json.Serialization;

namespace Deckbuilder.Core;

/// <summary>Sur qui agit un effet, du point de vue de celui qui le lance.</summary>
public enum Scope { Target, AllOpponents, Self }

/// <summary>Tout ce dont un effet a besoin pour agir.</summary>
public sealed record EffectContext(Combat Combat, Creature Source, Creature? Target)
{
    public IReadOnlyList<Creature> Resolve(Scope scope) => scope switch
    {
        Scope.Self => [Source],
        Scope.AllOpponents => Combat.OpponentsOf(Source),
        _ => Target is { IsAlive: true } ? [Target] : [],
    };
}

/// <summary>
/// La brique de base du jeu : une carte, comme une action d'ennemi, est une liste d'effets.
/// Pour en créer un : une classe ici, une ligne [JsonDerivedType], et il est utilisable dans les JSON.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(DamageEffect), "damage")]
[JsonDerivedType(typeof(BlockEffect), "block")]
[JsonDerivedType(typeof(StatusEffect), "status")]
[JsonDerivedType(typeof(DrawEffect), "draw")]
[JsonDerivedType(typeof(EnergyEffect), "energy")]
public abstract record Effect
{
    /// <summary>Vrai si le joueur doit désigner un ennemi.</summary>
    [JsonIgnore] public virtual bool NeedsTarget => false;

    public abstract void Apply(EffectContext context);

    /// <summary>Le texte de la carte est généré : il ne peut pas contredire la règle.</summary>
    public abstract string Describe(Creature source);
}

public sealed record DamageEffect(int Amount, int Times = 1, Scope Scope = Scope.Target) : Effect
{
    [JsonIgnore] public override bool NeedsTarget => Scope == Scope.Target;

    public override void Apply(EffectContext context)
    {
        for (var i = 0; i < Times; i++)
            foreach (var target in context.Resolve(Scope))
                context.Combat.DealAttackDamage(context.Source, target, Amount);
    }

    public override string Describe(Creature source)
    {
        var damage = DamageRules.Compute(Amount, source, target: null);
        var times = Times > 1 ? $" {Times} fois" : "";
        var scope = Scope == Scope.AllOpponents ? " à tous les ennemis" : "";
        return $"Inflige {damage} dégâts{times}{scope}.";
    }
}

public sealed record BlockEffect(int Amount) : Effect
{
    public override void Apply(EffectContext context) => context.Combat.GainBlock(context.Source, Amount);

    public override string Describe(Creature source) => $"Gagne {Amount} d'armure.";
}

public sealed record StatusEffect(Status Status, int Amount, Scope Scope = Scope.Target) : Effect
{
    [JsonIgnore] public override bool NeedsTarget => Scope == Scope.Target;

    public override void Apply(EffectContext context)
    {
        foreach (var target in context.Resolve(Scope))
            context.Combat.ApplyStatus(target, Status, Amount);
    }

    public override string Describe(Creature source) => Scope switch
    {
        Scope.Self => $"Gagne {Amount} {Status.Name()}{(Amount <= 1 ? "" : "s")}.",
        Scope.AllOpponents => $"Applique {Amount} {Status.Name()}{(Amount <= 1 ? "" : "s")} à tous les ennemis.",
        _ => $"Applique {Amount} {Status.Name()}.",
    };
}

public sealed record DrawEffect(int Amount) : Effect
{
    public override void Apply(EffectContext context) => context.Combat.Draw(Amount);

    public override string Describe(Creature source) => Amount > 1 ? $"Pioche {Amount} cartes." : "Pioche 1 carte.";
}

public sealed record EnergyEffect(int Amount) : Effect
{
    public override void Apply(EffectContext context)
    {
        context.Combat.GainEnergy(Amount);
    }

    public override string Describe(Creature source) => Amount > 1 ? $"Gagne {Amount} énergies." : "Gagne 1 énergie.";
}
