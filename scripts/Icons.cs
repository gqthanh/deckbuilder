using Deckbuilder.Core;
using Godot;

namespace Deckbuilder;

/// <summary>Le lien entre les règles et les images. Core ne connaît que des noms d'icônes.</summary>
public static class Icons
{
    private const string Unknown = "perspective-dice-six-faces-random";

    public static readonly Color Ember = new("ff9a4d");
    public static readonly Color Steel = new("8fc4d8");
    public static readonly Color Pain = new("ff6b5e");
    public static readonly Color Frost = new("5fd0ff");
    public static readonly Color Heal = new("7fd88a");

    public static Texture2D Load(string name)
    {
        var path = $"res://assets/icons/{name}.svg";
        if (ResourceLoader.Exists(path)) return GD.Load<Texture2D>(path);

        GD.PushWarning($"Icône introuvable : {path}");
        return GD.Load<Texture2D>($"res://assets/icons/{Unknown}.svg");
    }

    public static (string Icon, Color Color) Of(Status status) => status switch
    {
        Status.Strength => ("biceps", new Color("ffc861")),
        Status.Vulnerable => ("broken-shield", new Color("d98cff")),
        Status.Weak => ("despair", new Color("9fc68a")),
        Status.Burn => ("flame", Ember),
        Status.Thorn => ("thorny-vine", Pain),
        Status.Frost => ("snowflake-1", Frost),
        _ => (Unknown, Colors.White),
    };
    
    /// <summary>Le nom et la couleur d'une rareté, les mêmes pour les cartes et les reliques.</summary>
    public static (string Name, Color Color) Of(Rarity rarity) => rarity switch
    {
        Rarity.Rare => ("Rare", new Color("4a90e2")),
        Rarity.Epic => ("Épique", new Color("a855f7")),
        Rarity.Legendary => ("Légendaire", new Color("ff9f1c")),
        _ => ("Commune", new Color("9aa0a6")),
    };

    /// <summary>Une petite icône suivie d'un nombre, avec une bulle d'aide.</summary>
    public static Control Badge(string icon, Color color, string text, string tooltip, int size = 26)
    {
        var box = new HBoxContainer { TooltipText = tooltip, MouseFilter = Control.MouseFilterEnum.Stop };
        box.AddThemeConstantOverride("separation", 3);
        box.AddChild(new TextureRect
        {
            Texture = Load(icon),
            SelfModulate = color,
            CustomMinimumSize = new Vector2(size, size),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        });
        box.AddChild(new Label
        {
            Text = text,
            ThemeTypeVariation = "NumberLabel",
            VerticalAlignment = VerticalAlignment.Center,
        });
        return box;
    }
}
