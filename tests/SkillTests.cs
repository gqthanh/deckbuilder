using System.Text.Json;
using System.Text.Json.Nodes;
using Deckbuilder.Core;
using Xunit;

namespace Deckbuilder.Tests;

/// <summary>L'arbre de compétences, les points et la sauvegarde.</summary>
public class SkillTests
{
    // ---- Un arbre minuscule, indépendant de celui de setup.json ----

    // « a » mène à « b » et « c », qui mènent ensemble à « d ». La carte « test » ne s'obtient que par « b ».
    private const string SmallTree = """
        [ { "id": "a", "name": "A", "icon": "", "cost": 1, "row": 0, "column": 1, "maxHp": 5 },
          { "id": "b", "name": "B", "icon": "", "cost": 2, "row": 1, "column": 0, "requires": ["a"], "card": "test" },
          { "id": "c", "name": "C", "icon": "", "cost": 2, "row": 1, "column": 2, "requires": ["a"], "maxHp": 3, "cardsPerTurn": 1 },
          { "id": "d", "name": "D", "icon": "", "cost": 3, "row": 2, "column": 1, "requires": ["b", "c"], "energy": 1 } ]
        """;

    private const string TestCard = """
        { "id": "test", "name": "Test", "cost": 1, "type": "skill", "icon": "", "pools": "none",
          "effects": [ { "type": "block", "amount": 1 } ] }
        """;

