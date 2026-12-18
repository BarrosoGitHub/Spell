using System.Collections.Generic;

public readonly struct WaveGroup
{
    public EnemyType Type { get; }
    public int SpawnCount { get; }
    public int Level { get; }
    public int EngagementLimit { get; }
    public int SimultaneousAttackers { get; }
    public float AttackInterval { get; }

    public WaveGroup(EnemyType type, int spawnCount, int level, int engagementLimit,
        int simultaneousAttackers, float attackInterval)
    {
        Type = type;
        SpawnCount = spawnCount;
        Level = level;
        EngagementLimit = engagementLimit;
        SimultaneousAttackers = simultaneousAttackers;
        AttackInterval = attackInterval;
    }
}

// Reuse one plan per mission. All spawn positions must be ready before applying it.
public sealed class WaveGenerator
{
    private readonly EndlessWavesProfile profile;
    private readonly WaveGroup[] groups;

    public IReadOnlyList<WaveGroup> Groups => groups;
    public int Count { get; private set; }
    public bool HasBoss { get; private set; }

    public WaveGenerator(EndlessWavesProfile profile)
    {
        this.profile = profile;
        groups = new WaveGroup[profile.Groups.Count];
    }

    public bool TryGenerate(int wave)
    {
        Count = 0;
        HasBoss = false;
        if (wave < 1) return false;

        for (int i = 0; i < groups.Length; i++)
        {
            WaveGroup group = profile.Groups[i].Evaluate(wave);
            groups[i] = group;
            if (group.SpawnCount > profile.MaxLivingEnemies - Count) return false;

            Count += group.SpawnCount;
            if (group.Type == EnemyType.Boss && group.SpawnCount > 0)
                HasBoss = true;
        }

        return Count > 0;
    }
}
