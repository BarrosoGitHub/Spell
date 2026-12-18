# Code Quality, Bugs & Refactoring Guide

**17 December 2026 · [e66d4d4](https://github.com/BarrosoGitHub/Spell/commit/e66d4d4f32ccf34b602fb197bb3395934a8ac5c9) and the local cleanup.** Spell follows SOLID in parts. The largest risks to the demo are startup and mission ownership. See [arena build readiness](arena-test.md) before treating this backlog as release criteria.

The initial scan covered 173 C# files under `Assets/Scripts`. After the changes there are 165 handwritten runtime files, 10 editor files and the generated input wrapper. Roslyn parsed the Windows and editor configurations. Method comparisons ignored trivia and normalized string literals for bodies of at least 24 tokens. Focused reading covered startup, combat, missions, inventory, effects and pooling. This is a static review, with no Unity runtime or profiler results.

## SOLID assessment

| Principle | Evidence and priority |
| --- | --- |
| Single responsibility | `Controller` owns actions, buffs, spell enablement, movement states and combat dispatch. `EquippedManager` handles persistence, validation and applying the result to the player. First separate the mapping from item IDs to runtime assets, then move timed buff ownership into a dedicated collaborator. |
| Open/closed | `EnemyController.CreatePrimaryAttack` lets new enemies select actions. [Wave profiles](game-flow-and-cloud.md#tuning-endless-waves) now configure roster, cadence and group behavior for existing enemy types without changes to the mission loop. |
| Liskov substitution | A ready `Mission` may reject a start, as `EndlessWaves` does without camera or navigation. The manager checks for Running before reporting success or healing the player. Test refusal as well as success. |
| Interface segregation | `Controller` requires five public setup overrides. `EnemyController.SetOnUpdateState` and `PlayerController.SetOnExitState` are empty. Make optional hooks virtual defaults where appropriate. Separate notifications from commands. The scan found 28 public `Action` fields in 10 runtime files. Some state callbacks are invoked externally, so converting every field to `event` blindly would break callers. |
| Dependency inversion | `RewardManager.Initialize` accepts collaborators, but 16 runtime files reference `GameManager.Instance`, `EntityManager.Instance` or `Pooler.Instance`. `PlayerPersistentStatManager` also constructs its transaction client. Supply dependencies at setup where switching implementations or testing failure adds value. |

## Redundancy and consistency

- Shared [item ID validation](../Assets/Scripts/Game/Managers/ItemIds.cs) preserves original order, distinct case, read-only snapshots and per-field errors. [PlayerAuthentication](../Assets/Scripts/Game/Managers/PlayerAuthentication.cs) centralizes session checks. The managers still check identity after asynchronous work. A check before an await cannot replace one after it.
- [EnemyAttackMovement](../Assets/Scripts/Gameplay/Actions/Attacking/EnemyAttackMovement.cs) shares the stop, facing and resume operations. Directional, cone and circle hit areas are different. Jump retains gradual turning. The two empty ranged weapon subclasses still identify distinct Unity assets.
- [EnemyAnimationController](../Assets/Scripts/Presentation/Animation/EnemyAnimationController.cs) now uses one fixed-step handler across four states, removes it on disable and reconnects on reuse. Hash layout follows [PlayerAnimationController](../Assets/Scripts/Presentation/Animation/PlayerAnimationController.cs). All nine previously implicit access modifiers in the scanned lifecycle methods are explicit.
- Remaining repeated bodies include `GetLayerState` in `ArmAfterImageEffect` and `StanceVariance`, vector `Abs` in `ArmAfterImageEffect` and `IceEffectOverlay`, and buffer clearing in both `RuntimeChunk` definitions. Resolve the legacy chunk types before sharing their implementation. Tiny math functions alone do not justify another service.
- `CloudSaveInventoryStorage.ReadCategory` and `CloudSaveEquippedStorage.ReadSkills` still duplicate JSON token checks. Keep token parsing out of the domain models. Server-side validation remains necessary even with client checks.
- The previous `GetEssenceBalance` test loaded a nonexistent endpoint. The game reads protected balances through `CloudSaveCurrencyStorage`. Boundary and preservation cases now exercise `InitializePlayerData` in the existing server suite. Direct client deserialization still needs an integration test.

## 1. Runtime risks to verify

| Severity | Issue | Location(s) |
| --- | --- | --- |
| **High** | `OptimizationManager` receives `"Enemy Services"`'s `ControllerSpawner`, while `Mission.Awake()` creates a second `EnemyManager` + `ControllerSpawner` on the Mission GO, so `AnimationLodManager` never tracks mission enemies. | [GameManager.cs](../Assets/Scripts/Game/Managers/GameManager.cs), [Mission.cs](../Assets/Scripts/Game/Missions/Mission.cs) |
| **Verify** | A missing player, camera, wave profile or NavMesh should leave the mission outside Running. Check that the manager reports failure, detaches its death callback and skips the heal. | [MissionManager.cs](../Assets/Scripts/Game/Missions/MissionManager.cs), [EndlessWaves.cs](../Assets/Scripts/Game/Missions/MissionTypes/EndlessWaves.cs) |
| **High** | Deactivating a GameObject stops its coroutines. `EnemyManager.OnDisable` keeps group handles. If the owner does not clear them, adding the same group again skips its workers. Disabling only a MonoBehaviour has different coroutine semantics. | [EnemyManager.cs](../Assets/Scripts/Infrastructure/EnemySystem/EnemyManager.cs) |
| **High** | `PlayerAnimationController.UpdateBodyTilt()` clamps `animationData.accelerationTiltStrength` instead of `localAcceleration.z * animationData.accelerationTiltStrength` for `pitchAngle`. *(Preserved during style pass pending confirmation.)* | [PlayerAnimationController.cs](../Assets/Scripts/Presentation/Animation/PlayerAnimationController.cs) |
| **High** | Test death and disabling while dodging. `Dodge.Cancel` restores movement only while the dodge is preparing or executing. The interpolation and action timers have different first-frame behavior. Check for early cancellation. | [Dodge.cs](../Assets/Scripts/Gameplay/Actions/Dodge.cs), [Interpolate.cs](../Assets/Scripts/Infrastructure/Interpolator/Interpolate.cs) |
| **Medium** | `Stats.MaxHealthPerc` is rolled on `EquipmentDrop` but never applied to `Entity.AddHealth` clamping; `Buff.StackCount` is incremented on restack but `Entity.UpdateStats()` applies `Buff.Stats` only once. | [Stats.cs](../Assets/Scripts/Gameplay/Actors/Entities/Stats.cs), [Entity.cs](../Assets/Scripts/Gameplay/Actors/Entities/Entity.cs), [Buff.cs](../Assets/Scripts/Gameplay/Actors/Buff.cs) |
| **Medium** | `Entity.AddExperience` clears `CurrentExperience = 0f` in `SetLevel()`, discarding XP overflow. | [Entity.cs](../Assets/Scripts/Gameplay/Actors/Entities/Entity.cs) |
| **Medium** | `PlayerController.Awake()` sets `State = movingState` before `Start()` wires `movingState.OnEnterState` (`col.enabled = true` skipped initially), `Update()` reads `ManageInput()` after `State.OnUpdate` (1-frame lag), `ManageInput` normalizes after `ClampMagnitude`, and `PlayerSlowMotion.Restore()` can unpause external pauses. | [PlayerController.cs](../Assets/Scripts/Gameplay/Actors/Player/PlayerController.cs), [PlayerSlowMotion.cs](../Assets/Scripts/Gameplay/Actors/Player/PlayerSlowMotion.cs) |
| **Medium** | `RangedWeapon.TryExecuteAttack` writes the aim before checking cooldown and preparation. Verify whether failed requests should retarget a pending shot. `AttackJump` divides by the configured duration, currently positive. Its cancellation uses the same restoration as completion. | [RangedWeapon.cs](../Assets/Scripts/Gameplay/Combat/Weapons/Ranged/RangedWeapon.cs), [AttackJump.cs](../Assets/Scripts/Gameplay/Actions/Attacking/AttackJump.cs) |
| **Medium** | `EnemyRangeIndicatorController` overwrites serialized `range`/`halfAngleDeg` on `AttackDirectional` without restoring, `EnemyRiggingController.SetRigWeight` skips snap when `blendSpeed <= 0f`, and `HitRagdollManager.CaptureAnimation` uses `Time.deltaTime` from `FixedUpdate`/`OnEnable`. | [EnemyRangeIndicatorController.cs](../Assets/Scripts/Misc/Enemy/EnemyRangeIndicatorController.cs), [EnemyRiggingController.cs](../Assets/Scripts/Presentation/Animation/EnemyRiggingController.cs), [HitRagdollManager.cs](../Assets/Scripts/Presentation/Animation/Ragdoll/HitRagdollManager.cs) |
| **Medium** | `GameplayEffect.Dodge` is defined and built in `ArenaEffectsSetup` but never triggered in `PlayerEffectsModule`. | [PlayerEffectsModule.cs](../Assets/Scripts/Presentation/Effects/PlayerEffectsModule.cs) |
| **Medium** | `Exterminate` spawns enemies but has no automatic win. `Survival` lacks wave spawning and a win condition. `Controller.OnEnable` already activates serialized spells. | [Exterminate.cs](../Assets/Scripts/Game/Missions/MissionTypes/Exterminate.cs), [Survival.cs](../Assets/Scripts/Game/Missions/MissionTypes/Survival.cs) |
| **Low** | The smoke check writes to `/tmp/spell-feel-smoke-result` and can select an unconfigured effects manager. Confirm a writable path and the intended manager before using it on Windows. | [EffectsSmokeCheck.cs](../Assets/Scripts/Presentation/Effects/Editor/EffectsSmokeCheck.cs) |

## 2. Single Responsibility & Decoupling Targets

1. **Break up `Controller` and `PlayerController`:**
   - `Controller` currently mixes state machine, timed action coroutine runner, buff manager, combat relay, and spell container. Extract buff management and action scheduling into focused collaborators or cohesive sub-components.
   - `PlayerController` mixes Input System wiring, camera-relative direction math, spring-hover physics, aiming, dodging, and slow-motion updates. Separate input reading from movement/hover physics and remove `Camera.main` auto-overwriting in `Awake()`.
2. **Resolve Duplicate `EnemyManager` Ownership:** `GameManager.InitializeEnemyServices()` creates `ControllerSpawner` + `EnemyManager` on `"Enemy Services"`, while `Mission.Awake()` adds a second `EnemyManager` on every Mission GameObject. Consolidate ownership in one place and inject `ControllerSpawner` / `EnemyManager` explicitly into missions.
3. **Separate Input from `GridBooleanDestruction`:** Move `Mouse.current` raycasting out of `ChunkGenerator.cs` (`GridBooleanDestruction.Update()`) into a thin input/debug trigger calling a public `DestroyAtRay(Ray)` API.
4. **Encapsulate Events (`event Action`):** Convert public mutable `Action` fields on `GameManager`, `PlayerPersistentStatManager`, `Mission`, `MissionManager`, `Controller`, `EntityManager`, `ControllerSpawner`, and `State` into `event Action` or controlled registration methods.
5. **Decouple Singletons from Consumers:** Pass `EntityManager`, `GameManager` / `PlayerController`, and `TransactionManager` via `Initialize(...)` rather than calling `.Instance` inside `PlayerPersistentStatManager`, `EnemyManager`, `DamageGlow`, `RewardManager`, and `Controller`.
6. **Replace Frame Polling in `OptimizationManager`:** Toggle `"Animation LOD"` via a property/method setter rather than checking `if (animationLod == (lodObject != null))` every `Update()`.

## 3. Lifecycle, Pooling & Hot-Path Performance

- **Pool Activation Order (`Pooler.SpawnFromPool`):** Move `transform.SetPositionAndRotation(position, rotation)` before `SetActive(true)` (or use an explicit `IPoolable` / `OnSpawned()` reset hook) so `OnEnable()` never observes stale pooled transforms.
- **Enemy pool reuse.** `EnemyManager.SpawnEnemy` already restores level, health, idle target, target and state after activation. Verify the first navigation tick, `pathTimer`, and agent state when reusing an enemy in place.
- **Paired Subscriptions & `OnDisable` Resets:**
  - `PlayerAnimationController` removes fixed-state handlers at destruction. Check whether a disabled model should still follow an active player.
  - The player already resets tilt and previous velocity. Check attack layer weight and enemy animator speed across reuse.
  - `HealthBar` already binds on enable and unbinds on disable. Check the first displayed health after pool activation.
  - `IceImpactDisplay` assigns its source in `Start` after the first `OnEnable`, then detaches on disable. The two subscription sites alone do not show a double subscription.
- **Eliminate Hot-Path Allocations:**
  - `EnemyManager`: Replace `Physics.OverlapSphere`, `GetComponent`, `new List`, and LINQ chains (`Where`/`Distinct`/`OrderBy`/`Take`/`ToList`/`Except`) inside `0.25 s` / `0.1 s` coroutines with pre-allocated `OverlapSphereNonAlloc` buffers and in-place loops.
  - `PlayerAutoAttack`: Cache `Controller`/`EnemyController` collider mappings or layer-filter `targetMask` so `HasLineOfSight` avoids repeated `GetComponentInParent<Controller>()` calls per raycast hit twice per frame.
  - `Dodge` & `PlayerRiggingController`: Replace repeated `AddComponent<Interpolate>()` + `Destroy` calls with lightweight float timers in `Update`/`FixedUpdate`.
  - `CalculationHelper`: Replace `Physics.RaycastAll` with `Physics.RaycastNonAlloc`, cache `Camera`, and use `UnityEngine.Random.Range` instead of `new System.Random()`.
  - `HitRagdollManager.Recovery.cs`: Reuse a scratch array in `PrepareRecoveryAnimation()` instead of allocating `new Vector3[]` / `new Quaternion[]` per get-up.
  - `GridBooleanDestruction`: Destroy runtime chunk `Mesh`es in `OnDestroy()`.

## 4. Hierarchy, Naming & Code Style Alignment

- **Move misplaced partial files:** Move [HitRagdollManager.Setup.cs](../Assets/Scripts/Controllers/HitRagdollManager.Setup.cs) and [HitRagdollManager.Recovery.cs](../Assets/Scripts/Controllers/HitRagdollManager.Recovery.cs) from `Assets/Scripts/Controllers/` to `Assets/Scripts/Presentation/Animation/Ragdoll/` alongside [HitRagdollManager.cs](../Assets/Scripts/Presentation/Animation/Ragdoll/HitRagdollManager.cs) (preserving `.meta` GUIDs).
- **Align file names with primary type names:**
  - `PersistentStatManager.cs` -> `PlayerPersistentStatManager.cs` (or rename class)
  - `MissionEditor.cs` -> `MissionManagerEditor.cs`
  - `ChunkGenerator.cs` -> `GridBooleanDestruction.cs`
  - `ClientPlayerMovement.cs` -> `Client.cs` (or rename class to `ClientPlayerMovement`)
  - `CalculationsHelper.cs` -> `CalculationHelper.cs`
- **Remove dead/shadowed files (after verifying scene/prefab GUID references):** `Chunks/CapFace.cs`, `Chunks/Cell.cs`, `Chunks/RuntimeChunk.cs`, `Chunks/V.cs`, and unused `PlayerPrefsPersistentStatStorage.cs` / `AudioManager` stub if superseded.
- **Normalize remaining style quirks across existing scripts:** (`PlayerAnimationController.cs` was aligned in a dedicated pass; apply the same layout/hash/access-modifier standard to `PlayerRiggingController.cs`, `Controller.cs`, `PlayerController.cs`, `EnemyManager.cs`, `Pooler.cs`, `ChunkGenerator.cs`, etc.)
- **Clean up `PlayerControls.inputactions`:** Remove empty bindings on `Move` and `Look` and include `<Mouse>`/`<Gamepad>` in the control scheme configuration.
