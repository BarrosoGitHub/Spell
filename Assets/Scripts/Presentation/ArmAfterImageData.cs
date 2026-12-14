using System;
using UnityEngine;

public enum ArmAfterImageEmissionMode
{
    AttackOnly = 0,
    Always = 1,
    MultishotOnly = 2
}

public enum ArmAfterImageScope
{
    ActivePunchArm = 0,
    BothArms = 1
}

[Serializable]
public sealed class ArmAfterImageData
{
    [Header("Amount (More / Less)")]
    [Tooltip("Master strength multiplier. 0 turns the after-image off; higher values increase visibility and glow.")]
    [Range(0f, 2f)] public float intensity = 1f;
    [Tooltip("How many arm after-images spawn per second while emitting.")]
    [Range(1f, 120f)] public float afterImagesPerSecond = 45f;
    [Tooltip("How long each after-image remains visible before fading out.")]
    [Range(0.02f, 1.5f)] public float lifetimeSeconds = 0.22f;
    [Tooltip("Maximum number of simultaneous pooled arm after-images.")]
    [Range(1, 64)] public int maxAfterImages = 18;
    [Tooltip("Minimum hand travel in metres required before spawning another after-image.")]
    [Range(0f, 0.25f)] public float minArmMoveDistance = 0.02f;
    [Tooltip("Scale spawn rate by PlayerAnimationController.AnimationSpeed so fast attacks keep the same trail density.")]
    public bool scaleSpawnRateWithAttackSpeed = true;

    [Header("Emission & Arms")]
    [Tooltip("Emit on every punch swing, continuously whenever arms move, or only when multishot activates.")]
    public ArmAfterImageEmissionMode emissionMode = ArmAfterImageEmissionMode.AttackOnly;
    [Tooltip("Render only the punching arm during attacks, or both arms.")]
    public ArmAfterImageScope armScope = ArmAfterImageScope.ActivePunchArm;

    [Header("Arm Mask Geometry")]
    [Tooltip("Capsule radius in metres around the arm bones.")]
    [Range(0.04f, 0.35f)] public float armRadius = 0.13f;
    [Tooltip("Soft fade width in metres around the arm boundary and shoulder seam.")]
    [Range(0.005f, 0.15f)] public float maskFeather = 0.045f;
    [Tooltip("Shifts the capsule start outward from the shoulder joint along the upper arm to avoid chest bleed.")]
    [Range(0f, 0.2f)] public float shoulderStartOffset = 0.055f;
    [Tooltip("Extends the hand capsule past the wrist bone to include fists and fingers.")]
    [Range(0.02f, 0.35f)] public float handExtension = 0.16f;
    [Tooltip("Excludes torso pixels closer to the spine centerline than the arm.")]
    [Range(0f, 1.5f)] public float torsoExclusion = 0.9f;

    [Header("Visual Look")]
    [ColorUsage(true, true)] public Color coreColor = new Color(0.22f, 0.65f, 1.35f, 1f);
    [ColorUsage(true, true)] public Color rimColor = new Color(0.8f, 1.45f, 2.3f, 1f);
    [Range(0.5f, 8f)] public float rimPower = 2.2f;
    [Range(0f, 4f)] public float rimStrength = 1.25f;
    [Range(0f, 1f)] public float opacity = 0.55f;
    [Range(0.25f, 4f)] public float fadePower = 1.5f;
    [Tooltip("Outward normal extrusion in metres to prevent Z-fighting on spawn frame.")]
    [Range(0f, 0.02f)] public float normalExpansion = 0.002f;

    [Header("Arm & Torso Bones (Optional Override)")]
    public Transform leftUpperArm;
    public Transform leftLowerArm;
    public Transform leftHand;
    public Transform leftFingerTip;
    public Transform rightUpperArm;
    public Transform rightLowerArm;
    public Transform rightHand;
    public Transform rightFingerTip;
    public Transform torsoBase;
    public Transform torsoTop;

