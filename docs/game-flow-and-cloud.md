# Game Flow, Cloud Services & Missions (`Assets/Scripts/Game/` & `CloudCode/`)

Technical reference for startup orchestration, UGS Authentication / Cloud Save / Cloud Code, persistent stat transactions, level-up rewards, optimization management, and mission lifecycles.

## 1. Composition Root & Game State

- [GameManager.cs](../Assets/Scripts/Game/Managers/GameManager.cs) (`[DefaultExecutionOrder(-1000)]`) is a `DontDestroyOnLoad` singleton. It creates disabled child service-group GameObjects, calls `Initialize(...)`, activates each group, runs async cloud initialization in `Start()`, and transitions [GameState.cs](../Assets/Scripts/Game/Managers/GameState.cs) (`MainMenu`, `Playing`, `Paused`) to `Playing` (firing `OnGameStateChanged`).
- [OptimizationManager.cs](../Assets/Scripts/Game/Managers/OptimizationManager.cs) polls `animationLod` every `Update()` and creates/destroys a child `"Animation LOD"` GameObject holding `DistanceManager` and `AnimationLodManager`.

## 2. Cloud Authentication, Persistence & Transactions

```mermaid
sequenceDiagram
    participant GM as GameManager
    participant Auth as PlayerAuthentication
    participant Init as PlayerDataInitializer
    participant CC as CloudCode JS
    participant CS as CloudSave (Protected)
    participant PSM as PlayerPersistentStatManager

    GM->>Auth: SignInAsync()
    Auth->>Auth: UnityServices.InitializeAsync() + SignInAnonymouslyAsync()
    Auth->>Init: InitializeAsync()
    Init->>CC: InitializePlayerData
    CC->>CS: Provision inventory, currencies & persistentStatLevel
    GM->>PSM: InitializeAsync(playerController)
    PSM->>CC: GetPersistentStats
    CC-->>PSM: Levels + Profile
    PSM->>PSM: Apply PersistentStat modifier to EntityManager
```

### Client Components (`Assets/Scripts/Game/`)
- [PlayerAuthentication.cs](../Assets/Scripts/Game/Managers/PlayerAuthentication.cs) & [PlayerDataInitializer.cs](../Assets/Scripts/Game/Managers/PlayerDataInitializer.cs): Plain C# classes initializing Unity Services, signing in anonymously, and calling Cloud Code `"InitializePlayerData"`.
- [PlayerDataStorage.cs](../Assets/Scripts/Game/Managers/PlayerDataStorage.cs): Abstract `MonoBehaviour` base providing `GetAuthenticatedPlayerId()`.
  - [CloudSaveCurrencyStorage.cs](../Assets/Scripts/Game/Managers/CloudSaveCurrencyStorage.cs): Loads protected Cloud Save key `"currencies"` into `CurrencyData` (`Essence` & `Aether` balances) for [CurrencyManager.cs](../Assets/Scripts/Game/Managers/CurrencyManager.cs).
  - [CloudSavePersistentStatStorage.cs](../Assets/Scripts/Game/Managers/CloudSavePersistentStatStorage.cs): Calls Cloud Code `"GetPersistentStats"` and builds `PersistentStat` via `PersistentStatSnapshot.Read(...)`.
  - [PlayerPrefsPersistentStatStorage.cs](../Assets/Scripts/Game/Managers/PlayerPrefsPersistentStatStorage.cs): Local fallback storage (`PlayerPrefs`); *currently unused by `GameManager` and does not populate `Stats` bonuses*.
- [PersistentStatManager.cs](../Assets/Scripts/Game/Managers/PersistentStatManager.cs) (defines `PlayerPersistentStatManager`) & [PersistentStatSnapshot.cs](../Assets/Scripts/Game/Managers/PersistentStatSnapshot.cs): Owns the active `PersistentStat`, computes `Stats` bonuses (`level * profileGain`), applies them to `playerController` via `EntityManager.Instance`, and triggers upgrades through [TransactionManager.cs](../Assets/Scripts/Game/Managers/TransactionManager.cs).
- [TransactionContext.cs](../Assets/Scripts/Game/Transactions/TransactionContext.cs) & [TransactionValidation.cs](../Assets/Scripts/Game/Transactions/TransactionValidation.cs): Request/response DTOs for `"ProcessTransaction"`.

### Inventory and fighting stances

Cloud Code creates the protected `inventory` record on first sign-in or when an older account lacks it. Its initial value is `{"weapons":["ice","fire"],"stances":["boxing"],"spells":["iceSpike","slow"]}`. Existing records retain their owned IDs. Publish the updated `InitializePlayerData` endpoint before using the new client with a live account.

`GameManager.Instance.Inventory.Owned` exposes the three read-only collections. The starter inventory is available offline while `IsLoaded` is false. The Inventory section on `Manager.prefab` maps IDs to local assets. The player starts with Ice equipped. Ownership and the current loadout are separate. Use `TryEquipWeapon("fire")`, `TryEquipStance("boxing")`, or `TryRegisterActiveSpell("iceSpike")` for ownership-checked commands. Passive spells require explicit activation. These commands do not change the protected inventory or persist a loadout.

Boxing uses 1× for every multiplier. To add a style, create a **Combat → Stance** asset, give it a unique stable ID, adjust its multipliers and add it to the manager’s Stances list. Grant the ID in the protected record through trusted account provisioning. Unknown IDs remain in the account but cannot resolve to a local asset. Stances apply once after base, level and modifier values are combined. Switching stance preserves the fraction of health remaining. Animation clips continue to use the existing Boxing controller.

