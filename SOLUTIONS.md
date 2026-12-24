# Solutions

Une façon de faire parmi d'autres. Essaie d'abord !

## 1. Mur de braises

Dans `data/cards.json` :

```json
{ "id": "ember_wall", "name": "Mur de braises", "cost": 2, "type": "skill", "icon": "fire-shield",
  "effects": [ { "type": "block", "amount": 8 },
               { "type": "status", "status": "burn", "amount": 3, "scope": "allOpponents" } ] }
```

Puis `"ember_wall": 1` dans le deck de `data/setup.json`. Avec `"amout"`, le jeu affiche l'erreur et sa ligne, grâce à `UnmappedMemberHandling` dans `GameData.cs`.

## 2. Chauve-souris de braise

Dans `data/enemies.json` :

```json
{ "id": "ember_bat", "name": "Chauve-souris de braise", "maxHp": 20, "icon": "bat",
  "moves": [
    { "name": "Piqué", "effects": [ { "type": "damage", "amount": 3, "times": 2 } ] },
    { "name": "Pluie d'étincelles", "effects": [ { "type": "status", "status": "burn", "amount": 2 } ] }
  ] }
```

Puis `"ember_bat"` dans `enemies` de `data/setup.json`. Pour un ennemi, `target` désigne le joueur : `RunEnemyTurn` crée l'`EffectContext` avec l'ennemi comme source et `Player` comme cible.

## 3. Effet energy

Dans `core/Effects.cs`, avec les autres attributs :

```csharp
[JsonDerivedType(typeof(EnergyEffect), "energy")]
```

et à la fin du fichier :

```csharp
public sealed record EnergyEffect(int Amount) : Effect
{
    public override void Apply(EffectContext context) => context.Combat.GainEnergy(Amount);

    public override string Describe(Creature source) => $"Gagne {Amount} énergie.";
}
```

Dans `core/Combat.cs`, à côté de `Draw` :

```csharp
    internal void GainEnergy(int amount) => SetEnergy(Energy + amount);
```

Le test :

```csharp
    [Fact]
    public void Energy_can_exceed_the_turn_maximum()
    {
        var combat = Begin(CardOf(0, new EnergyEffect(1)));
        Play(combat);
        Assert.Equal(4, combat.Energy);
    }
```

La carte :

```json
{ "id": "spark", "name": "Étincelle", "cost": 0, "type": "skill", "icon": "electric", "exhaust": true,
  "effects": [ { "type": "energy", "amount": 1 }, { "type": "draw", "amount": 1 } ] }
```

L'écran se met à jour tout seul parce que `SetEnergy` émet déjà `EnergyChanged`.

## 4. Épines

Dans `core/Status.cs`, ajoute `Thorns` à l'énumération, puis son nom et son aide :

```csharp
        Status.Thorns => "Épines",
```

```csharp
        Status.Thorns => "Quand cette créature est attaquée, l'attaquant perd autant de PV.",
```

Dans `core/Combat.cs`, remplace `DealAttackDamage` :

```csharp
    internal void DealAttackDamage(Creature source, Creature target, int baseDamage)
    {
        // Un attaquant tué par les Épines n'inflige pas ses coups suivants.
        if (Outcome != CombatOutcome.Ongoing || !target.IsAlive || !source.IsAlive) return;

        var damage = DamageRules.Compute(baseDamage, source, target);
        var blocked = Math.Min(target.Block, damage);
        var hpLost = Math.Min(target.Hp, damage - blocked);
        target.SetBlock(target.Block - blocked);
        target.LoseHp(hpLost);
        Raise(new AttackLanded(target, hpLost, blocked, target.Snapshot()));
        CheckDeath(target);

        var thorns = target.Get(Status.Thorns);
        if (thorns <= 0 || Outcome != CombatOutcome.Ongoing) return;
        source.LoseHp(thorns);
        Raise(new AttackLanded(source, thorns, 0, source.Snapshot()));
        CheckDeath(source);
    }
```

Dans `scripts/Icons.cs`, dans `Of` :

```csharp
        Status.Thorns => ("thorny-vine", new Color("8fce6a")),
```

Le test du piège :

```csharp
    [Fact]
    public void Thorns_kill_the_attacker_in_the_middle_of_its_attack()
    {
        var combat = Begin(CardOf(0, new StatusEffect(Status.Thorns, 3, Scope.Self)), 5, Dummy(3, new DamageEffect(5, Times: 3)));
        Play(combat);
        combat.EndTurn();
        Assert.Equal(45, combat.Player.Hp);
        Assert.Equal(CombatOutcome.Victory, combat.Outcome);
    }
```

La carte :

```json
{ "id": "brambles", "name": "Ronces", "cost": 1, "type": "power", "icon": "thorny-vine",
  "effects": [ { "type": "status", "status": "thorns", "amount": 3, "scope": "self" } ] }
```

Un ennemi tué ainsi agit encore pour les effets suivants de la même action (un bouclier après son attaque, par exemple). Pour l'éviter, `RunEffects` peut aussi s'arrêter quand `context.Source` est mort.

## 5. Liste de la défausse

Dans `_Ready` de `scripts/CombatScreen.cs`, à côté des autres signaux :

```csharp
        _discardPile.GuiInput += OnDiscardInput;
```

et dans la classe :

```csharp
    private void OnDiscardInput(InputEvent @event)
    {
        if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }) return;

        var lines = _combat.DiscardPile
            .GroupBy(card => card.Data.Name)
            .Select(group => $"{group.Count()} × {group.Key}");
        GetNode<Label>("%PileText").Text = _combat.DiscardPile.Count > 0 ? string.Join("\n", lines) : "Vide";

        var list = GetNode<Control>("%PileList");
        list.Visible = !list.Visible;
    }
```

Montrer l'ordre réel de la pioche révélerait les prochaines cartes : trie toujours avant d'afficher.