    public bool HasLeftArm()
    {
        return leftUpperArm && leftLowerArm && leftHand;
    }

    public bool HasRightArm()
    {
        return rightUpperArm && rightLowerArm && rightHand;
    }

    public bool HasValidBones()
    {
        return HasLeftArm() || HasRightArm();
    }

    public void ResolveHumanoidBones(Animator targetAnimator)
    {
        if (!targetAnimator || !targetAnimator.isHuman) return;

        if (!leftUpperArm)
            leftUpperArm = targetAnimator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        if (!leftLowerArm)
            leftLowerArm = targetAnimator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
        if (!leftHand)
            leftHand = targetAnimator.GetBoneTransform(HumanBodyBones.LeftHand);
        if (!leftFingerTip)
            leftFingerTip = ResolveFingerTip(targetAnimator, HumanBodyBones.LeftMiddleDistal, HumanBodyBones.LeftMiddleProximal);

        if (!rightUpperArm)
            rightUpperArm = targetAnimator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        if (!rightLowerArm)
            rightLowerArm = targetAnimator.GetBoneTransform(HumanBodyBones.RightLowerArm);
        if (!rightHand)
            rightHand = targetAnimator.GetBoneTransform(HumanBodyBones.RightHand);
        if (!rightFingerTip)
            rightFingerTip = ResolveFingerTip(targetAnimator, HumanBodyBones.RightMiddleDistal, HumanBodyBones.RightMiddleProximal);

        if (!torsoBase)
            torsoBase = targetAnimator.GetBoneTransform(HumanBodyBones.Hips);
        if (!torsoTop)
            torsoTop = ResolveTorsoTop(targetAnimator);
    }

    public void ClampSettings()
    {
        intensity = Mathf.Clamp(intensity, 0f, 2f);
        afterImagesPerSecond = Mathf.Clamp(afterImagesPerSecond, 1f, 120f);
        lifetimeSeconds = Mathf.Clamp(lifetimeSeconds, 0.02f, 1.5f);
        maxAfterImages = Mathf.Clamp(maxAfterImages, 1, 64);
        minArmMoveDistance = Mathf.Clamp(minArmMoveDistance, 0f, 0.25f);
        armRadius = Mathf.Clamp(armRadius, 0.04f, 0.35f);
        maskFeather = Mathf.Clamp(maskFeather, 0.005f, armRadius);
        shoulderStartOffset = Mathf.Clamp(shoulderStartOffset, 0f, 0.2f);
        handExtension = Mathf.Clamp(handExtension, 0.02f, 0.35f);
        torsoExclusion = Mathf.Clamp(torsoExclusion, 0f, 1.5f);
        rimPower = Mathf.Clamp(rimPower, 0.5f, 8f);
        rimStrength = Mathf.Clamp(rimStrength, 0f, 4f);
        opacity = Mathf.Clamp01(opacity);
        fadePower = Mathf.Clamp(fadePower, 0.25f, 4f);
        normalExpansion = Mathf.Clamp(normalExpansion, 0f, 0.02f);
    }

    private static Transform ResolveFingerTip(
        Animator targetAnimator,
        HumanBodyBones distalBone,
        HumanBodyBones proximalBone
    )
    {
        Transform tip = targetAnimator.GetBoneTransform(distalBone);
        return tip ? tip : targetAnimator.GetBoneTransform(proximalBone);
    }

    private static Transform ResolveTorsoTop(Animator targetAnimator)
    {
        Transform top = targetAnimator.GetBoneTransform(HumanBodyBones.Head);
        if (top) return top;

        top = targetAnimator.GetBoneTransform(HumanBodyBones.Neck);
        if (top) return top;

        top = targetAnimator.GetBoneTransform(HumanBodyBones.UpperChest);
        return top ? top : targetAnimator.GetBoneTransform(HumanBodyBones.Chest);
    }
}
