using System.Text.Json.Serialization;

namespace Deckbuilder.Core;

/// <summary>Sur qui agit un effet, du point de vue de celui qui le lance.</summary>
public enum Scope { Target, AllOpponents, Self, AllAllies }

/// <summary>Tout ce dont un effet a besoin pour agir.</summary>
public sealed record EffectContext(Combat Combat, Creature Source, Creature? Target)
{
    public IReadOnlyList<Creature> Resolve(Scope scope) => scope switch
    {
        Scope.Self => [Source],
        Scope.AllOpponents => Combat.OpponentsOf(Source),
        Scope.AllAllies => Combat.AlliesOf(Source),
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
[JsonDerivedType(typeof(ThermalShockEffect), "thermalShock")]
[JsonDerivedType(typeof(ShatterEffect), "shatter")]
[JsonDerivedType(typeof(HealEffect), "heal")]
[JsonDerivedType(typeof(BlockDamageEffect), "blockDamage")]
[JsonDerivedType(typeof(ExecuteEffect), "execute")]
[JsonDerivedType(typeof(StokeBurnEffect), "stokeBurn")]
public abstract record Effect
{
    /// <summary>Vrai si le joueur doit désigner un ennemi.</summary>
    [JsonIgnore] public virtual bool NeedsTarget => false;
    /// <summary>Vrai si l'effet porte des coups : c'est ce qui consomme le Gel de l'attaquant.</summary>
    [JsonIgnore] public virtual bool IsAttack => false;

    public abstract void Apply(EffectContext context);

    /// <summary>Le texte de la carte est généré : il ne peut pas contredire la règle.</summary>
    public abstract string Describe(Creature source);
}

public sealed record DamageEffect(int Amount, int Times = 1, Scope Scope = Scope.Target) : Effect
{
    [JsonIgnore] public override bool NeedsTarget => Scope == Scope.Target;
    [JsonIgnore] public override bool IsAttack => true;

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
        Scope.Self => $"Gagne {Status.Count(Amount)}.",
        Scope.AllOpponents => $"Applique {Status.Count(Amount)} à tous les ennemis.",
        Scope.AllAllies => $"Donne {Status.Count(Amount)} à tout son camp.",
        _ => $"Applique {Status.Count(Amount)}.",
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

public sealed record ThermalShockEffect(int Amount, int Bonus) : Effect
{
    [JsonIgnore] public override bool NeedsTarget => true;
    [JsonIgnore] public override bool IsAttack => true;

    public override void Apply(EffectContext context)
    {
        foreach (var target in context.Resolve(Scope.Target))
        {
            var isReady = target.Get(Status.Frost) > 0 && target.Get(Status.Burn) > 0;
            context.Combat.DealAttackDamage(context.Source, target, isReady ? Amount + Bonus : Amount);
        }
    }

    public override string Describe(Creature source)
    {
        var damage = DamageRules.Compute(Amount, source, target: null);
        return $"Inflige {damage} dégâts, {Bonus} de plus à une cible gelée et brûlée.";
    }
}

public sealed record ShatterEffect(int PerFrost) : Effect
{
    [JsonIgnore] public override bool NeedsTarget => true;
    [JsonIgnore] public override bool IsAttack => true;
    
    public override void Apply(EffectContext context)
    {
        foreach (var target in context.Resolve(Scope.Target))
        {
            // Si pas de gel, alors pas de dégat
            var frost = target.Get(Status.Frost);
            if (frost == 0) return;
            
            context.Combat.DealAttackDamage(context.Source, target, frost * PerFrost);
            if (target.IsAlive) context.Combat.ApplyStatus(target, Status.Frost, -frost);
        }
    }
    
    public override string Describe(Creature source)
    {
        return $"Inflige {PerFrost} dégât{(PerFrost > 1 ? "s" : "")} par point de Gel, puis retire le Gel.";
    }
}

public sealed record HealEffect(int Amount, Scope Scope = Scope.Self) : Effect
{
    public override void Apply(EffectContext context)
    {
        foreach (var target in context.Resolve(Scope))
            context.Combat.Heal(target, Amount);
    }

    public override string Describe(Creature source) =>
        Scope == Scope.AllAllies ? $"Rend {Amount} PV à tout son camp." : $"Récupère {Amount} PV.";
}

/// <summary>Frappe avec son armure, sans la perdre.</summary>
public sealed record BlockDamageEffect : Effect
{
    [JsonIgnore] public override bool NeedsTarget => true;
    [JsonIgnore] public override bool IsAttack => true;

    public override void Apply(EffectContext context)
    {
        foreach (var target in context.Resolve(Scope.Target))
            context.Combat.DealAttackDamage(context.Source, target, context.Source.Block);
    }

    public override string Describe(Creature source)
    {
        var damage = DamageRules.Compute(source.Block, source, target: null);
        // Hors combat, l'armure vaut 0 : « Inflige 0 dégât » ne dirait pas ce que fait la carte.
        return "Inflige des dégâts égaux à ton armure" + (source.Block > 0 ? $" ({damage})." : ".");
    }
}

/// <summary>Frappe plus fort une cible déjà bien entamée.</summary>
public sealed record ExecuteEffect(int Amount, int Bonus) : Effect
{
    [JsonIgnore] public override bool NeedsTarget => true;
    [JsonIgnore] public override bool IsAttack => true;

    public override void Apply(EffectContext context)
    {
        foreach (var target in context.Resolve(Scope.Target))
        {
            var isWounded = target.Hp * 2 <= target.MaxHp;
            context.Combat.DealAttackDamage(context.Source, target, isWounded ? Amount + Bonus : Amount);
        }
    }

    public override string Describe(Creature source)
    {
        var damage = DamageRules.Compute(Amount, source, target: null);
        return $"Inflige {damage} dégâts, {Bonus} de plus à une cible à la moitié de ses PV ou moins.";
    }
}

/// <summary>Multiplie la Brûlure que la cible porte déjà.</summary>
public sealed record StokeBurnEffect(int Factor = 2) : Effect
{
    [JsonIgnore] public override bool NeedsTarget => true;

    public override void Apply(EffectContext context)
    {
        foreach (var target in context.Resolve(Scope.Target))
        {
            var burn = target.Get(Status.Burn);
            if (burn > 0) context.Combat.ApplyStatus(target, Status.Burn, burn * (Factor - 1));
        }
    }

    public override string Describe(Creature source) => $"Multiplie par {Factor} la Brûlure de la cible.";
}