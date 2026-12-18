# Gameplay Systems (`Assets/Scripts/Gameplay/`)

Technical reference for actors, state machines, actions, combat, stats, damage formulas, spells, equipment, and currencies. All scripts under `Assets/Scripts/Gameplay/` currently live in the global namespace.

## 1. Actor State Machine & Action Pipeline

### `Controller` & `State`
- [Controller.cs](../Assets/Scripts/Gameplay/Actors/Controller.cs) is the abstract base for `PlayerController` and `EnemyController`. It owns:
  - **Identity & Components:** `Entity entity`, `Collider col`, `Rigidbody rb`, `CombatHandler weaponHandler`, `StatProfile statProfile`.
  - **State Machine:** Setting `State` runs `old.OnExitState?.Invoke()`, updates `currentStateName`, runs `new.OnEnterState?.Invoke()`, and fires `OnStateChanged?.Invoke(state)`. Assigning the same `State` reference is a no-op.
  - **Action Execution (`PerformAction`):** Cancels any active action, sets `CurrentActionInstance`, enters `action.preparing`, invokes `action.Preparing()`, schedules `action.executing` after `actionStats.preparingTime` via `Sequence`, and completes via `CompleteAction()` after `actionStats.executingTime`.
  - **Buff Lifecycle (`AddBuff`, `RemoveBuff`, `ClearBuffs`):** Validates active/alive entity, adds `Buff` as a `StatModifier` on `Entity`, and schedules expiry via `Sequence` (`WaitForSeconds`/scaled time).
  - **Combat Relay:** `Shoot(Vector3)` delegates to `weaponHandler.TryExecuteAttack(this, aimPoint)` and fires `OnTryExecuteAttack`. `AttackController(...)` routes interactions through `EntityManager.Instance.TryProcessInteraction(...)` and raises `OnHit` on `Attack` results.
- [State.cs](../Assets/Scripts/Gameplay/Actors/State.cs) holds `StateType` (`CONTINUOUS`, `PREPARING`, `EXECUTING`), `Name`, and 4 `Action` delegates (`OnEnterState`, `OnExitState`, `OnUpdate`, `OnFixedUpdate`).

### `PlayerController`, `PlayerAutoAttack` & `PlayerSlowMotion`
- [PlayerController.cs](../Assets/Scripts/Gameplay/Actors/Player/PlayerController.cs) uses `PlayerControls` (`Move`, `JumpPressed`, `AttackPressed`) and three `[Serializable]` data structs (`MovementData`, `GravityData`, `HoverData`):
  - **Locomotion & Strafe Target Lock:** Reads `Move` input (`Vector2`), aligns yaw to `cam.eulerAngles.y + Atan2(x, z)` normally or locks yaw onto the target for `strafeLockDuration` (`2 s`, refreshed on `OnTryExecuteAttack` — tracking live `Target` when shooting the auto-attacked enemy and falling back to the last `aimPoint` if killed or aiming manually, raising `OnStrafingChanged`), applies `10f * Max(0f, entity.stats.MovementSpeed) * moveDirection` (`ForceMode.Acceleration`), and applies per-axis exponential drag (`Pow(drag[axis], fixedDeltaTime / baselineFixedDeltaTime)`, default `(0.9, 1, 0.9)`).
  - **Hover Spring:** When `!rb.isKinematic`, casts a `0.1` radius sphere downward `1.35 m` against `groundMask`. `IsGrounded = hasGround && groundHit.distance <= rideHeight + 0.3f`. When grounded and `linearVelocity.y <= 0.5f`, applies spring-damper acceleration (`rideHeight = 1`, `springStrength = 300`, `springDamper = 10`); otherwise applies `gravityDirection * gravityScale` (`(0, 1, 0) * -9.81`).
  - **Dodge:** `JumpPressed` triggers `TryDodge()`, performing `ActionInstances[0]` (`Dodge`).
