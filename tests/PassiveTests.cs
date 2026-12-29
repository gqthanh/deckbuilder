using Deckbuilder.Core;
using Xunit;

namespace Deckbuilder.Tests;

/// <summary>Le passif de chaque classe, d'abord seul, puis tel qu'il est écrit dans setup.json.</summary>
public class PassiveTests
{
    private static string Read(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", file));

    private static GameData Load(string? setup = null) =>
        GameData.Parse(Read("cards.json"), Read("enemies.json"), setup ?? Read("setup.json"));

    private static readonly Passive Berserker = new BerserkerPassive(HpPercent: 30, Strength: 6, Thorn: 12) { Name = "Berserker", Icon = "" };
    private static readonly Passive ColdHeat = new ColdHeatPassive(Burn: 1) { Name = "Chaleur froide", Icon = "" };

    private static readonly Effect FreezeOne = new StatusEffect(Status.Frost, 2);
    private static readonly Effect FreezeAll = new StatusEffect(Status.Frost, 2, Scope.AllOpponents);

    private static EnemyData Enemy(int hp, params Effect[] move) => new()
    {
        Id = "dummy", Name = "Mannequin", MaxHp = hp, Icon = "",
        Moves = [new EnemyMove { Name = "Action", Effects = move.Length > 0 ? move : [new BlockEffect(0)] }],
    };

    /// <summary>Un héros à 100 PV maximum : un pour cent vaut un PV.</summary>
    private static Combat Fight(Passive passive, int heroHp, Effect card, params EnemyData[] enemies)
    {
        var hero = new HeroData { Name = "Héros", Class = HeroClass.Warrior, MaxHp = 100, Energy = 3, CardsPerTurn = 5, Icon = "", Description = "", Passive = passive };
        var data = new CardData { Id = "card", Name = "Carte", Cost = 0, Type = CardType.Skill, Icon = "", Effects = [card] };
        var combat = new Combat(hero, Enumerable.Repeat(data, 9), enemies, seed: 1, heroHp);
        combat.Start();
        return combat;
    }

    private static void Play(Combat combat, int enemy = 0) =>
        Assert.Equal(PlayCheck.Ok, combat.PlayCard(combat.Hand[0], combat.Enemies[enemy]));

    private static (int Strength, int Thorn) Bonus(Combat combat) =>
        (combat.Player.Get(Status.Strength), combat.Player.Get(Status.Thorn));

    private static int[] Burns(Combat combat) => combat.Enemies.Select(enemy => enemy.Get(Status.Burn)).ToArray();

    // ---- Berserker ----

    [Theory]
    [InlineData(31, 0, 0)]
    [InlineData(30, 6, 12)] // Pile au seuil : actif.
    public void Berserker_starts_at_the_threshold(int hp, int strength, int thorn)
    {
        var combat = Fight(Berserker, 40, new BlockEffect(0), Enemy(99, new DamageEffect(40 - hp)));
        Assert.Equal((0, 0), Bonus(combat));
        combat.EndTurn();
        Assert.Equal(hp, combat.Player.Hp);
        Assert.Equal((strength, thorn), Bonus(combat));
    }

    [Fact]
    public void Berserker_is_there_from_the_start_for_a_wounded_hero_and_does_not_stack()
    {
        var combat = Fight(Berserker, 30, new BlockEffect(0), Enemy(99, new DamageEffect(1)));
        Assert.Equal((6, 12), Bonus(combat));
        combat.EndTurn();
        combat.EndTurn();
        Assert.Equal((6, 12), Bonus(combat));
    }

    [Fact]
    public void Healing_above_the_threshold_takes_back_only_the_bonus()
    {
        // L'ennemi donne 2 Force au héros : ce n'est pas le passif, elle doit rester.
        var combat = Fight(Berserker, 30, new HealEffect(1), Enemy(99, new StatusEffect(Status.Strength, 2)));
        combat.EndTurn();
        Assert.Equal((8, 12), Bonus(combat));
        Play(combat);
        Assert.Equal((2, 0), Bonus(combat));
        Assert.False(combat.PassiveActive);
    }

    [Fact]
    public void The_blow_that_wakes_the_berserker_does_not_meet_its_thorns()
    {
        // Trois coups : le premier fait passer à 30 PV, les deux suivants se piquent.
        var combat = Fight(Berserker, 35, new BlockEffect(0), Enemy(99, new DamageEffect(5, Times: 3)));
        combat.EndTurn();
        Assert.Equal(20, combat.Player.Hp);
        Assert.Equal(99 - 2 * 12, combat.Enemies[0].Hp);
    }

    [Fact]
    public void Burn_wakes_the_berserker_too()
    {
        var combat = Fight(Berserker, 32, new BlockEffect(0), Enemy(99, new StatusEffect(Status.Burn, 2)));
        combat.EndTurn(); // La Brûlure est posée, puis agit au début du tour suivant.
        Assert.Equal((30, 6), (combat.Player.Hp, combat.Player.Get(Status.Strength)));
    }

    // ---- Chaleur froide ----

    [Fact]
    public void Cold_heat_waits_for_every_enemy()
    {
        var combat = Fight(ColdHeat, 100, FreezeOne, Enemy(20), Enemy(20));
        Play(combat, 0);
        Assert.Equal([0, 0], Burns(combat));
        Play(combat, 1);
        Assert.Equal([1, 1], Burns(combat));
    }

    [Fact]
    public void Cold_heat_acts_once_per_turn()
    {
        var combat = Fight(ColdHeat, 100, FreezeAll, Enemy(20), Enemy(20));
        Play(combat);
        Play(combat);
        Assert.Equal([1, 1], Burns(combat));

        combat.EndTurn(); // La Brûlure agit et disparaît. Le Gel reste : personne n'a attaqué.
        Assert.Equal([0, 0], Burns(combat)); // Des ennemis encore gelés ne suffisent pas : il faut poser du Gel.
        Play(combat);
        Assert.Equal([1, 1], Burns(combat));
    }

    [Fact]
    public void Cold_heat_ignores_the_dead()
    {
        // La Brûlure du premier tour tue le petit : il ne reste que l'autre à geler.
        var combat = Fight(ColdHeat, 100, FreezeOne, Enemy(20), Enemy(1));
        Play(combat, 0);
        Play(combat, 1);
        combat.EndTurn();
        Assert.False(combat.Enemies[1].IsAlive);
        Play(combat, 0);
        Assert.Equal(1, combat.Enemies[0].Get(Status.Burn));
    }

    [Fact]
    public void A_start_effect_can_wake_cold_heat()
    {
        var hero = new HeroData { Name = "Héros", Class = HeroClass.Mage, MaxHp = 50, Energy = 3, CardsPerTurn = 5, Icon = "", Description = "", Passive = ColdHeat, StartEffects = [FreezeAll] };
        var combat = new Combat(hero, [], [Enemy(20), Enemy(20)], seed: 1);
        combat.Start();
        Assert.Equal([1, 1], Burns(combat));
    }

    [Fact]
    public void The_screen_hears_of_the_passive_after_the_whole_card()
    {
        // ShowAttack compte là-dessus : avant PassiveChanged, la carte ; après, le passif.
        var combat = Fight(ColdHeat, 100, FreezeAll, Enemy(20), Enemy(20));
        var events = new List<CombatEvent>();
        Play(combat);
        combat.EndTurn();
        combat.Happened += events.Add;
        Play(combat); // Les deux sont déjà gelés : le premier Gel posé suffirait.
        var passive = events.FindIndex(e => e is PassiveChanged { Active: true });
        Assert.Equal(2, events.Take(passive).OfType<StatusChanged>().Count(e => e.Status == Status.Frost));
        Assert.Equal(2, events.Skip(passive).OfType<StatusChanged>().Count(e => e.Status == Status.Burn));
    }

    // ---- Les vraies données ----

    [Fact]
    public void Each_class_has_its_own_passive()
    {
        var data = Load();
        Assert.IsType<BerserkerPassive>(data.HeroOf(HeroClass.Warrior).Passive);
        Assert.IsType<ColdHeatPassive>(data.HeroOf(HeroClass.Mage).Passive);
    }

    [Theory]
    [InlineData("\"hpPercent\": 30", "\"hpPercent\": 0")]
    [InlineData("\"burn\": 1", "\"burn\": 0")]
    public void A_senseless_passive_is_reported(string from, string to)
    {
        var error = Assert.Throws<InvalidDataException>(() => Load(Read("setup.json").Replace(from, to)));
        Assert.Contains("passif", error.Message);
    }
    
    [Fact]
    public void A_relic_can_answer_the_passive()
    {
        var relic = new RelicData { Id = "relic", Name = "Relique", Icon = "", Rarity = Rarity.Rare, Trigger = RelicTrigger.PassiveAwake, Effects = [new BlockEffect(8)] };
        var hero = new HeroData { Name = "Héros", Class = HeroClass.Warrior, MaxHp = 100, Energy = 3, CardsPerTurn = 5, Icon = "", Description = "", Passive = Berserker };
        var combat = new Combat(hero, [], [Enemy(99)], seed: 1, heroHp: 30, [relic]);
        combat.Start();
        Assert.Equal(8, combat.Player.Block);
    }
}
