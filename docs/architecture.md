# Architecture & Engineering Standards

This document defines the implemented layer structure, dependency rules, single-responsibility boundaries, decoupling contracts, lifecycle guarantees, and C# conventions for **Spell**, grounded in [AGENTS.md](../AGENTS.md) and the reference implementation [PlayerAnimationController.cs](../Assets/Scripts/Presentation/Animation/PlayerAnimationController.cs).

## 1. Layer Hierarchy & Responsibilities

Currently, all project scripts compile into the default `Assembly-CSharp` assembly (no project `.asmdef` files exist under `Assets/Scripts/`; only `FootPlacement` declares a C# namespace, `Breakline.Animation`). Logical layering is organized by folder:

```mermaid
flowchart TD
    Game["Assets/Scripts/Game (Composition Root, Cloud, Missions, Rewards)"]
    Gameplay["Assets/Scripts/Gameplay (Actors, Actions, Combat, Stats, Spells, Equipment)"]
    Infra["Assets/Scripts/Infrastructure + Misc (Pooling, Enemy Spawning, Chunks, NavMesh, Tweens, Input, Netcode)"]
    Pres["Assets/Scripts/Presentation + Controllers (Animation, Rigging, FootIK, Ragdoll, Feel Effects, VFX, UI, Debug)"]
    Cloud["CloudCode/ (UGS Cloud Code JS + JSON Rules)"]

    Game -->|"bootstraps & commands"| Gameplay
    Game -->|"wires & spawns via"| Infra
    Game -->|"initializes & drives"| Cloud
    Gameplay -->|"uses pooling, tweens, input, helpers"| Infra
    Pres -->|"subscribes to events from"| Gameplay
    Pres -->|"subscribes to events from"| Game
    Pres -->|"uses tweens & distance caches"| Infra
```

### Target Responsibility per Layer

| Folder | Owns | Must NOT Own |
| --- | --- | --- |
| `Assets/Scripts/Game/` | App lifecycle (`GameManager`), `GameState`, UGS auth/cloud storage, transactions, reward queuing, optimization toggles, mission flow. | Combat math, physics locomotion, Feel/VFX/UI rendering. |
| `Assets/Scripts/Gameplay/` | Pure simulation rules: `Controller`/`State`, `ActionInstance`s, `Entity`/`Stats`/`StatModifier`s, `EntityManager`, `Weapon`s, `Spell`s, `Equipment`, `Currency`. | `Feel` / `MoreMountains` references, Unity UI, Cloud Save/Code SDK calls, `Camera.main` presentation logic. |
| `Assets/Scripts/Infrastructure/` | Domain-agnostic technical utilities: `Pooler`, `ControllerSpawner`, `EnemyManager`/`EnemyGroup`, `GridBooleanDestruction`, NavMesh bakers, `Interpolate`/`Sequence`/`Ease`, Input wrapper, `Client`. | Game-specific reward/mission rules or HUD presentation. |
| `Assets/Scripts/Presentation/` | Read-only observers of gameplay state: animation, rigging, `FootPlacementIK`, `HitRagdollManager`, `EffectsManager` modules, VFX/ice overlays, camera, UI, audio, debug overlays. | Mutating gameplay health, stats, mission outcomes, or dispatching controller attacks (except UI selection commands like `RewardManager.SelectReward`). |
| `Assets/Scripts/Controllers/` | *Legacy placement* holding `HitRagdollManager.Setup.cs` and `HitRagdollManager.Recovery.cs` (should reside with `HitRagdollManager.cs` in `Presentation/Animation/Ragdoll/`). | New scripts. |

## 2. Composition Root & Bootstrap Order

[GameManager.cs](../Assets/Scripts/Game/Managers/GameManager.cs) (`[DefaultExecutionOrder(-1000)]`) acts as the scene composition root (`DontDestroyOnLoad`):

1. **In `Awake()`**:
   - Locates `playerController` via `"Player"` tag if unassigned.
   - Builds each enabled service group **inactive** (`SetActive(false)`), adds its components, calls explicit `Initialize(...)` methods, and then calls `SetActive(true)` so `Awake()`/`OnEnable()` run after wiring:
     1. `Combat Services`: `EntityManager`, `EquipmentManager`, `RewardManager`, `CombinationManager`, `SpellCombinationInput`
     2. `Enemy Services`: `Pooler` (`enemyPools`), `ControllerSpawner`, `EnemyManager`, `EnemySetup`
     3. `Game Flow Services`: `MissionManager`
     4. `Presentation Services`: `EffectsManager`, `AudioManager`
     5. `Optimization Services`: `OptimizationManager`
     6. `Debug Services`: `DebugManager`
     7. `Cloud Services`: `CloudSavePersistentStatStorage`, `CloudSaveInventoryStorage`, `CloudSaveEquippedStorage`, `CloudSaveCurrencyStorage`, `CurrencyManager`, `PlayerPersistentStatManager`, `InventoryManager`, `EquippedManager`
2. **In `Start()` (async)**:
   - Binds `EquippedManager` to `playerController`, then runs `PlayerAuthentication.SignInAsync()` -> `PlayerDataInitializer.InitializeAsync()` -> `InventoryManager.LoadInventoryAsync()` -> `EquippedManager.InitializeAsync(playerController)` -> `PlayerPersistentStatManager.InitializeAsync(playerController)` -> `CloudSaveCurrencyStorage.LoadAsync()`.
   - Transitions `GameState` to `GameState.Playing`.

## 3. Single Responsibility & Decoupling Rules

### Dependency Injection vs Singletons
- **Prefer explicit initialization over global lookups.** `EquipmentManager`, `RewardManager`, `OptimizationManager`, `AnimationLodManager`, and `EffectsManager`'s `IDisposable` modules demonstrate the preferred pattern: pass dependencies via `Initialize(...)` or constructors rather than querying `GameManager.Instance` or `FindAnyObjectByType` inside simulation loops.
- **Contain existing singletons at setup boundaries.** `GameManager.Instance`, `EntityManager.Instance`, and `Pooler.Instance` already exist; do not add new singletons or service locators. New components should receive `EntityManager`, `Controller`, or `MissionManager` via serialized fields or `Initialize(...)`.

### Commands vs Notifications
- **Commands flow down via direct method calls** (e.g. `missionManager.StartMission()`, `rewardManager.SelectReward(controller, equipment)`, `weaponHandler.TryExecuteAttack(controller, aimPoint)`).
- **Notifications flow outward via C# `event Action<...>`** (e.g. `EntityManager.OnInteraction`, `RewardManager.OnRewardsGenerated`, `IceWeapon.OnCast`, `AnimationEventReceiver.ShootRequested`).
  - Always declare new notifications with the `event` keyword so external classes cannot overwrite or invoke them.
  - Keep gameplay state independent of presentation consumers: `PlayerController`, `IceWeapon`, and `MissionManager` must behave identically if `EffectsManager`, `PlayerAnimationController`, or `RewardDisplay` are disabled or removed.

### Plain C# Logic vs MonoBehaviour Shell
Extract rules without Unity scene dependencies into plain C# classes or ScriptableObjects so they are easy to read and unit-test:
- Good existing examples: `Entity`, `Stats`, `StatModifier`, `Buff`, `EnemyGroup`, `PlayerSlowMotion`, `PlayerAuthentication`, `PlayerDataInitializer`, `TransactionManager`, `PersistentStatSnapshot`, `CapContourBaker`, `CombatEffectsModule`, `PlayerEffectsModule`, `ProgressionEffectsModule`.
- Data/tunables belong in `[Serializable]` data structs/classes or `ScriptableObject` assets (`PlayerAnimationData`, `HandEffectProfile`, `MovementData`, `GravityData`, `HoverData`, `StatProfile`, `EquipmentDropTable`, `PlayerActionsSO`), not scattered as magic constants or loose fields on MonoBehaviours.

### Modular Presentation & Feel Isolation
Follow the `EffectsManager` + module pattern ([EffectsManager.cs](../Assets/Scripts/Presentation/Effects/EffectsManager.cs)):
- `EffectsManager` owns `MMF_Player` bindings and lifecycle (`OnEnable` / `OnDisable`).
- Small `IDisposable` modules (`PlayerEffectsModule`, `CombatEffectsModule`, `ProgressionEffectsModule`) subscribe to gameplay events in their constructors and unsubscribe in `Dispose()`.
- Gameplay scripts (`Controller`, `Weapon`, `Mission`, `EntityManager`) never import `MoreMountains.Feedbacks` or trigger VFX/audio directly.

## 4. Lifecycle, Pooling & Hot-Path Contracts

1. **Paired Subscriptions:** Every `+=` in `OnEnable` must have a matching `-=` in `OnDisable` in the same order. Avoid anonymous lambdas in `Start()` subscribed to external `State` objects unless they are explicitly unsubscribed on teardown.
2. **Pool-Safe State Reset:** Pooled actors (`EnemyController`, `IceImpactDisplay` shards, `DamageNumbersDebugModule` floating text) are deactivated (`SetActive(false)`) and re-enabled (`SetActive(true)`). `OnDisable` must stop coroutines, cancel `Sequence`s/`Interpolate`s, clear cached targets/timers, and reset modified component properties (`animator.speed`, layer weights, collider/agent flags). Note that `Pooler.SpawnFromPool` currently activates objects *before* setting position/rotation, so `OnEnable` must not assume the new spawn transform is already applied unless fixed.
3. **Zero-Allocation Hot Paths:** Avoid LINQ, `new List`/`new[]`, `Physics.OverlapSphere` / `Physics.RaycastAll` (prefer `NonAlloc` with bounded buffer growth like `PlayerAutoAttack`), `new System.Random()`, `AddComponent<T>()`, and `FindObjectsByType` inside `Update`, `FixedUpdate`, `LateUpdate`, or tight AI/combat loops.
4. **Time Scales:** Be explicit about `Time.deltaTime` vs `Time.fixedDeltaTime` vs `Time.unscaledDeltaTime`. `PlayerSlowMotion` modifies `Time.timeScale` (`0.05f` default) and `Time.fixedDeltaTime`; camera input (`ArenaCameraInput`), reward cards (`RuneRewardCard`), effect cooldowns (`EffectsManager`), and debug UI intentionally use unscaled time.

## 5. C# Style & File Layout Standard

Per [AGENTS.md](../AGENTS.md), match the conventions of [PlayerAnimationController.cs](../Assets/Scripts/Presentation/Animation/PlayerAnimationController.cs) (note that `PlayerAnimationController.cs` itself still contains a few legacy quirks listed in [docs/code-quality-and-refactoring.md](code-quality-and-refactoring.md) — follow the `AGENTS.md` checklist below for all new/edited code):

1. **Member ordering:**
   1. Constants and `private static readonly int` hashes (one per line, initialized at declaration via `Animator.StringToHash(...)`)
   2. Public and `[SerializeField]` fields (prefer private `[SerializeField]` + controlled properties for new state)
   3. Legacy `[FormerlySerializedAs]` fields
   4. Private runtime state grouped by feature
   5. Serialization callbacks
   6. Unity lifecycle (`Awake`, `Start`, `Update`, `FixedUpdate`, `LateUpdate`, `OnEnable`, `OnDisable`, `OnDestroy`)
   7. Public API
   8. Event wiring (`SetOnEnterState`, `SetOnFixedUpdateState`, `SetOnExitState`)
   9. Update helpers (`Update...`)
   10. Event handlers (`Handle...` or `<Subject>ValueChanged`)
   11. Reset and cleanup helpers
2. **Formatting:** Allman braces, 4-space indentation, explicit access modifiers on every member including `private void Awake()`, one variable per declaration, one blank line between members, no blank line directly before `}`, and `if (!animator) return;` single-statement guards where appropriate.
3. **Editor isolation:** Keep `UnityEditor` usage inside `Editor/` folders or `#if UNITY_EDITOR`.
