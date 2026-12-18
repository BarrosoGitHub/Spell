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
    participant Inv as InventoryManager
    participant Eq as EquippedManager
    participant PSM as PlayerPersistentStatManager

    GM->>Auth: SignInAsync()
    Auth->>Auth: UnityServices.InitializeAsync() + SignInAnonymouslyAsync()
    Auth->>Init: InitializeAsync()
    Init->>CC: InitializePlayerData
    CC->>CS: Provision inventory, equipped, currencies & persistentStatLevel
    GM->>Inv: LoadInventoryAsync()
    Inv->>CS: Load protected inventory
    GM->>Eq: InitializeAsync(playerController)
    Eq->>CS: Load protected equipped & apply to playerController
    GM->>PSM: InitializeAsync(playerController)
    PSM->>CC: GetPersistentStats
    CC-->>PSM: Levels + Profile
    PSM->>PSM: Apply PersistentStat modifier to EntityManager
```

### Client Components (`Assets/Scripts/Game/`)
- [PlayerAuthentication.cs](../Assets/Scripts/Game/Managers/PlayerAuthentication.cs) & [PlayerDataInitializer.cs](../Assets/Scripts/Game/Managers/PlayerDataInitializer.cs): Plain C# classes initializing Unity Services, signing in anonymously, and calling Cloud Code `"InitializePlayerData"`. Inventory, equipment and storage share sign-in checks through `PlayerAuthentication`. [ItemIds](../Assets/Scripts/Game/Managers/ItemIds.cs) validates inventory and loadout identifiers.
- [PlayerDataStorage.cs](../Assets/Scripts/Game/Managers/PlayerDataStorage.cs): Abstract `MonoBehaviour` base providing `GetAuthenticatedPlayerId()`.
  - [CloudSaveCurrencyStorage.cs](../Assets/Scripts/Game/Managers/CloudSaveCurrencyStorage.cs): Loads protected Cloud Save key `"currencies"` into `CurrencyData` (`Essence` & `Aether` balances) for [CurrencyManager.cs](../Assets/Scripts/Game/Managers/CurrencyManager.cs).
  - [CloudSaveInventoryStorage.cs](../Assets/Scripts/Game/Managers/CloudSaveInventoryStorage.cs): Loads protected Cloud Save key `"inventory"` (`weapons`, `stances`, `skills`) into [InventoryData.cs](../Assets/Scripts/Game/Managers/InventoryData.cs) for [InventoryManager.cs](../Assets/Scripts/Game/Managers/InventoryManager.cs).
  - [CloudSaveEquippedStorage.cs](../Assets/Scripts/Game/Managers/CloudSaveEquippedStorage.cs): Loads protected Cloud Save key `"equipped"` (`weapon`, `stance`, `skills`) into [EquippedData.cs](../Assets/Scripts/Game/Managers/EquippedData.cs) and persists validated changes through Cloud Code `"SetEquipped"` for [EquippedManager.cs](../Assets/Scripts/Game/Managers/EquippedManager.cs).
  - [CloudSavePersistentStatStorage.cs](../Assets/Scripts/Game/Managers/CloudSavePersistentStatStorage.cs): Calls Cloud Code `"GetPersistentStats"` and builds `PersistentStat` via `PersistentStatSnapshot.Read(...)`.
  - [PlayerPrefsPersistentStatStorage.cs](../Assets/Scripts/Game/Managers/PlayerPrefsPersistentStatStorage.cs): Local fallback storage (`PlayerPrefs`); *currently unused by `GameManager` and does not populate `Stats` bonuses*.
- [PersistentStatManager.cs](../Assets/Scripts/Game/Managers/PersistentStatManager.cs) (defines `PlayerPersistentStatManager`) & [PersistentStatSnapshot.cs](../Assets/Scripts/Game/Managers/PersistentStatSnapshot.cs): Owns the active `PersistentStat`, computes `Stats` bonuses (`level * profileGain`), applies them to `playerController` via `EntityManager.Instance`, and triggers upgrades through [TransactionManager.cs](../Assets/Scripts/Game/Managers/TransactionManager.cs).
- [TransactionContext.cs](../Assets/Scripts/Game/Transactions/TransactionContext.cs) & [TransactionValidation.cs](../Assets/Scripts/Game/Transactions/TransactionValidation.cs): Request/response DTOs for `"ProcessTransaction"`.

### Mission menu

The inventory shows Lightning, Poison and Water as planned weapons, and Muay Thai, Karate, Kung Fu, Taekwondo and Capoeira as planned stances. These dimmed cards are display-only. They never enter the loadout, stat preview or cloud save. Ice, Fire, Earth and Boxing remain available through the existing catalog.

The game flow group creates `MissionMenu` when presentation is enabled. Start runs the selected mission once startup finishes. The menu hides during a run and returns on completion, failure or abort. Starting again resets that same mission. Inventory shows owned weapons, stances and skills. The stats table shows level-adjusted base values, weapon damage scaling, permanent upgrades, other modifiers (runes and buffs), stance bonuses and final values before target defense. Each column shows the change from the previous step, including percentage effects. Selecting a different weapon or stance previews those values without applying them. Back discards edits. Apply sends the full selection through `EquippedManager`. Starter data can be changed for the session when signed out or when both protected records are confirmed absent for the same signed-in player. A partial record or failed read does not qualify for the signed-in fallback. Restart after publishing both scripts to provision and load cloud data. Online save failures leave the selection open for retry.

### Inventory, Equipped Loadout & Fighting Stances

Store [stanceProfiles.json](../CloudCode/stanceProfiles.json) as a JSON object in Cloud Save Game Data, default access, custom item `stanceRules`, key `stanceProfiles`. The client reads profiles on inventory load, keyed by stable stance ID. Only owned, locally implemented stances can use the values. Missing profiles use the local asset. The equipped player record continues to store the stance ID. Boxing uses 1.10× attack speed and adds 25 percentage points of multishot after scaling. Muay Thai and Kung Fu have neutral entries reserved for later.

Cloud Code creates the protected `inventory` and `equipped` records on first sign-in or when an older account lacks them (and migrates legacy `inventory.spells` to `inventory.skills`). Their initial values are `{"weapons":["ice","fire","earth"],"stances":["boxing"],"skills":["iceSpike","slow"]}` and `{"weapon":"ice","stance":"boxing","skills":["iceSpike","slow"]}`. Players owning both Ice and Fire receive Earth on initialization. Existing records retain their owned IDs and saved selections. Publish the updated `InitializePlayerData` and new `SetEquipped` endpoints before using the updated client with a live account. In Unity Dashboard, open `SetEquipped` → Details → Script Parameters. Add one required JSON parameter named `equipped` (lowercase), save it and publish the version in the client environment. Pasting JavaScript alone can leave this table empty, causing a 422 when the script validates `params.equipped`. `InitializePlayerData` takes no parameters.

`GameManager` creates separate `InventoryManager` and `EquippedManager` `MonoBehaviour`s under `Cloud Services` (exposed via `GameManager.Instance.Inventory` and `GameManager.Instance.Equipped`), alongside `CurrencyManager` and `PlayerPersistentStatManager`. `InventoryManager.Owned` exposes the owned `Weapons`, `Stances`, and `Skills` collections, and [InventoryCatalog.cs](../Assets/Scripts/Game/Managers/InventoryCatalog.cs) (serialized on `Manager.prefab`) maps IDs to local assets. Starter defaults are available offline while `IsLoaded` is false, and `EquippedManager` binds to `PlayerController` on startup and scene loads to apply the current weapon, stance, and active/passive skills.

Use `EquippedManager` selection commands (`SelectWeaponAsync`, `SelectStanceAsync`, `SelectSkillAsync`, `DeselectSkillAsync`, `ToggleSkillAsync`, `SetSkillsAsync`, `SetEquippedAsync`) to change the active loadout; each validates ownership locally and persists through Cloud Code `"SetEquipped"`, which verifies ownership against protected `inventory` before updating protected `equipped`.

Boxing uses 1× for every multiplier. To add a style, create a **Combat → Stance** asset, give it a unique stable ID, adjust its multipliers and add it to the catalog's Stances list. Grant the ID in the protected `inventory` record through trusted account provisioning. Unknown IDs remain in the account but cannot resolve to a local asset. Stances apply once after base, level and modifier values are combined. Switching stance preserves the fraction of health remaining. Animation clips continue to use the existing Boxing controller.

### Server-Side Cloud Code (`CloudCode/`)
- [InitializePlayerData.js](../CloudCode/InitializePlayerData.js): Creates or validates protected player keys `inventory`, `equipped`, `currencies` (`{ essence: 0, aether: 0 }`) and `persistentStatLevel` (13 stat keys at `0`), migrating legacy `inventory.spells` -> `inventory.skills` and cleaning up legacy stat keys (`persistentStats`, `persistentStatBonuses`) using optimistic write locks.
- [SetEquipped.js](../CloudCode/SetEquipped.js): Validates the requested `{ weapon, stance, skills }` loadout against the player's protected `inventory` and atomically writes protected `equipped` using optimistic write locks.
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
| `EndlessWaves` | [EndlessWaves.cs](../Assets/Scripts/Game/Missions/MissionTypes/EndlessWaves.cs) | Uses the [wave profiles](#tuning-endless-waves) to spawn groups on reachable NavMesh triangles outside the camera frustum. Clearing the latest wave early skips the rest of the timer. |
| `MobTest` | [MobTest.cs](../Assets/Scripts/Game/Missions/MissionTypes/MobTest.cs) | Manual debug/test spawner supporting `mobType`, `level`, `summonCount`, `spawnDistance`, and `combatGroups` ([MobTestEditor.cs](../Assets/Scripts/Game/Missions/Editor/MobTestEditor.cs)). |
| `Exterminate` | [Exterminate.cs](../Assets/Scripts/Game/Missions/MissionTypes/Exterminate.cs) | Spawns 5 `Normal` enemies near `Vector3.zero` on start; *lacks kill tracking or completion trigger*. |
| `Survival` | [Survival.cs](../Assets/Scripts/Game/Missions/MissionTypes/Survival.cs) | Tracks `SurvivalTime` while running; *lacks enemy spawning and completion logic*. |

### Tuning Endless Waves

Select [EndlessWavesProfile.asset](../Assets/Scriptable%20Objects/Missions/EndlessWaves/EndlessWavesProfile.asset) in the Project window. Change **Wave number** in the Inspector preview to check the roster, levels, attack cadence and remaining capacity without starting a mission. The [Manager prefab](../Assets/Prefab/Manager.prefab) passes this profile to each new Endless Waves mission. To try a separate difficulty, duplicate the profile and the group assets you want to change, update the group references, then assign the new profile on Manager.

Each [group asset](../Assets/Scriptable%20Objects/Missions/EndlessWaves/) has a first wave and a repeat interval in waves. Set those to 4 and 2 to spawn Tanks on waves 4, 6, 8 and so on. The horizontal axis on all five curves is the absolute wave number, starting at 1. Counts, levels and limits round to integers. Attack interval is in scaled seconds. The shipped curves hold their last value after the final key. To extend progression beyond wave 30, add later keys.

| Wave | Normal | Mutated | Tank | Boss | Total |
| --- | ---: | ---: | ---: | ---: | ---: |
| 1 | 5 | 0 | 0 | 0 | 5 |
| 2 | 6 | 1 | 0 | 0 | 7 |
| 4 | 8 | 2 | 1 | 0 | 11 |
| 5 | 9 | 2 | 0 | 1 | 12 |
| 10 | 14 | 4 | 2 | 1 | 21 |
| 15 | 19 | 6 | 0 | 2 | 27 |
| 20 | 24 | 8 | 4 | 2 | 38 |
| 30 | 30 | 10 | 5 | 3 | 48 |

[WaveGenerator](../Assets/Scripts/Game/Missions/Waves/WaveGenerator.cs) evaluates the same rules in the preview and during play. Use one profile per enemy type and keep at least one spawn on every wave. An empty or oversized wave gives a configuration error. The mission waits for enough free slots to spawn the full batch. For example, wave 30 waits until at most 16 older enemies remain under the default cap of 64. The mission interval is 10 scaled seconds and the spawn clearance is 2 world units.

The engagement limit controls how many enemies of a type can follow the player. Simultaneous attackers control how many of those followers can start an attack each cycle. Survivors keep their spawn level and use the latest group settings. Existing enemy stat profiles handle level scaling. Boss feedback follows actual boss spawns. Edit group assignments and capacity between runs.

Editor inspection for `MissionManager` is provided by [MissionEditor.cs](../Assets/Scripts/Game/Missions/Editor/MissionEditor.cs) (`MissionManagerEditor`).