- [PlayerAutoAttack.cs](../Assets/Scripts/Gameplay/Actors/Player/PlayerAutoAttack.cs) runs during `GameState.Playing` while the player is alive, focused, and in `movingState`. Every `0.15 s` it queries `OverlapSphereNonAlloc` (growing up to `512` before falling back) within `entity.stats.Range`, filters enemies inside the camera viewport `[0, 1]^2` with clear `Physics.RaycastNonAlloc` LOS from both camera and weapon, keeps `playerController.Target` synced to the acquired enemy (or `null` when cleared/lost), and calls `playerController.Shoot(bounds.center)`.
- [PlayerSlowMotion.cs](../Assets/Scripts/Gameplay/Actors/Player/PlayerSlowMotion.cs) scales `Time.timeScale` and `Time.fixedDeltaTime` by `slowMotionTimeScale` (`0.05f` clamped to `[0.01, 1]`) while RMB is held and the app is focused, restoring prior values on release, focus loss, or disable.

### `EnemyController` & `ActionInstance`s
- [EnemyController.cs](../Assets/Scripts/Gameplay/Actors/Enemies/EnemyController.cs) provides shared navigation, idle/pursuit/death states, and `GettingUp` recovery. Path updates are throttled to `0.25 s`. The concrete prefab controllers identify their enemy type and select their primary attack:
  - `EnemyNormalController` and `EnemyTankController` use the shared `AttackDirectional(0.9f, 0.5f)`.
  - `EnemyMutatedController` uses `AttackJump(0.9f, 0.75f)`.
  - `EnemyBossController` uses `AttackSummonSpike`.

[EnemyAttackMovement](../Assets/Scripts/Gameplay/Actions/Attacking/EnemyAttackMovement.cs) handles the shared navigation changes for circle, cone, directional and jump attacks. Each attack retains its own targeting and hit rules.

| Action | File | Behavior |
| --- | --- | --- |
| `Dodge` | [Dodge.cs](../Assets/Scripts/Gameplay/Actions/Dodge.cs) | Kinematic `Interpolate` dash (`Speed = 10f`) with `rb.SweepTest` wall stop; restores `movingState` on complete/cancel. |
| `AttackDirectional` | [AttackDirectional.cs](../Assets/Scripts/Gameplay/Actions/Attacking/AttackDirectional.cs) | Stops agent, faces target, checks local box/wedge (`0 <= z <= range`, `|x| <= tan(halfAngleDeg) * range`). |
| `AttackJump` | [AttackJump.cs](../Assets/Scripts/Gameplay/Actions/Attacking/AttackJump.cs) | Subclasses `AttackDirectional` (`range = 7`, `JumpHeight = 1.5`, `HitRadius = 1`). Tracks target at `90 deg/s` in `preparing`; leaps along parabolic NavMesh-raycast-clipped arc in `executing`. |
| `AttackSummonSpike` | [AttackSummonSpike.cs](../Assets/Scripts/Gameplay/Actions/Attacking/AttackSummonSpike.cs) | Samples NavMesh within `3 m` of target, triggers `BossSpikeEffect.ShowWarning` (`1.2 s`), then `Erupt()` (`0.9 s`, hits within `1.5 m` horizontal, `2.5 m` vertical). |
| `AttackCircle` | [AttackCircle.cs](../Assets/Scripts/Gameplay/Actions/Attacking/AttackCircle.cs) | Radial horizontal distance check (`range = 4f`). *Currently unused by `EnemyController`.* |
| `AttackWithCone` | [AttackWithCone.cs](../Assets/Scripts/Gameplay/Actions/Attacking/AttackWithCone.cs) | Horizontal cone dot-product check (`range = 5f`, `halfAngleDeg = 30f`). *Currently unused by `EnemyController`.* |
| `GettingUp` | [GettingUp.cs](../Assets/Scripts/Gameplay/Actions/Events/GettingUp.cs) | Disables `navMeshAgent` during `preparing`, transitions back to `pursuingState` or `idlingState` on complete/cancel. |

## 2. Stats, Formulas & Interaction Pipeline

```mermaid
flowchart LR
    Source["Source Stats (StatProfile + Level + StatModifiers)"] -->|"GetDamage(isCritical)"| Calc["EntityManager.CalculateDamage"]
    Ctx["InteractionContext (FinalValuePercentage)"] --> Calc
    Calc -->|"raw * FinalValuePercentage"| Mit["Target Stats.MitigateDamage"]
    Mit -->|"Max(0, incoming - EffectiveDefense)"| HP["Target Entity.AddHealth(-mitigated)"]
    HP -->|"<= 0"| Die["OnControllerDied + AddExperience(target.Level)"]
```

