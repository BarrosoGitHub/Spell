# Game Features & Current Status

High-level overview of implemented features in **Spell**, verified directly against the current C# codebase, `CloudCode/`, and Unity assets.

## Core Player Loop

1. **Bootstrap & Cloud Login:** On launch, `GameManager` initializes scene services, signs in anonymously via Unity Authentication, provisions/validates protected Cloud Save records (`inventory`, `equipped`, `currencies`, and `persistentStatLevel`), loads inventory, equipped loadout, and persistent stat bonuses onto the player, and sets `GameState.Playing`.
2. **Arena Combat:** The player navigates using physics-hover movement, automatically acquires visible enemies in weapon range (or aims with the mouse), slows time on right-mouse hold, dodges with a sweep-tested kinematic dash, and casts ranged ice lances with multishot support.
3. **XP, Leveling & Rune Rewards:** Defeating enemies grants XP (`target.entity.Level`). Leveling up (`Level * 2` XP) triggers `RewardManager` to present 3 weighted random `Rune` equipment choices via `RewardDisplay`; selecting a card applies permanent run stat modifiers.
4. **Missions & Waves:** `MissionManager` defaults to `EndlessWaves`, using [per-type progression curves](game-flow-and-cloud.md#tuning-endless-waves) for Normal, Mutated, Tank and Boss enemies. The default profile starts Boss waves at 5 and repeats them every five waves.
5. **Persistent Meta-Progression:** Server-validated Cloud Code transactions spend `Essence` to upgrade any of 13 persistent stats (`ProcessTransaction.js`).

## Controls (`PlayerControls.inputactions` & Component Inputs)

| Action / Input | Binding | Handler |
| --- | --- | --- |
| **Move** | `WASD` (`PlayerControls.Player.Move`) | `PlayerController` (camera-relative hover movement) |
| **Dodge / Jump** | `Space` / Gamepad South (`PlayerControls.Player.JumpPressed`) | `PlayerController.TryDodge()` -> `Dodge` action |
| **Manual Aim & Attack** | Mouse cursor + Left Mouse (`PlayerControls.Player.AttackPressed`) | `PlayerController` (`CalculationHelper.TryGetMouseAimPoint` + `Shoot`) |
| **Auto-Attack** | Automatic in `movingState` | `PlayerAutoAttack` (nearest visible enemy with clear LOS) |
| **Slow Motion** | Hold Right Mouse (`Mouse.current.rightButton`) | `PlayerSlowMotion` (`0.05x` time scale) |
| **Camera Orbit & Zoom** | Hold Middle Mouse + Scroll Wheel (`Mouse.current`) | `ArenaCameraInput` (`CinemachineOrbitalFollow`) |
| **Chunk Destruction** | Left Mouse Click (`Mouse.current.leftButton`) | `GridBooleanDestruction.Update()` (`ChunkGenerator.cs`) |

> [!NOTE]
> `PlayerControls.inputactions` defines `JumpReleased` and `JumpTap` actions that are not currently subscribed in `PlayerController`, and `Move`/`Look` contain leftover empty bindings.

## Combat, Enemies & World Systems

- **Player Combat:** `CombatHandler` spawns `startingWeapon` (currently `IceWeapon.prefab`, with `FireWeapon.prefab` also available) onto the player's weapon socket and synchronizes firing with `"Boxing Attacks"` animation events (`AnimationEventReceiver`). `RangedWeapon` (`FireWeapon` / `IceWeapon`) supports attack speed cooldowns and `MultishotChance` extra shots; `FireProjectileDisplay` and `FireImpactDisplay` launch fireball trails and pooled `TinyExplosion` bursts (while `IceProjectileDisplay` and `IceImpactDisplay` emit particle lances and embed up to 128 pooled icicle shards).
- **Spells & Buffs:** `Spell` definitions (`SpellType`, `PassiveSpell`, `ActiveSpell` with per-controller cooldown tracking) live under `Assets/Scripts/Gameplay/Spells/`, separated from concrete implementations under `Passive/` (`SlowSpell` 50% chance slow debuff, `ShatterSpell` stacking debuff triggering bonus attack at 3 stacks) and `Active/` (`IceSpikeSpell` area `% damage` eruption emitting `OnPrepareArea` / `OnErupt`), backed by ScriptableObject assets in `Assets/Scriptable Objects/Modifiers/` while `Controller` manages `Buff` stacking/expiry.
- **Enemy Archetypes (`EnemyType`):**
  - `Normal` (`Enemy_normal.prefab`, `NormalStats.asset`) — uses `AttackDirectional`
  - `Tank` (`Enemy_tank.prefab`, `TankStats.asset`) — uses `AttackDirectional`
  - `Mutated` (`Enemy_mutated.prefab`, `MutatedStats.asset`) — uses `AttackJump` parabolic NavMesh-clipped leap
  - `Boss` (`Enemy_boss.prefab`, `BossStats.asset`) — uses `AttackSummonSpike` with `BossSpikeEffect` ground warning and eruption
  - `SmallGrunt` (`Assets/Models/Enemy/SmallGrunt/SmallGrunt.fbx`) — procedural Blender test mesh; not yet wired into an enemy prefab
- **Physics Hit Reactions & Recovery:** `HitRagdollManager` tracks an active 11-limb physics rig over the animator pose, applies localized hit impulses via `RagdollHitbox`, and blends back through face-up/face-down `GettingUp` recovery animations.
- **Animation & Foot Placement:** `PlayerAnimationController`, `PlayerRiggingController`, `FootPlacementIK` + `BreaklineFootPlacement`, and `AnimationLodManager` + `AnimatorFrequency` (30/15/5 Hz distance-based LOD stepping).
- **Destructible Geometry:** `GridBooleanDestruction` (`ChunkGenerator.cs`) voxelizes source meshes into 8x8x8 chunks, pre-bakes contour-matched internal cap faces (`CapContourBaker`), and dynamically carves explosion craters.
- **Building & City NavMeshes:** `BuildingNavMeshBaker` and `CityNavMeshBaker` bake async `NavMeshData` surfaces (including rooftops) while excluding blocking layers.

## Feature Readiness Matrix

Verified against current C# code (not inferred from old docs):

| Feature | Status | Verified Caveats |
| --- | --- | --- |
| **Hover movement, slow-mo, dodge, camera** | Implemented | `Dodge.Cancel()` forces `movingState` even on death/disable; `PlayerSlowMotion` runs in `PlayerController.Update()`. |
| **Auto-attack & mouse aiming** | Implemented | `PlayerAutoAttack` uses non-allocating queries; `IceWeapon` cooldown & multishot work. |
| **Combat damage & Shatter spell** | Partial | Standard attack scaling (`FinalValuePercentage = 1f`), mitigation, and non-recursive `ShatterSpell` bonus hits work; `MaxHealthPerc` is unused. |
| **Enemy spawning & group AI** | Implemented | `EnemyManager.SpawnEnemy` restores level, health, targets and idle state after activation. Verify first-frame placement and navigation on reuse. |
| **Missions (`EndlessWaves`, `MobTest`)** | Partial | `EnemyManager` requires a spawner. Animation LOD listens to a different one. Check failed starts. Exterminate and Survival lack automatic completion. |
| **Cloud Auth, Save & Transactions** | Implemented | `InitializePlayerData.js`, `SetEquipped.js`, `GetPersistentStats.js`, `ProcessTransaction.js` + C# clients (`InventoryManager`, `EquippedManager`, `PlayerPersistentStatManager`, `CurrencyManager`) are complete; `PlayerPrefsPersistentStatStorage` is unused. |
| **Level-up equipment rewards & UI** | Implemented | `EquipmentDropTable` -> `RewardManager` -> `RewardDisplay` / `RuneRewardCard` work end-to-end. |
| **Feel feedbacks & VFX** | Implemented | `EffectsManager` + 3 modules, `HandEffect` (`HandEffectProfile` SO), `DamageGlow`; `GameplayEffect.Dodge` is never fired; `AudioManager` is an incomplete stub. |
| **Ragdoll & Foot Placement** | Implemented | 11-limb active ragdoll + `GettingUp` recovery and Humanoid `FootPlacementIK` are implemented. |
| **Destructible chunks & NavMesh baking** | Implemented | `GridBooleanDestruction` handles mouse click destruction directly in `Update()`; 4 legacy chunk files are unused. |
| **Networking (`ClientPlayerMovement.cs`)** | Stub | Single `NetworkBehaviour` (`Client`) toggling `controller.enabled` for `IsOwner`. |
