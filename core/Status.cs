namespace Deckbuilder.Core;

/// <summary>Les états qu'une créature peut porter.</summary>
public enum Status
{
    /// <summary>Force : +1 dégât par attaque et par point. Permanent.</summary>
    Strength,
    /// <summary>Vulnérable : subit 50 % de dégâts d'attaque en plus. Perd 1 par tour.</summary>
    Vulnerable,
    /// <summary>Faiblesse : inflige 25 % de dégâts d'attaque en moins. Perd 1 par tour.</summary>
    Weak,
    /// <summary>Brulure : perd ce nombre de PV au début de son tour (ignore l'armure), puis diminue de 1.</summary>
    Burn,
    /// <summary>Epine : l'attaquant perd des PV quand on attaque une cible avec épine.</summary>
    Thorn,
    /// <summary>Gel : chaque coup de la prochaine attaque inflige X dégâts en moins, puis le Gel disparaît.</summary>
    Frost,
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
        Status.Frost => "Gel",
        _ => status.ToString(),
    };
    
    /// <summary>« 2 Brûlures », mais « 2 Gel » : seuls les états qui se comptent prennent un « s ».</summary>
    public static string Count(this Status status, int amount) =>
        $"{amount} {status.Name()}{(amount > 1 && status is Status.Burn or Status.Thorn ? "s" : "")}";

    public static string Help(this Status status) => status switch
    {
        Status.Strength => "Chaque attaque inflige autant de dégâts en plus.",
        Status.Vulnerable => "Subit 50 % de dégâts d'attaque en plus.",
        Status.Weak => "Inflige 25 % de dégâts d'attaque en moins.",
        Status.Burn => "Perd autant de PV au début de son tour, puis diminue de 1.",
        Status.Thorn => "L'attaquant subit des dégâts quand il attaque une cible avec épine.",
        Status.Frost => "Chaque coup de sa prochaine attaque inflige autant de dégâts en moins, puis le Gel disparaît.",
        _ => "",
    };
}