### Stat Aggregation ([Entity.cs](../Assets/Scripts/Gameplay/Actors/Entities/Entity.cs), [Stats.cs](../Assets/Scripts/Gameplay/Actors/Entities/Stats.cs))
`Entity.UpdateStats()` rebuilds `stats` from `StatProfile.CreateBaseStats()`, adds `StatProfile.GetBonus(Level)` (`gain * (Max(1, Level) - 1)`), and sequentially adds every active `StatModifier.Stats` (`PersistentStat`, `Equipment`, `Buff`).

`EntityManager.AddStance(controller, stance)` replaces the current stance. The entity applies its multipliers once after adding the other modifiers. Passing `null` clears the stance. Damage percentage bonuses still apply to the scaled base damage.

Derived properties in `Stats`:
- `Damage = BaseDamage * (1f + BaseDamagePerc)`
- `EffectiveAttackSpeed = AttackSpeed * (1f + AttackSpeedPerc)`
- `EffectiveDefense = Defense * (1f + DefensePerc)`
- `GetDamage(isCritical) = isCritical ? Damage * CriticalDamage : Damage`
- `MitigateDamage(incoming) = Max(0f, incoming - EffectiveDefense)`
- `IsInRange(origin, target)`: horizontal (`y = 0`) squared distance `<= Range * Range` (`Range > 0f`)
- **Leveling:** `LevelUpExperience = Level * 2f`. Reaching threshold calls `SetLevel(Level + 1)` and resets `CurrentExperience = 0f`.

### Known Combat Gaps
1. **`MaxHealthPerc` Ignored:** `Stats.MaxHealthPerc` is rolled on `EquipmentDrop` but never applied in `Stats` or `Entity.AddHealth`.
2. **Buff Stacks:** `Buff.AddStack()` increments `StackCount`, but `Entity.UpdateStats()` adds `modifier.Stats` once regardless of `StackCount`.

## 3. Weapons, Spells, Equipment & Currencies

