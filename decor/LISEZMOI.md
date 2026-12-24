# Le décor « ruines magiques »

Ouvre `decor/Decor.tscn` dans Godot : tout le décor est là, indépendant du combat. Touche **F6** pour lancer cette scène seule.

| Nœud | Ce que c'est | À régler dans l'Inspecteur |
|---|---|---|
| `Background` | L'image peinte, `assets/decor/background.png` | `Texture`, pour changer de décor |
| `Portal`, `Runes` | Brume et runes de l'arche, en shader | *Material > Shader Parameters* : `tint`, `strength` |
| `Water`, `Ripples` | Filet d'eau et ronds dans la flaque, en shader | `speed`, `strength`, `columns` |
| `Spider` | Araignée dessinée et animée par `Spider.cs` | `Path` (son trajet), `Speed`, `Body`, `Rim` |
| `TorchLeft`, `TorchRight`, `TorchFar` | Trois exemplaires de `Torch.tscn` | `Position`, `Flicker` |
| `Fog` | Brume au sol, en shader | `density` |
| `Shade` | Assombrit le bas pour garder les cartes lisibles | `Texture` |

Un **shader** (`.gdshader`) est un petit programme que la carte graphique exécute pour chaque pixel. `UV` donne la position dans le rectangle (de 0 à 1), `TIME` les secondes écoulées, `COLOR` la couleur à produire. Ouvre `ripples.gdshader` en premier : c'est le plus court.

L'orbe de mana est `decor/orb.gdshader`, posé sur `Energy/Orb` dans `scenes/Combat.tscn`. Les boutons en pierre sont dans `scenes/theme.tres`.

## Trois essais

1. Déplace une torche, puis duplique-la (Ctrl+D).
2. Ajoute des points à `Path` sur `Spider`, puis passe `Speed` à 120.
3. Change `tint` sur `Portal` et `Runes` pour un portail violet.

## Crédits et licences

- `assets/decor/background.png` : d'après « gate.png » de **JAP**, https://opengameart.org/content/fortress-backgroundstoryboard-image, licence **CC BY-SA 3.0** (https://creativecommons.org/licenses/by-sa/3.0/). Modifications : mur élargi, sol ajouté, couleurs et lumières refaites. L'image modifiée reste sous CC BY-SA 3.0 : si tu publies le jeu, garde cette mention et laisse l'image réutilisable sous la même licence.
- Boutons, runes, torche, halo, araignée et shaders : créés pour ce projet, sans licence tierce.
