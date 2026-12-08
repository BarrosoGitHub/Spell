# Code Quality, Bugs & Refactoring Guide

Verified findings from auditing all 141 C# scripts against [AGENTS.md](../AGENTS.md) and [PlayerAnimationController.cs](../Assets/Scripts/Presentation/Animation/PlayerAnimationController.cs), organized into bugs to fix first, decoupling/SRP improvements, pooling/lifecycle fixes, hot-path performance, and file/style alignment.

## 1. Verified Bugs & Gaps

| Severity | Issue | Location(s) |
| --- | --- | --- |
| **High** | `OptimizationManager` receives `"Enemy Services"`'s `ControllerSpawner`, while `Mission.Awake()` creates a second `EnemyManager` + `ControllerSpawner` on the Mission GO, so `AnimationLodManager` never tracks mission enemies. | [GameManager.cs](../Assets/Scripts/Game/Managers/GameManager.cs), [Mission.cs](../Assets/Scripts/Game/Missions/Mission.cs) |
| **High** | `EndlessWaves.Awake()` calls `GetComponent<ControllerSpawner>()` on the Mission GO without null guards in `OnEnable`/`OnDisable`, and `MissionManager.StartMission()` unconditionally calls `subscribedPlayer.entity.AddHealth(300)` even when `subscribedPlayer == null` or mission start fails. | [EndlessWaves.cs](../Assets/Scripts/Game/Missions/MissionTypes/EndlessWaves.cs), [MissionManager.cs](../Assets/Scripts/Game/Missions/MissionManager.cs) |
| **High** | `EnemyManager.OnDisable()` leaves stale entries in `groupCoroutines` after Unity stops coroutines on disable, blocking future `AddEnemyGroup` calls on re-enable. | [EnemyManager.cs](../Assets/Scripts/Infrastructure/EnemySystem/EnemyManager.cs) |
| **High** | `PlayerAnimationController.UpdateBodyTilt()` clamps `animationData.accelerationTiltStrength` instead of `localAcceleration.z * animationData.accelerationTiltStrength` for `pitchAngle`. *(Preserved during style pass pending confirmation.)* | [PlayerAnimationController.cs](../Assets/Scripts/Presentation/Animation/PlayerAnimationController.cs) |
| **High** | `Dodge.Cancel()` sets `controller.State = controller.movingState`, overriding death/disable when `Controller.OnDied()` or `OnDisable()` calls `CancelAction()`, and `Interpolate` yields 1 frame before starting while `Sequence` counts immediately. | [Dodge.cs](../Assets/Scripts/Gameplay/Actions/Dodge.cs), [Interpolate.cs](../Assets/Scripts/Infrastructure/Interpolator/Interpolate.cs) |
| **Medium** | `Stats.MaxHealthPerc` is rolled on `EquipmentDrop` but never applied to `Entity.AddHealth` clamping; `Buff.StackCount` is incremented on restack but `Entity.UpdateStats()` applies `Buff.Stats` only once. | [Stats.cs](../Assets/Scripts/Gameplay/Actors/Entities/Stats.cs), [Entity.cs](../Assets/Scripts/Gameplay/Actors/Entities/Entity.cs), [Buff.cs](../Assets/Scripts/Gameplay/Actors/Buff.cs) |
| **Medium** | `Entity.AddExperience` clears `CurrentExperience = 0f` in `SetLevel()`, discarding XP overflow. | [Entity.cs](../Assets/Scripts/Gameplay/Actors/Entities/Entity.cs) |
| **Medium** | `PlayerController.Awake()` sets `State = movingState` before `Start()` wires `movingState.OnEnterState` (`col.enabled = true` skipped initially), `Update()` reads `ManageInput()` after `State.OnUpdate` (1-frame lag), `ManageInput` normalizes after `ClampMagnitude`, and `PlayerSlowMotion.Restore()` can unpause external pauses. | [PlayerController.cs](../Assets/Scripts/Gameplay/Actors/Player/PlayerController.cs), [PlayerSlowMotion.cs](../Assets/Scripts/Gameplay/Actors/Player/PlayerSlowMotion.cs) |
| **Medium** | `IceWeapon.TryExecuteAttack` overwrites `currentAimPoint` before cooldown/range checks, `ConfirmContact` returns `true` for dead/out-of-range targets, and `AttackJump` divides by `executingTime` and calls `base.Complete()` in `Cancel()`. | [IceWeapon.cs](../Assets/Scripts/Gameplay/Combat/Weapons/Ranged/IceWeapon.cs), [AttackJump.cs](../Assets/Scripts/Gameplay/Actions/Attacking/AttackJump.cs) |
| **Medium** | `EnemyRangeIndicatorController` overwrites serialized `range`/`halfAngleDeg` on `AttackDirectional` without restoring, `EnemyRiggingController.SetRigWeight` skips snap when `blendSpeed <= 0f`, and `HitRagdollManager.CaptureAnimation` uses `Time.deltaTime` from `FixedUpdate`/`OnEnable`. | [EnemyRangeIndicatorController.cs](../Assets/Scripts/Misc/Enemy/EnemyRangeIndicatorController.cs), [EnemyRiggingController.cs](../Assets/Scripts/Presentation/Animation/EnemyRiggingController.cs), [HitRagdollManager.cs](../Assets/Scripts/Presentation/Animation/Ragdoll/HitRagdollManager.cs) |
| **Medium** | `GameplayEffect.Dodge` is defined and built in `ArenaEffectsSetup` but never triggered in `PlayerEffectsModule`. | [PlayerEffectsModule.cs](../Assets/Scripts/Presentation/Effects/PlayerEffectsModule.cs) |
| **Medium** | `Controller.skills` are never enabled on spawn; `Exterminate` and `Survival` missions lack completion/spawning logic; `BossSpikeEffect.Update()` never clears `erupting` or deactivates the spike after `0.85 s`. | [Controller.cs](../Assets/Scripts/Gameplay/Actors/Controller.cs), [Exterminate.cs](../Assets/Scripts/Game/Missions/MissionTypes/Exterminate.cs), [Survival.cs](../Assets/Scripts/Game/Missions/MissionTypes/Survival.cs), [BossSpikeEffect.cs](../Assets/Scripts/Presentation/BossSpikeEffect.cs) |
| **Low** | `EffectsSmokeCheck.cs` writes to hardcoded `"/tmp/spell-feel-smoke-result"` (fails on Windows unless `C:\tmp` exists); `EnemyAnimationController.UpdateBodyRotation` uses `Time.deltaTime * 5f` inside `OnFixedUpdate`. | [EffectsSmokeCheck.cs](../Assets/Scripts/Presentation/Effects/Editor/EffectsSmokeCheck.cs), [EnemyAnimationController.cs](../Assets/Scripts/Presentation/Animation/EnemyAnimationController.cs) |

