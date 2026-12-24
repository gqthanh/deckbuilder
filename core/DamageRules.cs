namespace Deckbuilder.Core;

/// <summary>La seule formule de dégâts du jeu, partagée par les règles, les cartes et les intentions.</summary>
public static class DamageRules
{
    /// <param name="target">null : dégâts affichés avant d'avoir choisi une cible.</param>
    public static int Compute(int baseDamage, Creature source, Creature? target)
    {
        double damage = baseDamage + source.Get(Status.Strength);
        if (source.Get(Status.Frost) > 0) damage -= source.Get(Status.Frost);
        if (source.Get(Status.Weak) > 0) damage *= 0.75;
        if (target?.Get(Status.Vulnerable) > 0) damage *= 1.5;
        return Math.Max(0, (int)Math.Floor(damage));
    }
}