- **Weapons:** [CombatHandler.cs](../Assets/Scripts/Gameplay/Combat/CombatHandler.cs) spawns `startingWeapon` under `weaponSocket`, emits `OnWeaponEquipped` and `OnMultishotStarted` (plus `IsMultishotPrepared`), routes `AnimationEventReceiver.ShootRequested` -> `Weapon.StartAttack(origin)` and `AttackEnded` -> `Weapon.CancelPreparedAttack()`, and relays `OnAttackConfirmed` to `Controller.AttackController`.
- [WeaponSpell](../Assets/Scripts/Gameplay/Spells/Weapon/WeaponSpell.cs) derives directly from Spell. Each weapon prefab assigns one asset and passes it through the confirmed attack context. Skill slots accept only [ControllerSpell](../Assets/Scripts/Gameplay/Spells/Controller/ControllerSpell.cs), the base for active and passive skills.
- **Weapon passives** roll once per confirmed projectile hit against a surviving enemy. Fire has a 30% chance to burn for 1% of max HP in four equal ticks over one scaled second per independent stack. Ticks ignore armor, cannot crit or trigger on-hit effects, and credit kills to the shooter. Ice has a 30% chance to apply the existing SlowBuff independently of SlowSpell. Earth has a 10% chance to push the enemy one unit away from the shooter along the NavMesh.
- **Ranged Weapons (`FireWeapon` / `EarthWeapon` / `IceWeapon`):** [RangedWeapon.cs](../Assets/Scripts/Gameplay/Combat/Weapons/Ranged/RangedWeapon.cs) (inherited by [FireWeapon.cs](../Assets/Scripts/Gameplay/Combat/Weapons/Ranged/FireWeapon.cs) and [IceWeapon.cs](../Assets/Scripts/Gameplay/Combat/Weapons/Ranged/IceWeapon.cs)) enforces `1f / Max(0.01f, EffectiveAttackSpeed)` cooldown, pre-rolls `MultishotChance` extra shots in `TryExecuteAttack` (`HasPreparedMultishot`), fires `OnCast(origin, velocity, Range, ConfirmContact)` and `OnMultishotStarted(origin, extraShots)` in `StartAttack`, spawns extra shots at `0.1 s` intervals, and bridges particle collisions via [ProjectileParticleDamage.cs](../Assets/Scripts/Gameplay/Combat/Weapons/Ranged/ProjectileParticleDamage.cs) / [IceParticleDamage.cs](../Assets/Scripts/Gameplay/Combat/Weapons/Ranged/IceParticleDamage.cs).
- **Spells (`Assets/Scripts/Gameplay/Spells/`):**
  - **Definitions:** [Spell.cs](../Assets/Scripts/Gameplay/Spells/Spell.cs) (`SpellType` includes `Passive`, `Active`, and `Weapon`), [PassiveSpell.cs](../Assets/Scripts/Gameplay/Spells/Controller/Passive/PassiveSpell.cs), [ActiveSpell.cs](../Assets/Scripts/Gameplay/Spells/Controller/Active/ActiveSpell.cs) (per-controller `Cooldown`, `CanCast`, `GetRemainingCooldown`, `TryCast`, `Cast(Controller)`), and [SpellProfileAsset.cs](../Assets/Scripts/Gameplay/Spells/SpellProfileAsset.cs).
  - **Passive Implementations (`Controller/Passive/`):** [SlowSpell.cs](../Assets/Scripts/Gameplay/Spells/Controller/Passive/SlowSpell.cs) (50% slow debuff on hit) and [ShatterSpell.cs](../Assets/Scripts/Gameplay/Spells/Controller/Passive/ShatterSpell.cs) (stack trigger on hit).
  - **Active Implementations (`Controller/Active/`):** [IceSpikeSpell.cs](../Assets/Scripts/Gameplay/Spells/Controller/Active/IceSpikeSpell.cs) targets `controller.Target` (clamped to `castRange`, or `fallbackDistance` forward), snaps to ground, optionally waits `eruptDelay` (`OnPrepareArea`), then triggers `OnErupt` and deals `damagePercentage` (`FinalValuePercentage`) AoE damage inside `areaRadius`.
  - On enable, controllers register and enable spells from their Spells list (both active and passive spells) and clean them up on disable. EntityManager.AddSpell and Controller.SetSpells update active and passive spells at runtime. GameManager creates CombinationManager and SpellCombinationInput under Combat Services and connects them to the current player. CombinationManager reads the current loadout on enable and listens to OnSpellAdded and OnSpellRemoved for runtime updates. SpellCombinationInput shares the player’s input actions and forwards directions to the manager. Disabling clears input, cooldowns and pending casts.
  - Set Combination on each active spell asset. J, K, L and I map to Left, Down, Right and Up. Ice Spike uses all four in that order. Allow up to one real-time second between steps. The first registered spell wins if two sequences are identical or one is a complete prefix of another. Replace SpellCombinationInput with a swipe handler calling `combinationManager.Submit(direction)` to use touch input.
- **Equipment & Drops:** [Equipment.cs](../Assets/Scripts/Gameplay/Equipment/Equipment.cs) (`SlotType.Rune`, `Rarity` `Common`..`Legendary`), [Rune.cs](../Assets/Scripts/Gameplay/Equipment/Rune.cs), [EquipmentRaritySettings.cs](../Assets/Scripts/Gameplay/Equipment/EquipmentRaritySettings.cs) (1–5 stat lines), [EquipmentDrop.cs](../Assets/Scripts/Gameplay/Equipment/EquipmentDrop.cs) (non-allocating 12-bit mask line selection across 12 `Vector2` stat ranges), and [EquipmentDropTable.cs](../Assets/Scripts/Gameplay/Equipment/EquipmentDropTable.cs) (weighted drop selection).
- **Currencies:** [Currency.cs](../Assets/Scripts/Gameplay/Currencies/Currency.cs), [EssenceCurrency.cs](../Assets/Scripts/Gameplay/Currencies/EssenceCurrency.cs), [AetherCurrency.cs](../Assets/Scripts/Gameplay/Currencies/AetherCurrency.cs), and [CurrencyData.cs](../Assets/Scripts/Gameplay/Currencies/CurrencyData.cs).
