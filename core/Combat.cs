namespace Deckbuilder.Core;

public enum CombatOutcome { Ongoing, Victory, Defeat }

public enum PlayCheck { Ok, CombatOver, NotInHand, NotEnoughEnergy, TargetRequired }

/// <summary>
/// Un combat complet, sans une ligne d'affichage. On le pilote avec trois méthodes :
/// Start, PlayCard et EndTurn. Il raconte ce qui se passe par l'événement Happened.
/// </summary>
public sealed class Combat
{
    public const int MaxHandSize = 10;

    private readonly Random _random;
    private readonly List<Enemy> _enemies;
    private readonly List<Card> _drawPile;
    private readonly List<Card> _hand = [];
    private readonly List<Card> _discardPile = [];
    private readonly List<Card> _exhaustPile = [];
    private readonly List<Relic> _relics;
    /// <summary>L'action en cours a gelé un ennemi. Le passif l'apprendra quand elle sera finie.</summary>
    private bool _enemyFrozen;
    public event Action<CombatEvent>? Happened;

    public Player Player { get; }
    public IReadOnlyList<Enemy> Enemies => _enemies;
    public IReadOnlyList<Card> DrawPile => _drawPile;
    public IReadOnlyList<Card> Hand => _hand;
    public IReadOnlyList<Card> DiscardPile => _discardPile;
    public IReadOnlyList<Card> ExhaustPile => _exhaustPile;
    /// <summary>Dans l'ordre où elles ont été trouvées. C'est aussi l'ordre où elles agissent.</summary>
    public IReadOnlyList<Relic> Relics => _relics;
    public int Energy { get; private set; }
    /// <summary>Berserker : le bonus est en cours. Chaleur froide : elle a déjà servi ce tour.</summary>
    public bool PassiveActive { get; private set; }
    public int Turn { get; private set; }
    public CombatOutcome Outcome { get; private set; } = CombatOutcome.Ongoing;

    public Combat(HeroData hero, IEnumerable<CardData> deck, IEnumerable<EnemyData> enemies, int seed, int? heroHp = null, IEnumerable<RelicData>? relics = null)
    {
        _random = new Random(seed);
        _relics = (relics ?? []).Select(relic => new Relic(relic)).ToList();
        Player = new Player(hero, heroHp);
        _enemies = enemies.Select(e => new Enemy(e)).ToList();
        _drawPile = deck.Select(c => new Card(c)).ToList();
        Shuffle(_drawPile);
    }

    // ---- Ce que le joueur peut faire ------------------------------------------------

    public void Start()
    {
        if (Turn > 0) throw new InvalidOperationException("Le combat a déjà commencé.");
        StartPlayerTurn();
        Player.Data.Passive?.HpChanged(this);
        
        // Après le début du tour, qui remet l'armure et l'énergie à leur valeur de départ.
        RunEffects(Player.Data.StartEffects, new EffectContext(this, Player, null));
        
        foreach (var enemy in _enemies)
            RunEffects(enemy.Data.StartEffects, new EffectContext(this, enemy, Player));
        TriggerRelics(RelicTrigger.CombatStart);
    }

    public PlayCheck CanPlay(Card card, Creature? target)
    {
        if (Outcome != CombatOutcome.Ongoing) return PlayCheck.CombatOver;
        if (!_hand.Contains(card)) return PlayCheck.NotInHand;
        if (card.Data.Cost > Energy) return PlayCheck.NotEnoughEnergy;
        if (card.Data.NeedsTarget && target is not Enemy { IsAlive: true }) return PlayCheck.TargetRequired;
        return PlayCheck.Ok;
    }

    public PlayCheck PlayCard(Card card, Creature? target = null)
    {
        var check = CanPlay(card, target);
        if (check != PlayCheck.Ok) return check;

        _hand.Remove(card);
        Raise(new CardPlayed(card, target));
        SetEnergy(Energy - card.Data.Cost);

        // La carte n'est rangée qu'après ses effets : elle ne peut pas se repiocher elle-même.
        RunEffects(card.Data.Effects, new EffectContext(this, Player, target));
        (card.Data.LeavesCombat ? _exhaustPile : _discardPile).Add(card);
        RaisePiles();
        if (card.Data.Type == CardType.Attack) TriggerRelics(RelicTrigger.AttackPlayed);
        if (card.Data.Type == CardType.Skill) TriggerRelics(RelicTrigger.SkillPlayed);
        return check;
    }

    public void EndTurn()
    {
        if (Outcome != CombatOutcome.Ongoing) return;

        _discardPile.AddRange(_hand);
        _hand.Clear();
        Raise(new HandDiscarded());
        RaisePiles();

        RunEnemyTurn();
        if (Outcome == CombatOutcome.Ongoing) StartPlayerTurn();
    }

