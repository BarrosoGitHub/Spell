using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public sealed class EndlessWaves : Mission
{
    public event System.Action<int> OnWaveStarted;

    public bool IsBossWave { get; private set; }
    public int CurrentWave { get; private set; }
    public int EnemiesInWave { get; private set; }
    public int EnemiesRemaining => livingEnemies.Count;
    public float SurvivalTime { get; private set; }
    protected override float ElapsedTime => SurvivalTime;

    // Only the newest wave controls early advancement; older survivors remain managed by EnemyManager.
    private readonly HashSet<Controller> livingEnemies = new();
    private ControllerSpawner spawner;
    private Controller player;
    private EndlessWavesProfile profile;
    private WaveGenerator generator;
    private EnemyGroup[] enemyGroups;
    private Coroutine waves;
    private Camera gameplayCamera;
    private NavMeshTriangulation navigation;
    private readonly Plane[] cameraPlanes = new Plane[6];
    private NavMeshPath spawnPath;
    private Vector3[] spawnPositions;

    protected override void Awake()
    {
        spawnPath = new NavMeshPath();
        ReadyState.OnEnterState += ResetProgress;
        RunningState.OnEnterState += StartWaves;
        RunningState.OnUpdate += UpdateSurvival;
        RunningState.OnExitState += StopWaves;
        base.Awake();
        spawner = GetComponent<ControllerSpawner>();
    }

    private void OnEnable() => spawner.OnControllerDespawned += HandleEnemyDespawned;

    private void OnDisable()
    {
        if (State == RunningState) AbortMission();
        spawner.OnControllerDespawned -= HandleEnemyDespawned;
    }

    public void Initialize(EndlessWavesProfile waveProfile)
    {
        profile = waveProfile;
    }

    public override void StartMission()
    {
        if (!isActiveAndEnabled || State != ReadyState) return;
        if (profile == null)
        {
            Debug.LogError("Assign the Endless Waves profile on the Manager prefab.", this);
            return;
        }
        if (!profile.TryValidate(out string error))
        {
            Debug.LogError(error, profile);
            return;
        }

        player = GameManager.Instance != null ? GameManager.Instance.playerController : null;
        gameplayCamera = Camera.main;
        navigation = NavMesh.CalculateTriangulation();
        if (player == null || gameplayCamera == null || navigation.indices.Length < 3)
        {
            Debug.LogWarning("EndlessWaves requires a player, MainCamera and baked NavMesh.", this);
            return;
        }
        generator = new WaveGenerator(profile);
        if (!PrepareWave(1)) return;

        spawnPositions = new Vector3[profile.MaxLivingEnemies];
        enemyGroups = new EnemyGroup[profile.Groups.Count];
        base.StartMission();
    }

    private void ResetProgress()
    {
        CurrentWave = 0;
        IsBossWave = false;
        EnemiesInWave = 0;
        SurvivalTime = 0f;
    }

    private void StartWaves()
    {
        enemyManager.DespawnAllEnemiesAndStopCoroutines();
        livingEnemies.Clear();
        waves = StartCoroutine(RunWaves());
    }

    private bool PrepareWave(int wave)
    {
        if (generator.TryGenerate(wave)) return true;

        Debug.LogError($"Wave {wave} must spawn between 1 and {profile.MaxLivingEnemies} enemies. Check the group schedules and spawn curves.", profile);
        return false;
    }

    private IEnumerator RunWaves()
    {
        var retrySpawn = new WaitForSeconds(1f);
        while (State == RunningState)
        {
            // Reserve room for the whole wave, including its boss, before placing any enemies.
            while (spawner.SpawnedControllers.Count > profile.MaxLivingEnemies - generator.Count)
                yield return null;

            while (!TryFindSpawnPositions(generator.Count))
                yield return retrySpawn;

            if (!SpawnWave())
            {
                FailMission();
                yield break;
            }

            OnWaveStarted?.Invoke(CurrentWave);
            if (State != RunningState) yield break;

            float elapsed = 0f;
            while (livingEnemies.Count > 0 && elapsed < profile.WaveInterval)
            {
                yield return null;
                elapsed += Time.deltaTime;
            }

            if (!PrepareWave(CurrentWave + 1))
            {
                FailMission();
                yield break;
            }
        }
    }

    private bool SpawnWave()
    {
        livingEnemies.Clear();
        CurrentWave++;
        EnemiesInWave = generator.Count;
        IsBossWave = generator.HasBoss;

        int positionIndex = 0;
        for (int i = 0; i < generator.Groups.Count; i++)
        {
            WaveGroup group = generator.Groups[i];
            UpdateGroup(i, group);
            for (int j = 0; j < group.SpawnCount; j++)
            {
                Controller enemy = enemyManager.SpawnEnemy(
                    group.Type, spawnPositions[positionIndex], Quaternion.identity, group.Level);
                if (enemy == null)
                {
                    Debug.LogError($"EndlessWaves could not spawn a {group.Type} enemy. Check the enemy pool.", this);
                    return false;
                }
                livingEnemies.Add(enemy);
                positionIndex++;
            }
        }
        return true;
    }

    private void UpdateGroup(int index, WaveGroup plan)
    {
        EnemyGroup group = enemyGroups[index];
        if (group == null)
        {
            if (plan.SpawnCount == 0) return;

            EnemyGroupProgressionProfile settings = profile.Groups[index];
            group = new EnemyGroup(plan.Type, player, plan.EngagementLimit, settings.EngagementDistance,
                plan.SimultaneousAttackers, plan.AttackInterval, settings.AttackRange);
            enemyGroups[index] = group;
            enemyManager.AddEnemyGroup(group);
            return;
        }

        // Survivors keep their spawn level and share the current group's attack cadence.
        group.MaxNumberOfEnemies = plan.EngagementLimit;
        group.MaxNumberOfEnemiesThatCanEngageSimultaneously = plan.SimultaneousAttackers;
        group.AttackInterval = plan.AttackInterval;
    }

    private bool TryFindSpawnPositions(int spawnCount)
    {
        if (gameplayCamera == null || player == null) return false;
        float spawnClearance = profile.SpawnClearance;
        GeometryUtility.CalculateFrustumPlanes(gameplayCamera, cameraPlanes);
        if (!NavMesh.SamplePosition(player.transform.position, out NavMeshHit target, 3f, NavMesh.AllAreas))
            return false;

        for (int i = 0; i < spawnCount; i++)
        {
            float closestDistanceSquared = float.PositiveInfinity;
            for (int attempt = 0; attempt < 256; attempt++)
            {
                int triangle = Random.Range(0, navigation.indices.Length / 3) * 3;
                Vector3 a = navigation.vertices[navigation.indices[triangle]];
                Vector3 b = navigation.vertices[navigation.indices[triangle + 1]];
                Vector3 c = navigation.vertices[navigation.indices[triangle + 2]];
                float u = Mathf.Sqrt(Random.value);
                Vector3 position = (1f - u) * a + u * (1f - Random.value) * (b - c) + u * c;
                if (!NavMesh.SamplePosition(position, out NavMeshHit hit, 1f, NavMesh.AllAreas)) continue;
                position = hit.position;
                float distanceSquared = (position - player.transform.position).sqrMagnitude;
                if (distanceSquared >= closestDistanceSquared) continue;
                Bounds bounds = new Bounds(position + Vector3.up, Vector3.one * spawnClearance * 2f);
                if (GeometryUtility.TestPlanesAABB(cameraPlanes, bounds)) continue;
                bool overlaps = false;
                for (int j = 0; j < i; j++)
                    if ((spawnPositions[j] - position).sqrMagnitude < spawnClearance * spawnClearance)
                        overlaps = true;
                if (overlaps) continue;
                if (!NavMesh.CalculatePath(position, target.position, NavMesh.AllAreas, spawnPath)
                    || spawnPath.status != NavMeshPathStatus.PathComplete) continue;
                spawnPositions[i] = position;
                closestDistanceSquared = distanceSquared;
            }
            if (float.IsPositiveInfinity(closestDistanceSquared)) return false;
        }
        return true;
    }

    private void HandleEnemyDespawned(Controller enemy) => livingEnemies.Remove(enemy);

    private void UpdateSurvival()
    {
        if (player == null || !player.isActiveAndEnabled || player.entity.CurrentHealth <= 0f)
        {
            FailMission();
            return;
        }
        SurvivalTime += Time.deltaTime;
    }

    private void StopWaves()
    {
        if (waves != null) StopCoroutine(waves);
        waves = null;
        enemyManager.DespawnAllEnemiesAndStopCoroutines();
        livingEnemies.Clear();
        enemyGroups = null;
        generator = null;
        spawnPositions = null;
    }
}
