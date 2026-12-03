using UnityEngine;
using System;
using System.Threading.Tasks;

public class GameManager : MonoBehaviour
{
    public Action<GameState> OnGameStateChanged;

    public static GameManager Instance;

    public PlayerAuthentication Authentication;

    [Header("Game Flow")]
    [SerializeField] private MissionManager missionManager;

    [Header("Player Data and Cloud")]
    [SerializeField] private PlayerPersistentStatManager persistentStatManager;
    [SerializeField] private CurrencyManager currencyManager;
    [SerializeField] private CloudSaveCurrencyStorage currencyStorage;

    [Header("Combat, Equipment and Rewards")]
    [SerializeField] private EntityManager entityManager;
    [SerializeField] private EquipmentManager equipmentManager;
    [SerializeField] private RewardManager rewardManager;

    [Header("Enemy Spawning and Pooling")]
    [SerializeField] private Pooler pooler;
    [SerializeField] private ControllerSpawner controllerSpawner;
    [SerializeField] private EnemyManager enemyManager;
    [SerializeField] private EnemySetup enemySetup;

    [Header("Presentation")]
    [SerializeField] private EffectsManager effectsManager;
    [SerializeField] private AudioManager audioManager;

    [Header("Optimization")]
    [SerializeField] private OptimizationManager optimizationManager;

    [Header("Debugging")]
    [SerializeField] private DebugManager debugManager;

    [SerializeField]
    private GameState gameState;
    public GameState GameState
    {
        get { return gameState; }
        set 
        { 
            if (gameState == value)
                return;

            gameState = value;
            OnGameStateChanged?.Invoke(gameState);
        }
    }

    public PlayerController playerController;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
            return;
        }
        GetPlayerController();

    }

    private async void Start()
    {
        if (Instance != this)
            return;

        InitializeGameFlowServices();
        InitializeCombatServices();
        InitializeEnemyServices();
        InitializePresentationServices();
        InitializeOptimizationServices();
        InitializeDebugServices();

        try
        {
            await InitializeCloudServices();
        }
        catch (Exception exception)
        {
            if (this != null)
            {
                Debug.LogError("Cloud service initialization failed. Check the Services project link, storage references and cloud records. Gameplay will use its available local data.", this);
                Debug.LogException(exception, this);
            }
        }

        if (this != null && isActiveAndEnabled)
            GameState = GameState.Playing;
    }

    private void GetPlayerController()
    {
        if (playerController != null) return;
        GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
        if (playerObject != null)
        {
            playerController = playerObject.GetComponent<PlayerController>();
        }
    }

    private void InitializeGameFlowServices()
    {
        missionManager = ResolveManager(missionManager);
    }

    private async Task InitializeCloudServices()
    {
        Authentication ??= new PlayerAuthentication();
        persistentStatManager = ResolveManager(persistentStatManager);
        currencyManager = ResolveManager(currencyManager);
        await Authentication.SignInAsync();
        if (this == null || !isActiveAndEnabled) return;

        await InitializePersistentStatManager();
        if (this == null || !isActiveAndEnabled) return;

        if (currencyManager != null && currencyStorage != null)
        {
            string playerId = Authentication.PlayerId;
            CurrencyData balances = await currencyStorage.LoadAsync();
            if (this == null || !isActiveAndEnabled || currencyManager == null ||
                Authentication.PlayerId != playerId) return;

            currencyManager.Essence.Balance = balances.Essence.Balance;
            currencyManager.Aether.Balance = balances.Aether.Balance;
        }
    }

    private async Task InitializePersistentStatManager()
    {
        if (persistentStatManager != null && persistentStatManager.isActiveAndEnabled && playerController != null)
            await persistentStatManager.InitializeAsync(playerController);
    }

    private void InitializeCombatServices()
    {
        entityManager = entityManager != null ? entityManager : EntityManager.Instance;
        equipmentManager = ResolveManager(equipmentManager);
        InitializeRewardsManager();
    }

    private void InitializeRewardsManager()
    {
        rewardManager = ResolveManager(rewardManager);
    }

    private void InitializeEnemyServices()
    {
        pooler = ResolveManager(pooler);
        enemyManager = ResolveManager(enemyManager);
        controllerSpawner = enemyManager != null
            ? enemyManager.GetComponent<ControllerSpawner>()
            : ResolveManager(controllerSpawner);
        enemySetup = ResolveManager(enemySetup);
    }

    private void InitializePresentationServices()
    {
        effectsManager = ResolveManager(effectsManager);
        audioManager = ResolveManager(audioManager);
    }

    private void InitializeOptimizationServices()
    {
        // OptimizationManager owns the DistanceManager and AnimationLodManager lifecycle.
        optimizationManager = ResolveManager(optimizationManager);
    }

    private void InitializeDebugServices()
    {
        debugManager = ResolveManager(debugManager);
    }

    private T ResolveManager<T>(T configured) where T : Component
    {
        if (configured != null)
        {
            if (!configured.gameObject.scene.IsValid())
                throw new InvalidOperationException($"Assign a scene or child component for {typeof(T).Name}, rather than a prefab asset.");
            return configured;
        }
        T child = GetComponentInChildren<T>();
        return child != null ? child : FindFirstObjectByType<T>();
    }
}
