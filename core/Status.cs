namespace Deckbuilder.Core;

/// <summary>Les états qu'une créature peut porter.</summary>
public enum Status
{
    /// <summary>+1 dégât par attaque et par point. Permanent.</summary>
    Strength,
    /// <summary>Subit 50 % de dégâts d'attaque en plus. Perd 1 par tour.</summary>
    Vulnerable,
    /// <summary>Inflige 25 % de dégâts d'attaque en moins. Perd 1 par tour.</summary>
    Weak,
    /// <summary>Perd ce nombre de PV au début de son tour (ignore l'armure), puis diminue de 1.</summary>
    Burn,
    /// <summary>L'attaquant perd des PV quand on attaque une cible avec épine.</summary>
    Thorn,
}

public static class StatusText
{
    public static string Name(this Status status) => status switch
    {
        Status.Strength => "Force",
        Status.Vulnerable => "Vulnérable",
        Status.Weak => "Faible",
        Status.Burn => "Brûlure",
        Status.Thorn => "Épine",
        _ => status.ToString(),
    };

    public static string Help(this Status status) => status switch
    {
        Status.Strength => "Chaque attaque inflige autant de dégâts en plus.",
        Status.Vulnerable => "Subit 50 % de dégâts d'attaque en plus.",
        Status.Weak => "Inflige 25 % de dégâts d'attaque en moins.",
        Status.Burn => "Perd autant de PV au début de son tour, puis diminue de 1.",
        Status.Thorn => "L'attaquant subit des dégâts quand il attaque une cible avec épine.",
        _ => "",
    };
}
