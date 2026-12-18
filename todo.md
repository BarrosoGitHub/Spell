# TODO

Prioritize the [arena test checklist](docs/arena-test.md) for a playable demo. See the [SOLID review](docs/code-quality-and-refactoring.md) for evidence and longer-term work. These are inspection findings pending Unity verification.

## Critical Runtime Bugs

- [ ] **Fix Animation LOD tracking wrong `ControllerSpawner`:** `GameManager` wires `OptimizationManager` to `"Enemy Services"`'s `ControllerSpawner`, while `Mission.Awake()` attaches a separate `EnemyManager` + `ControllerSpawner` on the Mission GameObject, so mission-spawned enemies never register with `AnimationLodManager` ([GameManager.cs](Assets/Scripts/Game/Managers/GameManager.cs), [Mission.cs](Assets/Scripts/Game/Missions/Mission.cs)).
- [ ] **Report mission start failures accurately.** `EnemyManager` already requires `ControllerSpawner`. Validate the player before subscribing. If the mission refuses to start, detach from the player, skip the temporary heal and return false. Test missing camera, navigation, player and synchronous failure.
- [ ] **Fix `EnemyManager.OnDisable()` stale coroutine handles:** `OnDisable()` does not clear `groupCoroutines` after Unity stops coroutines on disable, causing `AddEnemyGroup()` to skip restarting groups on re-enable ([EnemyManager.cs](Assets/Scripts/Infrastructure/EnemySystem/EnemyManager.cs)).
- [ ] **Fix `PlayerAnimationController.UpdateBodyTilt()` pitch calculation:** `pitchAngle` clamps `animationData.accelerationTiltStrength` directly instead of multiplying by `localAcceleration.z` ([PlayerAnimationController.cs](Assets/Scripts/Presentation/Animation/PlayerAnimationController.cs)).
- [ ] **Fix `PlayerController` initialization & 1-frame input lag:** `PlayerController.Awake()` sets `State = movingState` before `Controller.Start()` wires `OnEnterState`, and `Update()` calls `ManageInput()` after `State.OnUpdate?.Invoke()` ([PlayerController.cs](Assets/Scripts/Gameplay/Actors/Player/PlayerController.cs)).
- [ ] **Fix `Dodge` vs `Interpolate` timing mismatch and `Dodge.Cancel()` overriding death/disable:** `Interpolate` yields 1 frame before starting while `Controller.PerformAction` starts counting immediately, and `Dodge.Cancel()` forces `movingState` during `OnDied()`/`OnDisable()` ([Dodge.cs](Assets/Scripts/Gameplay/Actions/Dodge.cs), [Interpolate.cs](Assets/Scripts/Infrastructure/Interpolator/Interpolate.cs)).
- [ ] **Check pending shots and jump durations.** `RangedWeapon.TryExecuteAttack` can change aim during preparation. Confirm the intended targeting rule. Test jump cancellation and invalid execution durations.
- [ ] **Fix `PlayerSlowMotion.Restore()` overwriting external pauses:** Restoring `previousTimeScale` unpauses the game if another system paused while slow-motion was active ([PlayerSlowMotion.cs](Assets/Scripts/Gameplay/Actors/Player/PlayerSlowMotion.cs)).
- [ ] **Apply `Stats.MaxHealthPerc`:** `EquipmentDrop` rolls `maxHealthPerc` and `Stats.MaxHealthPerc` stores it, but `Entity.AddHealth` clamps against raw `stats.MaxHealth` with no `EffectiveMaxHealth` calculation ([Stats.cs](Assets/Scripts/Gameplay/Actors/Entities/Stats.cs), [Entity.cs](Assets/Scripts/Gameplay/Actors/Entities/Entity.cs)).
- [ ] **Scale stacked `Buff` stats or clarify stacking contract:** `Buff.AddStack()` increments `StackCount`, but `Entity.UpdateStats()` applies `modifier.Stats` only once regardless of stack count ([Buff.cs](Assets/Scripts/Gameplay/Actors/Buff.cs), [Entity.cs](Assets/Scripts/Gameplay/Actors/Entities/Entity.cs)).

## Pooling & Lifecycle Fixes

- [ ] **Verify first navigation tick on reuse.** `EnemyManager.SpawnEnemy` sets idle state, health, level and targets after activation. Check `pathTimer` and the agent before and after placement.
- [ ] **Activate-after-place or pre-reset in `Pooler.SpawnFromPool`:** `Pooler.SpawnFromPool` calls `pool.Get()` (`SetActive(true)` -> `OnEnable()`) before `SetPositionAndRotation`, so components read stale pooled transforms during `OnEnable()` ([Pooler.cs](Assets/Scripts/Infrastructure/Pooler/Pooler.cs)).
- [ ] **Check pooled animation and UI.** Verify body callbacks run once on re-enable, player attack layer weight resets, enemy animation speed recovers and health bars start full.
- [ ] **Guard singleton/component nulls in `OnEnable`/`Awake`:** Check `EntityManager.Instance` in `DamageGlow`, `EnemyManager`, and `RewardManager`; check `orbitalFollow` in `ArenaCameraInput`; check `playerController` in `PlayerRiggingController.OnDisable()`.

