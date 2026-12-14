using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations.Rigging;

public class PlayerRiggingController : MonoBehaviour
{
    private const float AimBlendInDuration = 0.1f;
    private const float AimBlendOutDuration = 0.2f;
    private const float AimOutDelaySeconds = 1f;
    private const float ShootingYawOffsetDegrees = 20f;

    [Header("Targets")]
    public Transform AimTarget;
    public Transform LArmTarget;
    public Transform RArmTarget;
    public Transform LLegTarget;
    public Transform RLegTarget;

    [Header("Rigs")]
    [SerializeField] private Rig armsRig;
    [SerializeField] private Rig aimRig;

    [Header("Constraints")]
    [SerializeField] private MultiAimConstraint HeadConstraint;
    [SerializeField] private MultiAimConstraint ChestConstraint;
    [SerializeField] private TwoBoneIKConstraint LArmBoneIK;
    [SerializeField] private TwoBoneIKConstraint RArmBoneIK;
    [SerializeField] private TwoBoneIKConstraint LLegBoneIK;
    [SerializeField] private TwoBoneIKConstraint RLegBoneIK;

    public PlayerController playerController;
    private PlayerAnimationController playerAnimationController;

    private readonly Dictionary<Component, Interpolate> activeTweens = new();
    private Coroutine aimOutDelay;
    private float baseChestAimYaw;
    private float targetChestAimYawOffset;
    private Interpolate chestAimYawTween;

    private void Awake()
    {
        playerAnimationController = GetComponent<PlayerAnimationController>();
        if (ChestConstraint) baseChestAimYaw = ChestConstraint.data.offset.y;
        if (aimRig) aimRig.weight = 0f;
    }

    private void OnEnable()
    {
        if (playerController) playerController.OnTryExecuteAttack += SetShotAimTarget;

        if (!playerAnimationController) return;

        playerAnimationController.OnPreparingShooting += HandlePreparingShooting;
        playerAnimationController.OnExecutingShooting += HandleShooting;
    }

    private void OnDisable()
    {
        CancelAimOutDelay();
        StopAllCoroutines();

        if (playerController) playerController.OnTryExecuteAttack -= SetShotAimTarget;

        if (playerAnimationController)
        {
            playerAnimationController.OnPreparingShooting -= HandlePreparingShooting;
            playerAnimationController.OnExecutingShooting -= HandleShooting;
        }

        CancelAllTweens();
        if (aimRig) aimRig.weight = 0f;
        if (chestAimYawTween) chestAimYawTween.Cancel();
        chestAimYawTween = null;
        targetChestAimYawOffset = 0f;
        SetChestAimYawOffset(0f);
    }

    public Coroutine Delay(Action callback, float seconds)
    {
        return StartCoroutine(InvokeAfterDelay(callback, seconds));
    }

    private void SetShotAimTarget(Weapon weapon, Vector3 aimPoint)
    {
        if (AimTarget) AimTarget.position = aimPoint;
    }

    private void HandlePreparingShooting(bool isRight)
    {
        UpdateShootingAimOffset();
        Debug.Log("HandlePreparingShooting: " + isRight);
        CancelAimOutDelay();
        SetRigWeight(aimRig, 1f, AimBlendInDuration);
    }

    private void HandleShooting(bool isRight)
    {
        UpdateShootingAimOffset();
        Debug.Log("HandlePreparingShooting: " + isRight);

        CancelAimOutDelay();
        aimOutDelay = Delay(SmoothOutAim, AimOutDelaySeconds);
    }

    private void UpdateShootingAimOffset()
    {
        bool mirrored = !playerAnimationController.IsAttackMirrored;
        if (!ChestConstraint) return;

        float degrees = mirrored ? ShootingYawOffsetDegrees : -ShootingYawOffsetDegrees;
        if (Mathf.Approximately(degrees, targetChestAimYawOffset)) return;

        targetChestAimYawOffset = degrees;
        if (chestAimYawTween) chestAimYawTween.Cancel();
        Debug.Log("SetChestAimYawOffset: " + degrees);
        chestAimYawTween = gameObject.ToFloat(
            () => ChestConstraint.data.offset.y - baseChestAimYaw,
            SetChestAimYawOffset,
            degrees,
            AimBlendInDuration
        ).SetEase(Ease.EaseInOutSine);
    }

    private void SetChestAimYawOffset(float degrees)
    {
        if (!ChestConstraint) return;
        Vector3 offset = ChestConstraint.data.offset;
        offset.y = baseChestAimYaw + degrees;
        ChestConstraint.data.offset = offset;
    }

    private void SmoothOutAim()
    {
        aimOutDelay = null;
        SetRigWeight(aimRig, 0f, AimBlendOutDuration);
    }

    private void CancelAimOutDelay()
    {
        if (aimOutDelay == null) return;

        StopCoroutine(aimOutDelay);
        aimOutDelay = null;
    }

    private IEnumerator InvokeAfterDelay(Action callback, float seconds)
    {
        yield return new WaitForSeconds(seconds);
        callback();
    }

    private void SetRigWeight(Component target, float weight, float duration)
    {
        if (!TryGetWeightAccessors(target, out Func<float> getWeight, out Action<float> setWeight))
            return;

        if (activeTweens.TryGetValue(target, out Interpolate existing) && existing)
            existing.Cancel();

        activeTweens.Remove(target);

        if (Mathf.Approximately(getWeight(), weight)) return;

        if (duration <= 0f)
        {
            setWeight(weight);
            return;
        }

        activeTweens[target] = gameObject.ToFloat(getWeight, setWeight, weight, duration);
    }

    private static bool TryGetWeightAccessors(Component target, out Func<float> getWeight, out Action<float> setWeight)
    {
        if (target is Rig rig)
        {
            getWeight = () => rig.weight;
            setWeight = value => rig.weight = value;
            return true;
        }

        if (target is IRigConstraint constraint)
        {
            getWeight = () => constraint.weight;
            setWeight = value => constraint.weight = value;
            return true;
        }

        getWeight = null;
        setWeight = null;
        return false;
    }

    private void CancelAllTweens()
    {
        foreach (Interpolate tween in activeTweens.Values)
        {
            if (tween) tween.Cancel();
        }

        activeTweens.Clear();
    }
}
