using UnityEngine;
using UnityEngine.SceneManagement;
using System;
using System.Threading.Tasks;
using System.Collections.Generic;

[DefaultExecutionOrder(-1000)]
public class GameManager : MonoBehaviour
{
    public Action<GameState> OnGameStateChanged;

    public static GameManager Instance;

    public PlayerAuthentication Authentication;

    [Header("Service Groups")]
    [SerializeField] private bool createGameFlowServices = true;
    [SerializeField] private bool createCloudServices = true;
    [SerializeField] private bool createCombatServices = true;
    [SerializeField] private bool createEnemyServices = true;
    [SerializeField] private bool createPresentationServices = true;
    [SerializeField] private bool createOptimizationServices = true;
    [SerializeField] private bool createDebugServices = true;

    [Header("Service Settings")]
    [SerializeField] private EquipmentDropTable equipmentDropTable;
    [SerializeField] private List<Pooler.Pool> enemyPools = new();

    [SerializeField] private InventoryManager inventory = new();
    public InventoryManager Inventory => inventory;

    private PlayerPersistentStatManager persistentStatManager;
    private CurrencyManager currencyManager;
    private CloudSaveCurrencyStorage currencyStorage;
    private ControllerSpawner controllerSpawner;
    private DebugManager debugManager;
    private CombinationManager combinations;
    private SpellCombinationInput spellInput;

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
        SceneManager.sceneLoaded += HandleSceneLoaded;
        InitializeCombatServices();
        InitializeEnemyServices();
        InitializeGameFlowServices();
        InitializePresentationServices();
        InitializeOptimizationServices();
        InitializeDebugServices();
    }

    private async void Start()
    {
        if (Instance != this)
            return;

        try
        {
            inventory.Bind(playerController);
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
        if (!createGameFlowServices) return;
        GameObject services = CreateServiceGroup("Game Flow Services");
        services.AddComponent<MissionManager>();
        services.SetActive(true);
    }

    private async Task InitializeCloudServices()
    {
        if (!createCloudServices) return;
        GameObject services = CreateServiceGroup("Cloud Services");
        var statStorage = services.AddComponent<CloudSavePersistentStatStorage>();
        var inventoryStorage = services.AddComponent<CloudSaveInventoryStorage>();
        currencyStorage = services.AddComponent<CloudSaveCurrencyStorage>();
        currencyManager = services.AddComponent<CurrencyManager>();
        persistentStatManager = services.AddComponent<PlayerPersistentStatManager>();
        persistentStatManager.Initialize(statStorage);
        if (debugManager != null)
            debugManager.Initialize(persistentStatManager, currencyStorage);
        services.SetActive(true);

        Authentication ??= new PlayerAuthentication();
        await Authentication.SignInAsync();
        if (this == null || !isActiveAndEnabled) return;

        await LoadInventoryAsync(inventoryStorage);
        if (this == null || !isActiveAndEnabled) return;

        if (playerController != null)
            await persistentStatManager.InitializeAsync(playerController);
        if (this == null || !isActiveAndEnabled) return;

        string playerId = Authentication.PlayerId;
        CurrencyData balances = await currencyStorage.LoadAsync();
        if (this == null || !isActiveAndEnabled || currencyManager == null ||
            Authentication.PlayerId != playerId) return;

        currencyManager.Essence.Balance = balances.Essence.Balance;
        currencyManager.Aether.Balance = balances.Aether.Balance;
    }

    private async Task LoadInventoryAsync(CloudSaveInventoryStorage storage)
    {
        string playerId = Authentication.PlayerId;
        try
        {
            InventoryData owned = await storage.LoadAsync();
            if (this != null && isActiveAndEnabled && Authentication.PlayerId == playerId)
                inventory.Load(owned);
        }
        catch (Exception exception)
        {
            // A missing inventory during rollout must not block balances or purchased levels.
            if (this != null) Debug.LogException(exception, this);
        }
    }

    private void InitializeCombatServices()
    {
        if (!createCombatServices) return;
        GameObject services = CreateServiceGroup("Combat Services");
        var interactions = services.AddComponent<EntityManager>();
        var equipment = services.AddComponent<EquipmentManager>();
        equipment.Initialize(equipmentDropTable);
        var rewards = services.AddComponent<RewardManager>();
        rewards.Initialize(interactions, equipment);
        combinations = services.AddComponent<CombinationManager>();
        spellInput = services.AddComponent<SpellCombinationInput>();
        BindSpellServices();
        services.SetActive(true);
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (playerController != null) return;

        GetPlayerController();
        inventory.Bind(playerController);
        if (combinations && spellInput) BindSpellServices();
    }

    private void BindSpellServices()
    {
        combinations.Initialize(playerController);
        spellInput.Initialize(playerController, combinations);
    }

    private void InitializeEnemyServices()
    {
        if (!createEnemyServices) return;
        GameObject services = CreateServiceGroup("Enemy Services");
        var pooler = services.AddComponent<Pooler>();
        pooler.pools = enemyPools;
        controllerSpawner = services.AddComponent<ControllerSpawner>();
        services.AddComponent<EnemyManager>();
        services.AddComponent<EnemySetup>();
        services.SetActive(true);
    }

    private void InitializePresentationServices()
    {
        if (!createPresentationServices) return;
        GameObject services = CreateServiceGroup("Presentation Services");
        services.AddComponent<EffectsManager>();
        services.AddComponent<AudioManager>();
        services.SetActive(true);
    }

    private void InitializeOptimizationServices()
    {
        if (!createOptimizationServices) return;
        GameObject services = CreateServiceGroup("Optimization Services");
        var optimization = services.AddComponent<OptimizationManager>();
        optimization.Initialize(controllerSpawner, playerController != null ? playerController.transform : null);
        services.SetActive(true);
    }

    private void InitializeDebugServices()
    {
        if (!createDebugServices) return;
        GameObject services = CreateServiceGroup("Debug Services");
        debugManager = services.AddComponent<DebugManager>();
        services.SetActive(true);
    }

    private GameObject CreateServiceGroup(string groupName)
    {
        var services = new GameObject(groupName);
        services.SetActive(false);
        services.transform.SetParent(transform, false);
        return services;
    }
}