    private static string Read(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", file));

    private static GameData Load(string skills = SmallTree)
    {
        var cards = JsonNode.Parse(Read("cards.json"))!.AsArray();
        cards.Add(JsonNode.Parse(TestCard));
        var setup = JsonNode.Parse(Read("setup.json"))!;
        foreach (var hero in setup["heroes"]!.AsArray()) hero!["skills"] = JsonNode.Parse(skills);
        setup["rewardCards"] = 999; // Toutes les cartes possibles d'un coup.
        setup["pointsPerFloor"] = 1;
        setup["bossPoints"] = 2;
        // Un repos, puis un boss.
        setup["map"] = JsonNode.Parse("""[ [ { "type": "rest", "next": [0] } ], [ { "type": "boss", "enemies": ["ash_king"] } ] ]""");
        var enemies = JsonNode.Parse(Read("enemies.json"))!;
        foreach (var enemy in enemies.AsArray()) enemy!["maxHp"] = 1;
        return GameData.Parse(cards.ToJsonString(), enemies.ToJsonString(), setup.ToJsonString());
    }

    private static SkillTree TreeWith(int points, HeroProgress? progress = null)
    {
        progress ??= new HeroProgress();
        progress.Earned = points;
        return new SkillTree(Load().HeroOf(HeroClass.Warrior), progress);
    }

    private static SkillData Skill(SkillTree tree, string id) => tree.Skills.Single(s => s.Id == id);

    private static bool Buy(SkillTree tree, string id) => tree.Buy(Skill(tree, id));

    // ---- Les achats ----

    [Fact]
    public void Buying_a_skill_spends_points_and_opens_the_next_ones()
    {
        var tree = TreeWith(points: 3);
        Assert.Equal(SkillState.Available, tree.StateOf(Skill(tree, "a")));
        Assert.Equal(SkillState.Locked, tree.StateOf(Skill(tree, "b")));

        Assert.True(Buy(tree, "a"));
        Assert.Equal(2, tree.Points);
        Assert.Equal(SkillState.Owned, tree.StateOf(Skill(tree, "a")));
        Assert.Equal(SkillState.Available, tree.StateOf(Skill(tree, "b")));
    }

    [Fact]
    public void A_skill_cannot_be_bought_twice_nor_too_early_nor_on_credit()
    {
        var tree = TreeWith(points: 2);
        Assert.False(Buy(tree, "b")); // Il faut « a » d'abord.
        Assert.True(Buy(tree, "a"));
        Assert.False(Buy(tree, "a"));
        Assert.Equal(SkillState.TooExpensive, tree.StateOf(Skill(tree, "b")));
        Assert.False(Buy(tree, "b"));
        Assert.Equal(1, tree.Points);
    }

    [Fact]
    public void A_skill_waits_for_all_its_requirements()
    {
        var tree = TreeWith(points: 99);
        Buy(tree, "a");
        Buy(tree, "b");
        Assert.Equal(SkillState.Locked, tree.StateOf(Skill(tree, "d")));
        Buy(tree, "c");
        Assert.Equal(SkillState.Available, tree.StateOf(Skill(tree, "d")));
    }

    [Fact]
    public void A_skill_removed_from_the_data_is_refunded()
    {
        var progress = new HeroProgress();
        progress.Skills.Add("un_ancien_noeud");
        Assert.Equal(4, TreeWith(points: 4, progress).Points);
    }

    // ---- Les bonus ----

    [Fact]
    public void Bonuses_add_up_and_leave_the_base_hero_untouched()
    {
        var data = Load();
        var hero = data.HeroOf(HeroClass.Warrior);
        var tree = new SkillTree(hero, new HeroProgress { Earned = 8 });
        Assert.All(tree.Skills, skill => Assert.True(tree.Buy(skill)));

        Assert.Equal(hero.MaxHp + 8, tree.Hero.MaxHp);
        Assert.Equal(hero.Energy + 1, tree.Hero.Energy);
        Assert.Equal(hero.CardsPerTurn + 1, tree.Hero.CardsPerTurn);

        var run = new Run(data, tree.Hero, seed: 1);
        Assert.Equal(hero.MaxHp + 8, run.Hp);
        run.Enter(0);
        run.Enter(0);
        var combat = run.StartCombat();
        combat.Start();
        Assert.Equal(hero.Energy + 1, combat.Energy);
        Assert.Equal(hero.CardsPerTurn + 1, combat.Hand.Count);
    }

    [Fact]
    public void A_card_is_offered_only_once_unlocked()
    {
        var data = Load();
        var tree = new SkillTree(data.HeroOf(HeroClass.Warrior), new HeroProgress { Earned = 3 });
        Assert.DoesNotContain(new Run(data, tree.Hero, seed: 1).DrawRewards(), c => c.Id == "test");
        Buy(tree, "a");
        Buy(tree, "b");
        Assert.Contains(new Run(data, tree.Hero, seed: 1).DrawRewards(), c => c.Id == "test");
    }

    // ---- Les points d'une partie ----

    [Fact]
    public void Points_count_the_cleared_floors_and_the_boss()
    {
        var run = new Run(Load(), HeroClass.Warrior, seed: 1);
        Assert.Equal(0, run.SkillPoints);
        run.Enter(0);
        Assert.Equal(1, run.SkillPoints);
        run.Enter(0);
        Assert.Equal(1, run.SkillPoints); // Le boss n'est pas encore vaincu.
        Assert.False(run.IsOver);

        var combat = run.StartCombat();
        combat.Start();
        while (combat.Outcome == CombatOutcome.Ongoing)
        {
            var card = combat.Hand.FirstOrDefault(c => combat.CanPlay(c, combat.Enemies[0]) == PlayCheck.Ok);
            if (card is null) combat.EndTurn();
            else combat.PlayCard(card, combat.Enemies[0]);
        }
        Assert.True(run.IsOver);
        Assert.Equal(2 + 2, run.SkillPoints);
    }

    [Fact]
    public void A_lost_floor_gives_nothing()
    {
        var run = new Run(Load(), HeroClass.Warrior, seed: 1);
        run.Enter(0);
        run.Enter(0);
        var combat = run.StartCombat();
        combat.Start();
        while (combat.Outcome == CombatOutcome.Ongoing) combat.EndTurn();
        Assert.True(run.IsOver);
        Assert.Equal(1, run.SkillPoints);
    }

    // ---- La sauvegarde ----

    [Fact]
    public void Progress_survives_a_save()
    {
        var progress = new Progress();
        progress.Of(HeroClass.Mage).Earned = 7;
        progress.Of(HeroClass.Mage).Skills.Add("a");

        var loaded = Progress.Parse(progress.ToJson());
        Assert.Equal(7, loaded.Of(HeroClass.Mage).Earned);
        Assert.Equal(["a"], loaded.Of(HeroClass.Mage).Skills);
        Assert.Equal(0, loaded.Of(HeroClass.Warrior).Earned); // Chaque classe a ses points.
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{ \"heroes\": ")]
    public void A_broken_save_is_reported(string json) =>
        Assert.Throws<JsonException>(() => Progress.Parse(json));

    // ---- Les fautes dans setup.json ----

    [Theory]
    [InlineData("\"cost\": 0, \"row\": 1, \"column\": 0, \"maxHp\": 1", "cost")]
    [InlineData("\"cost\": 1, \"row\": 1, \"column\": 0", "n'apporte rien")]
    [InlineData("\"cost\": 1, \"row\": 0, \"column\": 1, \"maxHp\": 1", "même place")]
    [InlineData("\"cost\": 1, \"row\": 1, \"column\": 0, \"maxHp\": 1, \"requires\": [\"z\"]", "« z »")]
    [InlineData("\"cost\": 1, \"row\": 0, \"column\": 0, \"maxHp\": 1, \"requires\": [\"a\"]", "plus haute")]
    [InlineData("\"cost\": 1, \"row\": 1, \"column\": 0, \"card\": \"dragon\"", "dragon")]
    [InlineData("\"cost\": 1, \"row\": 1, \"column\": 0, \"card\": \"stoke\"", "pools")]
    public void Broken_trees_are_reported(string fields, string expectedInMessage)
    {
        var tree = $$"""
            [ { "id": "a", "name": "A", "icon": "", "cost": 1, "row": 0, "column": 1, "maxHp": 5 },
              { "id": "b", "name": "B", "icon": "", {{fields}} } ]
            """;
        var error = Assert.Throws<InvalidDataException>(() => Load(tree));
        Assert.Contains(expectedInMessage, error.Message);
    }

    // ---- Les vrais arbres ----

    public static TheoryData<HeroClass> Heroes =>
        [.. GameData.Parse(Read("cards.json"), Read("enemies.json"), Read("setup.json")).Setup.Heroes.Select(h => h.Class)];

    [Theory]
    [MemberData(nameof(Heroes))]
    public void Every_real_tree_can_be_completed(HeroClass heroClass)
    {
        var hero = GameData.Parse(Read("cards.json"), Read("enemies.json"), Read("setup.json")).HeroOf(heroClass);
        var tree = new SkillTree(hero, new HeroProgress { Earned = hero.Skills.Sum(s => s.Cost) });
        Assert.All(tree.Skills.OrderBy(s => s.Row), skill => Assert.True(tree.Buy(skill), skill.Id));
        Assert.Equal(0, tree.Points);
    }
    
    [Fact]
    public void Resetting_the_tree_gives_every_point_back()
    {
        var tree = TreeWith(points: 5);
        Buy(tree, "a");
        Buy(tree, "b");
        tree.Reset();
        Assert.Equal(5, tree.Points);
        Assert.Equal(SkillState.Available, tree.StateOf(Skill(tree, "a")));
        Assert.Equal(SkillState.Locked, tree.StateOf(Skill(tree, "b")));
    }
}
