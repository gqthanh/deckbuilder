namespace Deckbuilder.Core;

/// <summary>Photo d'une créature à un instant donné. L'affichage ne lit que ça pendant les animations.</summary>
public sealed record CreatureState(int Hp, int MaxHp, int Block, IReadOnlyDictionary<Status, int> Statuses);

/// <summary>Ce que le héros et les ennemis ont en commun.</summary>
public abstract class Creature(string name, int maxHp, int? hp = null)
{
    private readonly Dictionary<Status, int> _statuses = [];

    public string Name { get; } = name;
    public int MaxHp { get; } = maxHp;
    public int Hp { get; private set; } = hp ?? maxHp;
    public int Block { get; private set; }
    public bool IsAlive => Hp > 0;

    public int Get(Status status) => _statuses.GetValueOrDefault(status);

    public CreatureState Snapshot() => new(Hp, MaxHp, Block, new Dictionary<Status, int>(_statuses));

    // Les mutations sont « internal » : seul Core peut modifier l'état du combat.
    // L'affichage peut le lire, mais pas tricher.

    internal void SetBlock(int value) => Block = Math.Max(0, value);

    internal void LoseHp(int amount) => Hp = Math.Clamp(Hp - amount, 0, MaxHp);
    
    internal void RestoreHp(int amount) => Hp = Math.Clamp(Hp + amount, 0, MaxHp);

    internal void AddStatus(Status status, int amount)
    {
        var value = Get(status) + amount;
        if (value == 0) _statuses.Remove(status);
        else _statuses[status] = value;
    }
}

public sealed class Player(HeroData data, int? hp = null) : Creature(data.Name, data.MaxHp, hp)
{
    public HeroData Data { get; } = data;
}

public sealed class Enemy(EnemyData data) : Creature(data.Name, data.MaxHp)
{
    private int _moveIndex;

    public EnemyData Data { get; } = data;

    /// <summary>L'action annoncée au joueur, exécutée à la fin de son tour.</summary>
    public EnemyMove NextMove => Data.Moves[_moveIndex];

    internal void AdvanceMove() => _moveIndex = (_moveIndex + 1) % Data.Moves.Count;
}
