using Deckbuilder.Core;
using Godot;

namespace Deckbuilder;

/// <summary>Les reliques de la partie, dans l'ordre où elles ont été trouvées. La même barre sert sur tous les écrans.</summary>
public partial class RelicBar : HFlowContainer
{
    [Export] public PackedScene IconScene { get; set; } = null!;

    private readonly Dictionary<string, RelicIcon> _icons = [];
    private RelicIcon? _passive;

    /// <summary>Ajoute les reliques qui manquent. Celles qui sont déjà là gardent leur compteur.</summary>
    public void ShowRelics(Run run)
    {
        var wearer = new Player(run.Hero); // Un héros neuf : les textes montrent les valeurs de base.
        if (run.Hero.Passive is { } passive)
        {
            if (_passive is null)
            {
                _passive = IconScene.Instantiate<RelicIcon>();
                AddChild(_passive); // Avant Setup : _Ready doit avoir eu lieu.
                _passive.SetLit(false);
            }
            _passive.Setup(passive, wearer); // À chaque fois : une relique peut changer les PV maximum, donc le seuil.
        }
        foreach (var relic in run.Relics.Where(relic => !_icons.ContainsKey(relic.Id)))
        {
            var icon = IconScene.Instantiate<RelicIcon>();
            AddChild(icon); // Avant Setup : _Ready doit avoir eu lieu.
            icon.Setup(relic, wearer);
            _icons[relic.Id] = icon;
        }
    }

    public void Tick(RelicTicked tick)
    {
        var icon = _icons[tick.Relic.Data.Id];
        icon.SetCount(tick.Count);
        if (tick.Acted) icon.Pulse();
    }
    
    public void ShowPassive(bool active)
    {
        _passive?.SetLit(active);
        if (active) _passive?.Pulse();
    }
}