    // ---- Déroulement des tours ------------------------------------------------------

    private void StartPlayerTurn()
    {
        Turn++;
        Raise(new PlayerTurnStarted(Turn));
        Player.Data.Passive?.TurnStarted(this);
        ClearBlock(Player);
        TickBurn(Player);
        if (Outcome != CombatOutcome.Ongoing) return;

        SetEnergy(Player.Data.Energy);
        Draw(Player.Data.CardsPerTurn);
        TriggerRelics(RelicTrigger.TurnStart);
    }

    private void RunEnemyTurn()
    {
        // Un état que les ennemis posent maintenant ne doit pas s'user avant d'avoir servi :
        // on ne fait donc diminuer que ceux que le joueur portait déjà.
        var playerStatusesBefore = Player.Snapshot().Statuses;

        foreach (var enemy in _enemies.Where(e => e.IsAlive).ToList())
        {
            ClearBlock(enemy);
            TickBurn(enemy);
            if (Outcome != CombatOutcome.Ongoing) return;
            if (!enemy.IsAlive) continue;

            var move = enemy.NextMove;
            Raise(new EnemyActing(enemy, move));

            RunEffects(move.Effects, new EffectContext(this, enemy, Player));

            if (Outcome != CombatOutcome.Ongoing) return;
            enemy.AdvanceMove();
        }

        foreach (var status in new[] { Status.Vulnerable, Status.Weak })
        {
            if (playerStatusesBefore.ContainsKey(status)) WearOff(Player, status);
            foreach (var enemy in _enemies.Where(e => e.IsAlive)) WearOff(enemy, status);
        }
    }

    private void RunEffects(IReadOnlyList<Effect> effects, EffectContext context)
    {
        foreach (var effect in effects)
        {
            if (Outcome != CombatOutcome.Ongoing || !context.Source.IsAlive) return;
            effect.Apply(context);
        }

        // Le Gel n'a servi que si l'action contenait une attaque. Sinon, il attend la suivante.
        var frost = context.Source.Get(Status.Frost);
        // On retire le gel
        if (frost > 0 && effects.Any(e => e.IsAttack)) ApplyStatus(context.Source, Status.Frost, -frost); 
        TellFrozen();
    }
    
    /// <summary>
    /// À la fin d'une action seulement : une carte qui gèle tout le monde pose son Gel ennemi
    /// par ennemi, et le passif ne doit pas s'intercaler au milieu.
    /// </summary>
    private void TellFrozen()
    {
        if (!_enemyFrozen) return;
        _enemyFrozen = false;
        if (Outcome == CombatOutcome.Ongoing) Player.Data.Passive?.EnemyFrozen(this);
    }
    
    /// <summary>Prévient les reliques qu'un moment du combat est arrivé.</summary>
    private void TriggerRelics(RelicTrigger trigger)
    {
        foreach (var relic in _relics.Where(relic => relic.Data.Trigger == trigger))
        {
            if (Outcome != CombatOutcome.Ongoing) return;

            var acts = relic.Tick();
            Raise(new RelicTicked(relic, relic.Count, acts));
            if (!acts) continue;

            // Sans passer par RunEffects : une relique n'est pas une action du héros, elle ne consomme pas son Gel.
            var context = new EffectContext(this, Player, null);
            foreach (var effect in relic.Data.Effects)
                if (Outcome == CombatOutcome.Ongoing) effect.Apply(context);
            TellFrozen();
        }
    }

    private void WearOff(Creature creature, Status status)
    {
        if (creature.Get(status) > 0) ApplyStatus(creature, status, -1);
    }

    private void TickBurn(Creature creature)
    {
        var burn = creature.Get(Status.Burn);
        if (burn <= 0) return;

        creature.LoseHp(burn);
        creature.AddStatus(Status.Burn, -1);
        Raise(new BurnTicked(creature, burn, creature.Snapshot()));
        CheckDeath(creature);
    }

    // ---- Opérations à la disposition des effets ---------------------------------------

    internal IReadOnlyList<Creature> OpponentsOf(Creature source) =>
        source is Player ? _enemies.Where(e => e.IsAlive).ToList() : [Player];
    
    /// <summary>Tout le camp d'une créature, elle comprise.</summary>
    internal IReadOnlyList<Creature> AlliesOf(Creature source) =>
        source is Player ? [Player] : _enemies.Where(e => e.IsAlive).ToList();

