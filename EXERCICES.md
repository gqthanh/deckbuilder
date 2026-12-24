# Exercices

Du plus simple au plus complet. Chacun ajoute une couche : les données, puis les règles, puis l'écran. Les solutions sont dans `SOLUTIONS.md`.

Pour tester une carte tout de suite, mets-en 5 exemplaires dans le deck de `data/setup.json` et réduis les autres.

## 1. Une carte, sans code

Crée **Mur de braises** : coût 2, compétence, 8 d'armure et 3 Brûlure à tous les ennemis. Icône : `fire-shield`.

- Où : `data/cards.json`, puis le deck dans `data/setup.json`.
- Réussi si : la carte se joue sans demander de cible, et `dotnet test tests` passe.
- À observer : écris exprès `"amout"` au lieu de `"amount"`, puis lance le jeu.

## 2. Un ennemi, sans code

Crée une **Chauve-souris de braise** : 20 PV, icône `bat`. Elle alterne une attaque de 3 × 2 et une action qui pose 2 Brûlure au joueur. Ajoute-la au combat.

- Où : `data/enemies.json` et `data/setup.json`.
- Réussi si : les trois ennemis tiennent à l'écran et l'intention change à chaque tour.
- Question : `"scope": "target"` désigne qui, quand c'est un ennemi qui agit ? Regarde `EffectContext` et `Combat.RunEnemyTurn`.

## 3. Un nouvel effet, en C#

Crée l'effet `energy`, puis la carte **Étincelle** : coût 0, compétence, gagne 1 énergie, pioche 1 carte, épuise. Icône : `electric`.

- Où : une classe et une ligne `[JsonDerivedType]` dans `core/Effects.cs`, une méthode dans `core/Combat.cs`.
- Commence par le test, dans `tests/CombatTests.cs`.
- Réussi si : l'énergie peut dépasser 3, et tu n'as touché à aucun fichier de `scripts/`. Demande-toi pourquoi l'écran se met quand même à jour.

## 4. Un nouvel état, qui change une règle

Crée l'état **Épines** : quand une créature qui en porte subit une attaque, l'attaquant perd autant de PV, coup par coup, en ignorant l'armure. Puis la carte **Ronces** : coût 1, pouvoir, gagne 3 Épines. Icône : `thorny-vine`.

- Où : `core/Status.cs`, `core/Combat.cs`, et `Icons.Of` dans `scripts/Icons.cs`.
- Le piège : que se passe-t-il si le loup meurt au premier coup d'une attaque triple ? Écris ce test.
- Réussi si : tuer le dernier ennemi avec les Épines donne la victoire.

## 5. Un morceau d'interface

Un clic sur la défausse affiche la liste des cartes qu'elle contient ; un second clic la ferme.

- Dans l'éditeur : ouvre `scenes/Combat.tscn`, ajoute un `PanelContainer` nommé `PileList` avec un `Label` nommé `PileText` à l'intérieur. Place-le au-dessus de la défausse, rends-le invisible (l'œil dans le panneau *Scène*) et active le nom unique sur les deux.
- Dans `scripts/CombatScreen.cs` : branche le signal `GuiInput` du nœud `%DiscardPile`.
- Réussi si : « Frappe » en trois exemplaires apparaît comme `3 × Frappe`.
- Pour aller plus loin : fais pareil pour la pioche, triée par nom. Pourquoi ne faut-il pas montrer son ordre réel ?