## Incomplete & Unwired Features

- [ ] **Wire `GameplayEffect.Dodge` in `PlayerEffectsModule`:** `GameplayEffect.Dodge` exists in `EffectsManager` and `ArenaEffectsSetup`, but nothing triggers it at runtime ([PlayerEffectsModule.cs](Assets/Scripts/Presentation/Effects/PlayerEffectsModule.cs)).
- [ ] **Verify spell loadouts after a restart.** `Controller.OnEnable` activates serialized spells. Confirm online and offline equipment changes leave exactly one active combination per selected spell.
- [ ] **Complete `Exterminate` and `Survival` missions:** `Exterminate` spawns 5 enemies without death tracking or completion; `Survival` has no enemy spawning or win condition ([Exterminate.cs](Assets/Scripts/Game/Missions/MissionTypes/Exterminate.cs), [Survival.cs](Assets/Scripts/Game/Missions/MissionTypes/Survival.cs)).
- [ ] **Implement or remove `AudioManager` stub:** `RegisterController`/`DeregisterController` are empty, `Play` is unused/allocating, and `SoundGroup` is not `[Serializable]` ([AudioManager.cs](Assets/Scripts/Presentation/Audio/AudioManager.cs), [Sounds.cs](Assets/Scripts/Presentation/Audio/Sounds.cs)).
- [ ] **Wire `EnemyType` variants and `SmallGrunt` asset:** `AttackCircle` and `AttackWithCone` are unused by `EnemyController`; `SmallGrunt.fbx` is not yet wired into an enemy prefab ([EnemyController.cs](Assets/Scripts/Gameplay/Actors/Enemies/EnemyController.cs), [docs/character-style.md](docs/character-style.md)).
- [ ] **Preserve XP overflow on level-up:** `Entity.AddExperience` clears `CurrentExperience = 0f` in `SetLevel` instead of carrying excess XP forward ([Entity.cs](Assets/Scripts/Gameplay/Actors/Entities/Entity.cs)).
- [ ] **Fix `PlayerControls.inputactions` empty bindings & control scheme:** Remove empty bindings on `Move` and `Look`, and include `<Mouse>`/`<Gamepad>` or split control schemes properly ([PlayerControls.inputactions](Assets/Scripts/Infrastructure/Input%20System/PlayerControls.inputactions)).

## Architecture, Performance & Cleanup

- [ ] **Resolve `GameManager` vs `Mission` duplicate `EnemyManager`:** Consolidate whether `EnemyManager` and `ControllerSpawner` belong to `Enemy Services` or `Mission` ([GameManager.cs](Assets/Scripts/Game/Managers/GameManager.cs), [Mission.cs](Assets/Scripts/Game/Missions/Mission.cs)).
- [ ] **De-duplicate & eliminate hot-path allocations:** Remove LINQ/arrays in `EnemyManager` coroutines, `AddComponent<Interpolate>()` churn in `Dodge` and `Rigging`, `new System.Random()` in `CalculationHelper`, and per-update `GetComponentInParent` calls in `PlayerAutoAttack`.
- [ ] **Split oversized multi-responsibility classes:** Separate `PlayerController` (input vs physics/hover vs aiming), `Controller` (state machine vs actions vs buffs vs combat), and `GridBooleanDestruction` (baked data vs runtime chunk rendering vs mouse input).
- [ ] **Fix file/class/folder mismatches and remove dead files:** Align `PersistentStatManager.cs`, `MissionEditor.cs`, `ChunkGenerator.cs`, `ClientPlayerMovement.cs`, `CalculationsHelper.cs`; move `Assets/Scripts/Controllers/HitRagdollManager.*.cs` into `Presentation/Animation/Ragdoll/`; remove shadowed legacy files (`Chunks/CapFace.cs`, `Cell.cs`, `RuntimeChunk.cs`, `V.cs`) and unused `PlayerPrefsPersistentStatStorage.cs` if unneeded.
- [ ] **Fix Windows path in `EffectsSmokeCheck.cs`:** Replace hardcoded `"/tmp/spell-feel-smoke-result"` with `Path.Combine(Path.GetTempPath(), ...)` or a project-relative path ([EffectsSmokeCheck.cs](Assets/Scripts/Presentation/Effects/Editor/EffectsSmokeCheck.cs)).