    internal void DealAttackDamage(Creature source, Creature target, int baseDamage)
    {
        if (Outcome != CombatOutcome.Ongoing || !target.IsAlive || !source.IsAlive) return;

        var thorns = target.Get(Status.Thorn); // Avant le coup : il peut réveiller le Berserker, sans se piquer dessus.
        var damage = DamageRules.Compute(baseDamage, source, target);
        var blocked = Math.Min(target.Block, damage);
        var hpLost = Math.Min(target.Hp, damage - blocked);
        target.SetBlock(target.Block - blocked);
        target.LoseHp(hpLost);
        Raise(new AttackLanded(target, hpLost, blocked, target.Snapshot()));
        CheckDeath(target);
        
        if (thorns <= 0 || Outcome != CombatOutcome.Ongoing) return;
        source.LoseHp(thorns);
        Raise(new AttackLanded(source, thorns, 0, source.Snapshot()));
        CheckDeath(source);
    }

    internal void GainBlock(Creature creature, int amount)
    {
        creature.SetBlock(creature.Block + amount);
        Raise(new BlockChanged(creature, amount, creature.Snapshot()));
    }

    internal void Heal(Creature creature, int amount)
    {
        // Un soin ne ressuscite personne, et ne dépasse pas les PV maximum.
        var healed = Math.Min(amount, creature.MaxHp - creature.Hp);
        if (!creature.IsAlive || healed <= 0) return;

        creature.RestoreHp(healed);
        Raise(new Healed(creature, healed, creature.Snapshot()));
        if (creature is Player) Player.Data.Passive?.HpChanged(this);
    }

    internal void ApplyStatus(Creature creature, Status status, int amount)
    {
        creature.AddStatus(status, amount);
        Raise(new StatusChanged(creature, status, amount, creature.Snapshot()));
        if (creature is Enemy && status == Status.Frost && amount > 0) _enemyFrozen = true;
    }
    
    internal void SetPassive(bool active)
    {
        if (PassiveActive == active) return;
        PassiveActive = active;
        Raise(new PassiveChanged(Player.Data.Passive!, active));
        if (active) TriggerRelics(RelicTrigger.PassiveAwake);
    }

    internal void Draw(int count)
    {
        for (var i = 0; i < count && _hand.Count < MaxHandSize; i++)
        {
            if (_drawPile.Count == 0) ReshuffleDiscard();
            if (_drawPile.Count == 0) return; // Toutes les cartes sont déjà en main.

            var card = _drawPile[^1];
            _drawPile.RemoveAt(_drawPile.Count - 1);
            _hand.Add(card);
            Raise(new CardDrawn(card));
            RaisePiles();
        }
    }

    internal void GainEnergy(int amount)
    {
        SetEnergy(Energy + amount);
    }

    // ---- Petits utilitaires -----------------------------------------------------------

    private void CheckDeath(Creature creature)
    {
        if (Outcome != CombatOutcome.Ongoing) return;
        if (creature.IsAlive)
        {
            if (creature is Player) Player.Data.Passive?.HpChanged(this);
            return;
        }
        Raise(new CreatureDied(creature));

        if (creature is Player)
        {
            End(CombatOutcome.Defeat);
            return;
        }

        // Une relique peut achever d'autres ennemis, donc finir le combat avant nous.
        TriggerRelics(RelicTrigger.EnemyDied);
        if (Outcome != CombatOutcome.Ongoing || _enemies.Any(e => e.IsAlive)) return;

        // Avant End : une fois le combat fini, plus aucun effet n'agit.
        TriggerRelics(RelicTrigger.Victory);
        End(CombatOutcome.Victory);
    }

    private void End(CombatOutcome outcome)
    {
        Outcome = outcome;
        Raise(new CombatEnded(outcome == CombatOutcome.Victory));
    }

    private void ClearBlock(Creature creature)
    {
        if (creature.Block == 0) return;
        creature.SetBlock(0);
        Raise(new BlockChanged(creature, 0, creature.Snapshot()));
    }

    private void SetEnergy(int value)
    {
        Energy = value;
        Raise(new EnergyChanged(Energy));
    }

    private void ReshuffleDiscard()
    {
        if (_discardPile.Count == 0) return;
        _drawPile.AddRange(_discardPile);
        _discardPile.Clear();
        Shuffle(_drawPile);
        Raise(new DeckShuffled());
        RaisePiles();
    }

    private void Shuffle(List<Card> cards) =>
        _random.Shuffle(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(cards));

    private void RaisePiles() =>
        Raise(new PilesChanged(_drawPile.Count, _discardPile.Count, _exhaustPile.Count));

    private void Raise(CombatEvent e) => Happened?.Invoke(e);
}
