using UnityEngine;

[CreateAssetMenu(fileName = "EnemyProgression", menuName = "Missions/Enemy Group Progression")]
public sealed class EnemyGroupProgressionProfile : ScriptableObject
{
    [SerializeField] private EnemyType enemyType;
    [SerializeField, Min(1)] private int firstWave = 1;
    [Tooltip("Spawn every N waves, starting on First Wave.")]
    [SerializeField, Min(1)] private int waveInterval = 1;
    [SerializeField, Min(0.1f)] private float engagementDistance = 15f;
    [SerializeField, Min(0.1f)] private float attackRange = 2f;

    [Header("Progression by wave number (starting at 1)")]
    [SerializeField] private AnimationCurve spawnCount = AnimationCurve.Linear(1f, 5f, 26f, 30f);
    [SerializeField] private AnimationCurve enemyLevel = AnimationCurve.Linear(1f, 1f, 30f, 30f);
    [Tooltip("Maximum followers of this type, including survivors from previous waves.")]
    [SerializeField] private AnimationCurve engagementLimit = AnimationCurve.Linear(1f, 3f, 30f, 10f);
    [Tooltip("Number of attackers allowed to begin an attack per cycle.")]
    [SerializeField] private AnimationCurve simultaneousAttackers = AnimationCurve.Linear(1f, 1f, 30f, 3f);
    [Tooltip("Scaled seconds between attack cycles.")]
    [SerializeField] private AnimationCurve attackInterval = AnimationCurve.Linear(1f, 1.5f, 30f, 1f);

    public EnemyType Type => enemyType;
    public float EngagementDistance => engagementDistance;
    public float AttackRange => attackRange;

    internal bool IsValid()
    {
        return firstWave >= 1 && waveInterval >= 1 && engagementDistance > 0f && attackRange > 0f &&
            spawnCount?.length > 0 && enemyLevel?.length > 0 && engagementLimit?.length > 0 &&
            simultaneousAttackers?.length > 0 && attackInterval?.length > 0;
    }

    internal WaveGroup Evaluate(int wave)
    {
        bool scheduled = wave >= firstWave && (wave - firstWave) % waveInterval == 0;
        int followers = Mathf.Max(1, Mathf.RoundToInt(engagementLimit.Evaluate(wave)));
        return new WaveGroup(
            enemyType,
            scheduled ? Mathf.Max(0, Mathf.RoundToInt(spawnCount.Evaluate(wave))) : 0,
            Mathf.Max(1, Mathf.RoundToInt(enemyLevel.Evaluate(wave))),
            followers,
            Mathf.Clamp(Mathf.RoundToInt(simultaneousAttackers.Evaluate(wave)), 1, followers),
            Mathf.Max(0.1f, attackInterval.Evaluate(wave))
        );
    }
}
