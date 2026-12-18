using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "EndlessWavesProfile", menuName = "Missions/Endless Waves")]
public sealed class EndlessWavesProfile : ScriptableObject
{
    [Tooltip("Seconds until the next wave. Clearing the current wave advances early.")]
    [SerializeField, Min(0.1f)] private float waveInterval = 10f;
    [SerializeField, Min(0.1f)] private float spawnClearance = 2f;
    [Tooltip("New waves wait until the entire batch fits alongside surviving enemies.")]
    [SerializeField, Min(1)] private int maxLivingEnemies = 64;
    [SerializeField] private EnemyGroupProgressionProfile[] groups = Array.Empty<EnemyGroupProgressionProfile>();

    public float WaveInterval => waveInterval;
    public float SpawnClearance => spawnClearance;
    public int MaxLivingEnemies => maxLivingEnemies;
    public IReadOnlyList<EnemyGroupProgressionProfile> Groups => groups;

    public bool TryValidate(out string error)
    {
        if (waveInterval <= 0f || spawnClearance <= 0f || maxLivingEnemies < 1)
        {
            error = "Set a positive wave interval, spawn clearance and living enemy limit.";
            return false;
        }
        if (groups == null || groups.Length == 0)
        {
            error = "Assign at least one enemy progression profile.";
            return false;
        }

        var types = new HashSet<EnemyType>();
        for (int i = 0; i < groups.Length; i++)
        {
            EnemyGroupProgressionProfile group = groups[i];
            if (group == null || !group.IsValid())
            {
                error = $"Check group {i + 1}. Assign a profile with positive timing, ranges and five populated curves.";
                return false;
            }
            if (!types.Add(group.Type))
            {
                error = $"Use one progression profile per enemy type. Duplicate group {group.Type}.";
                return false;
            }
        }

        error = null;
        return true;
    }
}
