# Presentation, Animation & Effects (`Assets/Scripts/Presentation/` & `Controllers/`)

Technical reference for character animation, rigging, Humanoid Foot IK, active physics ragdoll, modular Feel feedbacks, ice/damage VFX, UI, camera, audio, and debug tooling.

## 1. Animation, Rigging & Animation LOD

- [PlayerAnimationController.cs](../Assets/Scripts/Presentation/Animation/PlayerAnimationController.cs) & [PlayerAnimationData.cs](../Assets/Scripts/Presentation/Animation/PlayerAnimationData.cs): Syncs visual model position/rotation/acceleration tilt (`FixedUpdate` state callbacks), updates `HorizontalSpeed` & `VerticalSpeed` (`Update`), maps `OnGroundedChanged`, `OnActionInstancePerformed`, `OnStateChanged`, and `OnTryExecuteAttack` to Animator parameters (`"Boxing Attacks"` layer, `AttackIndex` cycling 0–2, 1 s trigger reset).
- [PlayerRiggingController.cs](../Assets/Scripts/Presentation/Animation/PlayerRiggingController.cs): Drives `aimRig` (`ChestConstraint` weighted by `torsoAimWeight` + `HeadConstraint`) and `armsRig` (`TwoBoneIKConstraint` weighted by `armAimWeight`, synced to `AnimationEventReceiver`'s active shooting hand) on `OnTryExecuteAttack`, snapping targets and rig weights immediately with no smoothing and releasing after `shootingPoseHoldTime`.
- [EnemyAnimationController.cs](../Assets/Scripts/Presentation/Animation/EnemyAnimationController.cs) & [EnemyRiggingController.cs](../Assets/Scripts/Presentation/Animation/EnemyRiggingController.cs): Syncs enemy model transform with `EnemyController` states (facing `Target` or `navMeshAgent.velocity`), drives `HorizontalSpeed` / `ActionVariationIndex`, and blends `aimRig` weight during `pursuingState`.
- [AnimationEventReceiver.cs](../Assets/Scripts/Presentation/Animation/AnimationEventReceiver.cs): Validates Animator state hash on `"Boxing Attacks"` layer for `StartShoot`, `Shoot`, and `EndAttackAnimation` clip events and raises `ShootStarted(Transform hand)`, `ShootRequested(Transform hand)`, and `AttackEnded`. Also invokes `AttackEnded` on `OnDisable()`.
- [AnimationLodManager.cs](../Assets/Scripts/Presentation/Animation/AnimationLodManager.cs) & [AnimatorFrequency.cs](../Assets/Scripts/Presentation/Animation/AnimatorFrequency.cs): `AnimationLodManager` (`[DefaultExecutionOrder(200)]`) tracks active `EnemyController`s via `ControllerSpawner` using a flat swap-and-pop list and golden-ratio staggered timers, stepping `AnimatorFrequency` (`animator.Update(elapsed)` + manual `RigBuilder.Evaluate(elapsed)`) at `30 Hz` (`<= 15 m`), `15 Hz` (`15–40 m`), and `5 Hz` (`> 40 m`).

## 2. Standalone Foot Placement (`Breakline.Animation`)

The Footwerk dependency is removed; [FootPlacementIK.cs](../Assets/Scripts/Presentation/Animation/FootPlacement/FootPlacementIK.cs) and [BreaklineFootPlacement.cs](../Assets/Scripts/Presentation/Animation/FootPlacement/BreaklineFootPlacement.cs) provide standalone Humanoid IK:

- **Wiring:** Attach both components to the Humanoid `Animator` object, assign `player` on `BreaklineFootPlacement`, and leave **IK Pass** enabled on the Animator's base layer.
- **Behavior:** `BreaklineFootPlacement` enables `FootPlacementIK.SetGroundedMovement(active, groundMask)` only when `player` is enabled, grounded, and in `movingState`. In `OnAnimatorIK(0)`, `FootPlacementIK` casts two downward rays per frame (ignoring triggers, rejecting slopes `> 55°`), locks near-ground stance feet (`<= 0.07 m`) in the hit surface's local coordinates (following moving/rotating platforms), releases locks on lift (`> 0.16 m`), upward speed (`> 0.3 m/s`), lost ground, or horizontal stretch (`> 0.3 m`) with a `0.12 s` cooldown, and lowers `animator.bodyPosition` up to `0.18 m` to avoid leg overextension.
- **Note:** Keep character colliders off `groundLayers`.

## 3. Active Ragdoll & Recovery

Split across [HitRagdollManager.cs](../Assets/Scripts/Presentation/Animation/Ragdoll/HitRagdollManager.cs), [RagdollHitbox.cs](../Assets/Scripts/Presentation/Animation/Ragdoll/RagdollHitbox.cs), [HitRagdollManager.Setup.cs](../Assets/Scripts/Controllers/HitRagdollManager.Setup.cs), and [HitRagdollManager.Recovery.cs](../Assets/Scripts/Controllers/HitRagdollManager.Recovery.cs):

- **Setup:** Builds a 11-limb `"Torque ragdoll rig"` (`Hips` through `Legs`) with `CapsuleCollider`s, `Rigidbody`s, `RagdollHitbox`es (`VisibleBone` link), `HingeJoint` knees/elbows, and `ConfigurableJoint`s, ignoring self-collisions and `rootCollider`.
- **Simulation:** `Update()` restores pure animated local pose before Animator evaluation; `FixedUpdate()` computes per-limb `Strength` (`overall * region * (1 - impact)`), switches dynamic limbs when `< 1f`, applies PD joint-tracking torque and gravity compensation; `LateUpdate()` blends visible bone local transforms between physics and animation and caches `visiblePose`.
- **Impulses & Get-Up:** `ApplyImpulse(...)` softens the struck limb and applies `AddForceAtPosition` (`ForceMode.Impulse`). On `GettingUp` (`Recovery.cs`), `MoveRecoveryRoot` keeps the controller aligned with the fallen pelvis while `recoveryStrength <= 0`, selects face-up vs face-down clip via pelvis dot product, evaluates frame 0 cleanly, and blends `recoveryStrength` back to `1`.

## 4. Modular Feel Effects (`Assets/Scripts/Presentation/Effects/`)

[EffectsManager.cs](../Assets/Scripts/Presentation/Effects/EffectsManager.cs) (`[DefaultExecutionOrder(100)]`) is the single scene bridge to `MoreMountains.Feedbacks` (`MMF_Player`), exposing `GameplayEffect` (`Shot`, `Hit`, `CriticalHit`, `Kill`, `PlayerDamage`, `Dodge`, `Landing`, `Wave`, `BossWave`, `LevelUp`, `RewardSelected`, `MissionComplete`) with per-effect enable toggles and unscaled cooldowns:

- [PlayerEffectsModule.cs](../Assets/Scripts/Presentation/Effects/PlayerEffectsModule.cs) — `OnTryExecuteAttack` -> `Shot`; `OnGroundedChanged` -> `Landing` (after `> 0.2 s` airborne). *(`Dodge` is not currently wired.)*
- [CombatEffectsModule.cs](../Assets/Scripts/Presentation/Effects/CombatEffectsModule.cs) — `EntityManager.OnInteraction` -> `PlayerDamage` / `CriticalHit` / `Hit`; `OnControllerDied` -> `Kill`.
- [ProgressionEffectsModule.cs](../Assets/Scripts/Presentation/Effects/ProgressionEffectsModule.cs) — `OnControllerLeveledUp` -> `LevelUp`; `OnRewardSelected` -> `RewardSelected`; `MissionManager` / `EndlessWaves` -> `Wave`, `BossWave` (every 5th wave), `MissionComplete`.

All three implement `IDisposable` and are disposed in `EffectsManager.OnDisable()` alongside stopping/restoring feedbacks and clearing particles.

## 5. Ice VFX, Projectiles, Boss Spikes & Damage Glow

- [IceEffect.cs](../Assets/Scripts/Presentation/IceEffect.cs), [IceEffectData.cs](../Assets/Scripts/Presentation/IceEffectData.cs), & [IceEffectOverlay.cs](../Assets/Scripts/Presentation/IceEffectOverlay.cs): `[ExecuteAlways]` generic surface freeze shader controller (`"Spell/Ice Effect"`) using `HideFlags.DontSave` overlay renderers, `MaterialPropertyBlock` parameters (thickness, feathered sphere mask, stylized crystal facets, crack glow, noise breakup, rim), `LODGroup` insertion at runtime, and `SmoothStep` freeze/hold/thaw transitions (supports full mesh, `Transform` anchor, or world hit point).
- [AttackHandIceEffect.cs](../Assets/Scripts/Presentation/AttackHandIceEffect.cs): Bridges `AnimationEventReceiver` (`ShootStarted`, `ShootRequested`, `AttackEnded`) to `IceEffect` on the active hand bone (`Player 1.prefab`), handling same-frame `StartShoot`/`Shoot` events before thawing or clearing.
- [IceProjectileDisplay.cs](../Assets/Scripts/Presentation/IceProjectileDisplay.cs) & [IceImpactDisplay.cs](../Assets/Scripts/Presentation/IceImpactDisplay.cs): Subscribes to `IceWeapon.OnCast` to emit particle lances, and listens to `IceParticleDamage.OnImpact` to embed up to `128` pooled icicle shards in hit transforms or `RagdollHitbox.VisibleBone` space (auto-destroyed on pooled target disable via `EmbeddedIcicleLifetime`).
- [DodgeIceEffect.cs](../Assets/Scripts/Presentation/DodgeIceEffect.cs): Pre-allocates 48 `VisualEffect` GameObjects under `"Dodge Frozen Trail"` and deposits ground-raycasted frost patches every `0.3 m` during `Dodge` execution.
- [BossSpikeEffect.cs](../Assets/Scripts/Presentation/BossSpikeEffect.cs): Drives ground warning cylinder and spike eruption animation (`0.15 s` rise, hold to `0.5 s`, `0.35 s` retract).
- [DamageGlow.cs](../Assets/Scripts/Presentation/DamageGlow.cs): Pre-clones red emissive material arrays in `Awake()`, swaps `sharedMaterials` for `0.18 s` on `EntityManager.OnInteraction` attack hits, and destroys cloned materials on `OnDestroy()`.

## 6. Camera, UI, Audio, Debug & Editor Tools

- [ArenaCameraInput.cs](../Assets/Scripts/Presentation/Camera/ArenaCameraInput.cs): Uses `Mouse.current` middle-drag orbit and scroll zoom on `CinemachineOrbitalFollow` (`[14, 24]` m) with `Time.unscaledDeltaTime`.
- [HealthBar.cs](../Assets/Scripts/Presentation/UI/HealthBar.cs): World-space billboard bar subscribing to `controller.entity.OnHealthChanged` in `Start()`/`OnDestroy()`.
- [RewardDisplay.cs](../Assets/Scripts/Presentation/UI/RewardDisplay.cs) & [RuneRewardCard.cs](../Assets/Scripts/Presentation/UI/RuneRewardCard.cs): Builds a 3-card UGUI reward overlay in `Awake()`, reacts to `RewardManager.OnRewardsGenerated`, animates cards with unscaled time, and calls `RewardManager.SelectReward` after a `0.18 s` realtime delay.
- [AudioManager.cs](../Assets/Scripts/Presentation/Audio/AudioManager.cs) & [Sounds.cs](../Assets/Scripts/Presentation/Audio/Sounds.cs): Legacy stub (`RegisterController`/`DeregisterController` are empty; `Play` is private and unused).
- [DebugManager.cs](../Assets/Scripts/Presentation/Debug/DebugManager.cs) + 7 debug modules (`AttackRangeDebugModule`, `DamageNumbersDebugModule`, `EnemyLabelsDebugModule`, `EssenceBalanceDebugModule`, `GameplayLoggingDebugModule`, `PersistentStatLevelsDebugModule`, `PlayerStatsDebugModule`): Toggleable runtime diagnostics (ground range ring, 64 pooled `MMFloatingTextMeshPro` damage numbers, IMGUI stat/currency panels, combat/mission logs).
- **Editor Tools:** [ArenaEffectsSetup.cs](../Assets/Scripts/Presentation/Effects/Editor/ArenaEffectsSetup.cs), [EffectsSmokeCheck.cs](../Assets/Scripts/Presentation/Effects/Editor/EffectsSmokeCheck.cs), [ArenaLightingBaker.cs](../Assets/Scripts/Presentation/Editor/ArenaLightingBaker.cs), and [IceEffectEditor.cs](../Assets/Scripts/Presentation/Editor/IceEffectEditor.cs).