### Server-Side Cloud Code (`CloudCode/`)
- [InitializePlayerData.js](../CloudCode/InitializePlayerData.js): Creates or validates protected player keys `inventory`, `currencies` (`{ essence: 0, aether: 0 }`) and `persistentStatLevel` (13 stat keys at `0`), migrating and cleaning up legacy keys (`persistentStats`, `persistentStatBonuses`) using optimistic write locks.
- [GetPersistentStats.js](../CloudCode/GetPersistentStats.js): Reads protected `persistentStatLevel` and private custom config `persistentStatRules` (`persistentStatProfile`, `persistentStatUpgradePrices`).
- [ProcessTransaction.js](../CloudCode/ProcessTransaction.js): Validates `type === "PersistentStat"`, checks `costs[level]` against `currencies.essence`, rejects cleanly with `"MaxValueReached"` or `"InsufficientEssence"`, or atomically writes both `currencies` and `persistentStatLevel` in one `setProtectedItemBatch` using write locks (`"Accepted"`).
- [persistentStatProfile.json](../CloudCode/persistentStatProfile.json) & [persistentStatUpgradePrices.example.json](../CloudCode/persistentStatUpgradePrices.example.json): Config payloads for the 13 persistent stat gains and Essence upgrade price curves; unit tests live in `CloudCode/Tests/`.

## 3. Equipment & Level-Up Rewards

- [EquipmentManager.cs](../Assets/Scripts/Game/Managers/EquipmentManager.cs): Wraps `EquipmentDropTable` to roll random `Equipment` (overall or by `Rarity`).
- [RewardManager.cs](../Assets/Scripts/Game/Managers/RewardManager.cs): Subscribes to `EntityManager.OnControllerLeveledUp`, generates 3 random `Equipment` options per level-up, maintains a per-`Controller` `Queue<IReadOnlyList<Equipment>>` for multi-level-ups, emits `OnRewardsGenerated`, and applies the chosen option via `EntityManager.AddEquipment` when `SelectReward(controller, equipment)` is called (emitting `OnRewardSelected`).

- [RewardDisplay.cs](../Assets/Scripts/Presentation/UI/RewardDisplay.cs) shows three rune icons at the bottom of the screen. Clicking an icon previews its stat gains and replaces any open preview. Clicking the previewed icon again equips the rune and clears the preview before the next queued choice appears.

## 4. Missions (`Assets/Scripts/Game/Missions/`)

```mermaid
stateDiagram-v2
    [*] --> ReadyState
    ReadyState --> RunningState: StartMission() when Playing
    RunningState --> CompletedState: CompleteMission()
    RunningState --> FailedState: FailMission() / OnPlayerDied
    RunningState --> AbortedState: AbortMission()
    CompletedState --> ReadyState: ResetMission()
    FailedState --> ReadyState: ResetMission()
    AbortedState --> ReadyState: ResetMission()
```

- [MissionManager.cs](../Assets/Scripts/Game/Missions/MissionManager.cs): Discovers all concrete `Mission` subclasses via reflection, spawns the selected mission as a child GameObject (defaulting to `EndlessWaves` in `Start()`), subscribes to `playerController.OnControllerDied` while running, tracks `LastResult` ([MissionResult.cs](../Assets/Scripts/Game/Missions/MissionResult.cs)), and exposes `OnMissionSelected`, `OnMissionStarted`, and `OnMissionCompleted`. *(Note: `StartMission()` currently contains a temporary `subscribedPlayer.entity.AddHealth(300);` call.)*
- [Mission.cs](../Assets/Scripts/Game/Missions/Mission.cs) & [MissionState.cs](../Assets/Scripts/Game/Missions/MissionState.cs): Abstract base attaching an `EnemyManager` component on `Awake()`, owning the 5 `MissionState`s, and forwarding `Update`/`FixedUpdate`.

| Mission | File | Implemented Behavior |
| --- | --- | --- |
| `EndlessWaves` | [EndlessWaves.cs](../Assets/Scripts/Game/Missions/MissionTypes/EndlessWaves.cs) | Spawns escalating waves (`enemiesPerWave = 5`, Boss every 5th wave) on reachable NavMesh triangles outside camera frustum; advances on wave clear or `waveInterval` (`10 s`). *Bug: calls `GetComponent<ControllerSpawner>()` on the Mission GO where none is attached.* |
| `MobTest` | [MobTest.cs](../Assets/Scripts/Game/Missions/MissionTypes/MobTest.cs) | Manual debug/test spawner supporting `mobType`, `level`, `summonCount`, `spawnDistance`, and `combatGroups` ([MobTestEditor.cs](../Assets/Scripts/Game/Missions/Editor/MobTestEditor.cs)). |
| `Exterminate` | [Exterminate.cs](../Assets/Scripts/Game/Missions/MissionTypes/Exterminate.cs) | Spawns 5 `Normal` enemies near `Vector3.zero` on start; *lacks kill tracking or completion trigger*. |
| `Survival` | [Survival.cs](../Assets/Scripts/Game/Missions/MissionTypes/Survival.cs) | Tracks `SurvivalTime` while running; *lacks enemy spawning and completion logic*. |

Editor inspection for `MissionManager` is provided by [MissionEditor.cs](../Assets/Scripts/Game/Missions/Editor/MissionEditor.cs) (`MissionManagerEditor`).
