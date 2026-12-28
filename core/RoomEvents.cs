using System.Text.Json.Serialization;

namespace Deckbuilder.Core;

/// <summary>Une rencontre sans combat, telle qu'elle est écrite dans events.json.</summary>
public sealed record RoomEvent
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public required string Icon { get; init; }

    /// <summary>Ce que le joueur découvre en entrant.</summary>
    public required string Text { get; init; }

    public required IReadOnlyList<EventChoice> Choices { get; init; }
}

public sealed record EventChoice
{
    public required string Text { get; init; }

    /// <summary>La suite de l'histoire, une fois le choix fait.</summary>
    public required string Result { get; init; }

    /// <summary>Vide : le choix ne change rien.</summary>
    public IReadOnlyList<RunEffect> Effects { get; init; } = [];
    
    /// <summary>Vrai si le joueur doit désigner une carte de son deck.</summary>
    [JsonIgnore] public bool NeedsCard => Effects.Any(effect => effect is RemoveCardEffect);
}

/// <summary>
/// Le cousin d'Effect. Un Effect agit pendant un combat, et tout s'oublie à la fin. Un
/// RunEffect agit sur la partie entière : les PV entre deux salles, ou le deck.
/// Pour en créer un : une classe ici, une ligne [JsonDerivedType], et il est utilisable dans events.json.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(HpEffect), "hp")]
[JsonDerivedType(typeof(GainCardEffect), "gainCard")]
[JsonDerivedType(typeof(ForgetCardEffect), "forgetCard")]
[JsonDerivedType(typeof(MaxHpEffect), "maxHp")]
[JsonDerivedType(typeof(GainRelicEffect), "gainRelic")]
[JsonDerivedType(typeof(RemoveCardEffect), "removeCard")]
[JsonDerivedType(typeof(GoldEffect), "gold")]
public abstract record RunEffect
{
    /// <summary>Vrai si le joueur n'a pas toujours de quoi payer. Chaque événement garde un choix sans prix.</summary>
    [JsonIgnore] public virtual bool IsCost => false;

    public virtual bool CanApply(Run run) => true;

    /// <summary>L'annonce, écrite sur le bouton avant de choisir.</summary>
    public abstract string Describe();

    /// <summary>Agit, puis raconte ce qui s'est vraiment passé : le nom de la carte tirée, par exemple.</summary>
    public abstract string Apply(Run run);
}

/// <summary>Rend des PV, ou en coûte si le nombre est négatif.</summary>
public sealed record HpEffect(int Amount) : RunEffect
{
    [JsonIgnore] public override bool IsCost => Amount < 0;

    /// <summary>Un événement ne tue jamais : le choix se ferme avant.</summary>
    public override bool CanApply(Run run) => run.Hp + Amount > 0;

    public override string Describe() => Amount < 0 ? $"Perds {-Amount} PV" : $"Récupère {Amount} PV";

    public override string Apply(Run run)
    {
        var before = run.Hp;
        run.ChangeHp(Amount);
        var change = run.Hp - before; // Peut être moins que prévu, si les PV sont déjà presque au maximum.
        return change switch
        {
            < 0 => $"Tu perds {-change} PV.",
            0 => "Tes PV étaient déjà au maximum.",
            _ => $"Tu récupères {change} PV.",
        };
    }
}

public sealed record MaxHpEffect(int Amount) : RunEffect
{
    [JsonIgnore] public override bool IsCost => Amount < 0;
    
    /// <summary>Un événement ne tue jamais : le choix se ferme avant.</summary>
    public override bool CanApply(Run run) => run.Hero.MaxHp + Amount > 0;
    
    public override string Describe() => Amount < 0 ? $"Perds {-Amount} PV maximum" : $"Gagne {Amount} PV maximum";

    public override string Apply(Run run)
    {
        var before = run.Hero.MaxHp;
        run.RaiseMaxHp(Amount);
        var change = run.Hero.MaxHp - before; // Peut être moins que prévu, si les PV sont déjà presque au maximum.
        return change switch
        {
            < 0 => $"Tu perds {-change} PV maximum.",
            0 => "Aucun effet.",
            _ => $"Tu gagnes {change} PV maximum.",
        };
    }
}

/// <summary>Ajoute au deck une carte au hasard, prise dans les récompenses du héros.</summary>
public sealed record GainCardEffect(Rarity AtLeast = Rarity.Common) : RunEffect
{
    public override string Describe() => AtLeast switch
    {
        Rarity.Common => "Gagne une carte au hasard",
        Rarity.Rare => "Gagne une carte rare ou mieux",
        Rarity.Epic => "Gagne une carte épique ou mieux",
        _ => "Gagne une carte légendaire",
    };

    public override string Apply(Run run) => $"Tu gagnes la carte « {run.GainRandomCard(AtLeast).Name} ».";
}

/// <summary>Retire du deck une carte de départ au hasard : les cartes gagnées sortent ensuite plus souvent.</summary>
public sealed record ForgetCardEffect : RunEffect
{
    [JsonIgnore] public override bool IsCost => true;

    public override bool CanApply(Run run) => run.StartingCardsLeft.Any();

    public override string Describe() => "Oublie une carte de départ au hasard";

    public override string Apply(Run run) => $"Tu oublies la carte « {run.ForgetRandomCard().Name} ».";
}


/// <summary>Donne une relique au hasard. Sa rareté dépend de « relicOdds », pas de l'événement.</summary>
public sealed record GainRelicEffect : RunEffect
{
    public override string Describe() => "Gagne une relique";

    public override string Apply(Run run) => run.GainRandomRelic(RelicSource.Event) is { } relic
        ? $"Tu gagnes la relique « {relic.Name} ». {relic.Describe(new Player(run.Hero))}"
        : "Mais l'endroit est vide : tu as déjà tout trouvé.";
}


/// <summary>Retire du deck la carte que le joueur a désignée.</summary>
public sealed record RemoveCardEffect : RunEffect
{
    [JsonIgnore] public override bool IsCost => true; // Fermé quand le deck est trop petit.

    public override bool CanApply(Run run) => run.CanRemoveCard;

    public override string Describe() => "Retire une carte de ton choix";

    public override string Apply(Run run) => $"Tu retires la carte « {run.RemoveChosenCard().Name} ».";
}


/// <summary>Donne de l'or, ou en coûte si le nombre est négatif.</summary>
public sealed record GoldEffect(int Amount) : RunEffect
{
    [JsonIgnore] public override bool IsCost => Amount < 0;

    public override bool CanApply(Run run) => run.Gold + Amount >= 0;

    public override string Describe() => Amount < 0 ? $"Paie {-Amount} pièces d'or" : $"Gagne {Amount} pièces d'or";

    public override string Apply(Run run)
    {
        run.ChangeGold(Amount);
        return Amount < 0 ? $"Tu paies {-Amount} pièces d'or." : $"Tu gagnes {Amount} pièces d'or.";
    }
}