## 2. Single Responsibility & Decoupling Targets

1. **Break up `Controller` and `PlayerController`:**
   - `Controller` currently mixes state machine, timed action coroutine runner, buff manager, combat relay, and skill container. Extract buff management and action scheduling into focused collaborators or cohesive sub-components.
   - `PlayerController` mixes Input System wiring, camera-relative direction math, spring-hover physics, aiming, dodging, and slow-motion updates. Separate input reading from movement/hover physics and remove `Camera.main` auto-overwriting in `Awake()`.
2. **Resolve Duplicate `EnemyManager` Ownership:** `GameManager.InitializeEnemyServices()` creates `ControllerSpawner` + `EnemyManager` on `"Enemy Services"`, while `Mission.Awake()` adds a second `EnemyManager` on every Mission GameObject. Consolidate ownership in one place and inject `ControllerSpawner` / `EnemyManager` explicitly into missions.
3. **Separate Input from `GridBooleanDestruction`:** Move `Mouse.current` raycasting out of `ChunkGenerator.cs` (`GridBooleanDestruction.Update()`) into a thin input/debug trigger calling a public `DestroyAtRay(Ray)` API.
4. **Encapsulate Events (`event Action`):** Convert public mutable `Action` fields on `GameManager`, `PlayerPersistentStatManager`, `Mission`, `MissionManager`, `Controller`, `EntityManager`, `ControllerSpawner`, and `State` into `event Action` or controlled registration methods.
5. **Decouple Singletons from Consumers:** Pass `EntityManager`, `GameManager` / `PlayerController`, and `TransactionManager` via `Initialize(...)` rather than calling `.Instance` inside `PlayerPersistentStatManager`, `EnemyManager`, `DamageGlow`, `RewardManager`, and `Controller`.
6. **Replace Frame Polling in `OptimizationManager`:** Toggle `"Animation LOD"` via a property/method setter rather than checking `if (animationLod == (lodObject != null))` every `Update()`.

## 3. Lifecycle, Pooling & Hot-Path Performance

- **Pool Activation Order (`Pooler.SpawnFromPool`):** Move `transform.SetPositionAndRotation(position, rotation)` before `SetActive(true)` (or use an explicit `IPoolable` / `OnSpawned()` reset hook) so `OnEnable()` never observes stale pooled transforms.
- **Enemy Pool Reuse (`EnemyController`):** Add an `OnEnable()` reset (or explicit `ResetForSpawn`) to restore `State` out of `deadState`, re-enable `NavMeshAgent`, reset `pathTimer`, and clear `Target`.
- **Paired Subscriptions & `OnDisable` Resets:**
  - Replace unremoved `Start()` state lambdas in `PlayerAnimationController`, `PlayerRiggingController`, and `EnemyAnimationController` with paired `OnEnable`/`OnDisable` subscriptions.
  - Reset `currentTilt`, `lastVelocity`, and `"Boxing Attacks"` layer weight in `PlayerAnimationController.OnDisable()`, and reset `animator.speed` in `EnemyAnimationController.OnDisable()`.
  - Move `HealthBar` binding from `Start()`/`OnDestroy()` to `OnEnable()`/`OnDisable()` and compute fill against live `MaxHealth`.
  - Fix double `OnImpact` subscription in `IceImpactDisplay` (`Start()` + `OnEnable()`).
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
- **Normalize remaining style quirks across existing scripts:** (`PlayerAnimationController.cs` was aligned in a dedicated pass; apply the same layout/hash/access-modifier standard to `EnemyAnimationController.cs`, `PlayerRiggingController.cs`, `Controller.cs`, `PlayerController.cs`, `EnemyManager.cs`, `Pooler.cs`, `ChunkGenerator.cs`, etc.)
- **Clean up `PlayerControls.inputactions`:** Remove empty bindings on `Move` and `Look` and include `<Mouse>`/`<Gamepad>` in the control scheme configuration.
