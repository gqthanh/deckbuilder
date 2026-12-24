# Deckbuilder : premier combat jouable

Godot 4.8 (.NET), C#, un combat contre deux ennemis, 10 cartes. Le thème (un gardien de braise contre des créatures de cendre) est provisoire : il ne vit que dans `data/` et dans les icônes.

## Installer et lancer (Windows)

1. Installe le **SDK .NET 10, version x64** : https://dotnet.microsoft.com/download
2. Télécharge **Godot 4.8, édition « .NET »** : https://godotengine.org/download/windows/ (l'édition standard ne sait pas compiler du C#). Décompresse tout le dossier : `GodotSharp` doit rester à côté de l'exécutable. Il n'y a pas d'installateur.
3. Décompresse ce projet, lance Godot, clique sur **Importer** et choisis `project.godot`.
4. Appuie sur **F5**. La première compilation télécharge des paquets NuGet, donc il faut une connexion.

Pour éditer le C#, choisis ton IDE dans *Éditeur > Paramètres de l'éditeur > Dotnet > Editor*. Visual Studio doit être en version **2026** : la 2022 ne gère pas .NET 10. VS Code et Rider conviennent aussi.

## Jouer

- Glisse une carte sur un ennemi, ou clique la carte puis l'ennemi. Une carte sans cible se lâche au-dessus de la main.
- Clic droit ou Échap annule. **E** ou le bouton termine le tour.
- Au-dessus de chaque ennemi, tu vois ce qu'il fera à la fin de ton tour. Survole les icônes pour les détails.

## Comment c'est rangé

| Dossier | Contenu | Connaît Godot ? |
|---|---|---|
| `core/` | Les règles : `Combat`, `Effects`, `DamageRules` | Non, et le compilateur l'interdit |
| `data/` | Cartes, ennemis, deck de départ, en JSON | Non |
| `tests/` | Tests des règles et des données | Non |
| `scenes/` | Les écrans, à ouvrir dans l'éditeur Godot | Oui |
| `scripts/` | Le C# attaché aux scènes | Oui |
| `decor/` | Le décor animé du combat (voir `decor/LISEZMOI.md`) | Oui |

Quand tu joues une carte :

```
CombatScreen reçoit la souris
  -> combat.PlayCard(carte, cible)      les règles calculent tout, immédiatement
  -> des CombatEvent entrent dans une file
CombatScreen.PlayEvents les rejoue un par un, avec les animations
```

Les règles ne savent donc pas qu'un écran existe. C'est ce qui permet de tester 200 combats en une seconde, et plus tard de changer tout l'affichage sans toucher au jeu.

## Godot en sept idées

1. **Tout est un arbre de nœuds.** Un nœud a un rôle (`Label`, `TextureRect`, `Button`...). Ouvre `scenes/Combat.tscn` et regarde le panneau *Scène*.
2. **Une scène est un arbre enregistré et réutilisable.** `Card.tscn` est un modèle ; `HandView.Add` en crée un exemplaire avec `Instantiate`, puis `AddChild` le fait apparaître.
3. **Un script est attaché à un nœud et en hérite.** D'où `partial class CardView : Control`. `partial` est obligatoire : Godot génère l'autre moitié. Le fichier doit porter le nom de la classe.
4. **Godot appelle tes méthodes.** `_Ready` quand le nœud et ses enfants sont prêts, `_Input` à chaque geste, `_Draw` pour dessiner. Récupère les nœuds dans `_Ready`, pas dans le constructeur.
5. **Les signaux sont les événements de Godot.** `button.Pressed += ...` s'utilise comme en C#. `[Signal]` déclare les tiens, comme `CardView.Grabbed`.
6. **`GetNode<Label>("%Title")`** trouve un nœud par son nom unique (clic droit sur le nœud, option « nom unique », *Access as Unique Name* en anglais). Tu peux le déplacer dans l'arbre sans casser le code.
7. **`[Export]`** montre une propriété dans l'*Inspecteur*. **`Tween`** anime une propriété dans le temps, et `await ToSignal(...)` attend la fin sans bloquer le jeu.

Pour découvrir le code, lis dans cet ordre : `data/cards.json`, `core/Effects.cs`, `core/Combat.cs`, `scripts/CombatScreen.cs`, puis `scripts/CardView.cs`.

## Lancer les tests

Dans le dossier du projet :

```
dotnet test tests
```

Lance-les après chaque changement dans `data/` ou `core/` : ils signalent aussi les fautes de frappe dans les JSON.

La suite est dans `EXERCICES.md`.

## Crédits

- Icônes : [game-icons.net](https://game-icons.net), licence CC BY 3.0. Garde cette mention si tu publies le jeu.
- Polices : Alegreya Sans et Cinzel, licence OFL (textes dans `assets/fonts/`).
- Fond peint : d'après JAP (OpenGameArt), licence CC BY-SA 3.0, modifié. Détails dans `decor/LISEZMOI.md`.
