# Player boxing animations

The player's presentation uses the imported Boxing-5, Hook and Boxing-4 clips. Their Model Importer settings use Humanoid animation so they retarget to the player's existing Humanoid Avatar. The original Boxing clip remains available as a reference.

## Animator contract

| Parameter | Type | Purpose |
| --- | --- | --- |
| `AttackIndex` | Int | Selects one of the three clips. |

| AttackIndex | Clip |
| --- | --- |
| 0 | `Assets/Models/Animations/Combat/Styles/Boxing/Boxing-5.fbx` |
| 1 | `Assets/Models/Animations/Combat/Styles/Boxing/Hook.fbx` |
| 2 | `Assets/Models/Animations/Combat/Styles/Boxing/Boxing-4.fbx` |

Successful primary casts notify PlayerAnimationController through the existing Controller.OnShoot event. It sets AttackIndex and directly plays the indexed punch on the Boxing Attacks layer, advancing through 0, 1, 2 and wrapping to zero. No Animator trigger or attack bool is used. Each of the three active clips has an EndAttackAnimation event at its final frame that clears the attack layer and plays No Attack. Projectile hits and multishot extras do not advance the sequence. Shooting uses its original immediate weapon emission; punch playback is presentation only.

Punch presentation requires a grounded player in movingState with no current action. State/action/ground changes end the punch, and the Animator layer cancels punches when action or airborne conditions apply. Disable unsubscribes and resets the sequence; enable synchronizes animation state and begins at index zero.

The Animator has a final upper-body override layer named Boxing Attacks. Its Boxing Upper Body Avatar Mask includes the torso, head, arms and fingers while excluding root motion, both legs and foot IK. The legs continue using the base layer’s locomotion during punches. BoxingAttackLayerState sets the layer weight to zero on entering No Attack and to one on entering a punch, so the empty state passes control back to base-layer locomotion. The existing OnShoot event starts each punch through Animator.Play. The EndAttackAnimation clip event returns to No Attack; it does not fire a projectile. Disabling/re-enabling PlayerAnimationController also resets the attack layer to No Attack. The original base state machine and its existing transition rules remain in place.

## Temporary arm IK disable

PlayerRiggingController's private serialized `enableArmIK` setting defaults to false. Arm rig and both arm constraint weights are zeroed during startup/enable and teardown. Shooting and delayed weight setters cannot re-enable arms while this setting is off. Arm target updates are skipped. Existing arm rigs, targets, metadata and references are preserved for later use. Leg IK and head/chest aiming remain active.

For tuning in Unity, check the three punches while idle and moving, rapid successive attacks, return to locomotion, interruption by dodge or becoming airborne, and disable/re-enable. Gameplay scene Play Mode testing remains separate from standalone compilation and isolated Animator validation.
