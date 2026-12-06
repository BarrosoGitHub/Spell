# Player boxing animations

The player's presentation uses the imported Boxing-5, Hook and Boxing-4 clips. Their Model Importer settings use Humanoid animation so they retarget to the player's existing Humanoid Avatar. The original Boxing clip remains available as a reference.

## Animator contract

| Parameter | Type | Purpose |
| --- | --- | --- |
| `OnAttack` | Trigger | Requests a punch and expires after one scaled second. |
| `AttackIndex` | Int | Selects the next clip in the repeating 0 → 1 → 2 → 0 sequence. |

| AttackIndex | Clip |
| --- | --- |
| 0 | `Assets/Models/Animations/Combat/Styles/Boxing/Boxing-5.fbx` |
| 1 | `Assets/Models/Animations/Combat/Styles/Boxing/Hook.fbx` |
| 2 | `Assets/Models/Animations/Combat/Styles/Boxing/Boxing-4.fbx` |

PlayerAnimationController listens to the existing Controller.OnAttack event. Each request sets AttackIndex to the next value in the repeating 0 → 1 → 2 → 0 sequence, enables the upper-body attack layer, and sets the OnAttack trigger. Disabling the component resets the sequence so its next request uses index 0. The Animator selects the matching punch through its indexed transitions. The punch transitions allow re-entering the same state, so repeated requests for the same index restart the punch instead of leaving it on its final frame.

A coroutine explicitly resets the trigger one scaled game-time second after the latest request. New requests stop the previous coroutine and start a fresh one. Leaving movement, becoming airborne or disabling the component clears the trigger and stops its pending coroutine immediately. Unity may consume the trigger earlier when a transition uses it. Resetting the trigger does not stop or rewind a playing animation.

The Boxing Attacks override layer retains its upper-body Avatar Mask, so base-layer locomotion continues below the torso. Layer activation is handled by PlayerAnimationController; the deleted BoxingAttackLayerState script is not required. IceWeapon.TryExecuteAttack validates and prepares one shot without emitting, returning true to start the punch. AnimationEventReceiver on the Animator object receives Shoot and EndAttackAnimation markers, validates their source state and maps Right/Left to cached hand transforms. CombatHandler subscribes through its serialized Animation Events reference and forwards release/cancellation to the equipped weapon. PlayerAnimationController has no combat-handler reference or animation-event callbacks. IceWeapon owns preparation, release and cancellation. Pending shots reject further requests while aim keeps updating. Cooldown begins at preparation; duplicate events cannot fire twice. Multishot extras begin only after release and retain the same hand. Action, airborne, state, disable and animation-end callbacks cancel unreleased shots. Boxing-4 includes its missing Right-hand Shoot marker at 0.325 seconds.

## Temporary arm IK disable

PlayerRiggingController's private serialized `enableArmIK` setting defaults to false. Arm rig and both arm constraint weights are zeroed during startup/enable and teardown. Shooting and delayed weight setters cannot re-enable arms while this setting is off. Arm target updates are skipped. Existing arm rigs, targets, metadata and references are preserved for later use. Leg IK and head/chest aiming remain active.

For tuning in Unity, check the three punches while idle and moving, rapid successive attacks, return to locomotion, interruption by dodge or becoming airborne, and disable/re-enable. Gameplay scene Play Mode testing remains separate from standalone compilation and isolated Animator validation.
