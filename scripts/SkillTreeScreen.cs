using Deckbuilder.Core;
using Godot;

namespace Deckbuilder;

/// <summary>
/// L'arbre d'un héros. Comme la carte du donjon, cet écran ne décide de rien : il dessine
/// l'état de SkillTree et lui transmet le nœud cliqué.
/// </summary>
public partial class SkillTreeScreen : Control
{
    private static readonly Color Open = new("ffe0a8");
    private static readonly Color Closed = new(1, 1, 1, 0.25f);

    [Export] public PackedScene NodeScene { get; set; } = null!;

    private GameData _data = null!;
    private SkillTree _tree = null!;
    private HeroView _hero = null!;
    private Control _nodes = null!;

    public override void _Ready()
    {
        _nodes = GetNode<Control>("%Nodes");
        GetNode<Button>("%BackButton").Pressed += () => GetTree().ChangeSceneToFile("res://scenes/HeroSelect.tscn");
        GetNode<Button>("%ResetButton").Pressed += Reset;
        
        _data = Game.LoadData();
        _tree = Game.TreeOf(_data.HeroOf(Game.TreeClass));
        GetNode<ExperienceBar>("%Experience").Display(_tree.Level);
        _hero = HeroViews.AddTo(GetNode("%HeroSlot"), new Player(_tree.Hero));
        Refresh();
    }

    private void Buy(SkillData skill)
    {
        if (!_tree.Buy(skill)) return;
        Game.SaveProgress();
        Refresh();
    }

    private void Reset()
    {
        _tree.Reset();
        Game.SaveProgress();
        Refresh();
    }

    /// <summary>Efface tout et redessine : un achat change les points, les liens et plusieurs nœuds.</summary>
    private void Refresh()
    {
        GetNode<Label>("%Points").Text = $"Points : {_tree.Points}";
        GetNode<Label>("%Stats").Text = $"{_tree.Hero.Energy} énergie, {_tree.Hero.CardsPerTurn} cartes par tour";
        _hero.Show(new Player(_tree.Hero).Snapshot());

        foreach (var child in _nodes.GetChildren()) child.QueueFree();

        // Les liens d'abord : les nœuds, ajoutés après, passent devant.
        foreach (var skill in _tree.Skills)
            foreach (var required in _tree.Skills.Where(s => skill.Requires.Contains(s.Id)))
                AddLink(required, skill);
        foreach (var skill in _tree.Skills) AddNode(skill);
    }

    private void AddLink(SkillData from, SkillData to)
    {
        var open = _tree.StateOf(from) == SkillState.Owned;
        _nodes.AddChild(new Line2D
        {
            Points = [Center(from), Center(to)],
            Width = open ? 5 : 3,
            DefaultColor = open ? Open : Closed,
            Antialiased = true,
        });
    }

    private void AddNode(SkillData skill)
    {
        var node = NodeScene.Instantiate<SkillNode>();
        _nodes.AddChild(node); // Avant Setup : _Ready doit avoir eu lieu.
        node.Setup(skill, _tree.StateOf(skill), _data);
        node.Position = Center(skill) - node.Size / 2;
        node.Pressed += () => Buy(skill);
    }

    /// <summary>Répartit les colonnes en largeur et les lignes en hauteur, selon la taille de l'arbre.</summary>
    private Vector2 Center(SkillData skill) => new(
        _nodes.Size.X * (skill.Column + 0.5f) / (_tree.Skills.Max(s => s.Column) + 1),
        _nodes.Size.Y * (skill.Row + 0.5f) / (_tree.Skills.Max(s => s.Row) + 1));
}
