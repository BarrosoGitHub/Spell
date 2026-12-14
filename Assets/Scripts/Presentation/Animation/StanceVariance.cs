using System;
using UnityEngine;

[DisallowMultipleComponent]
[DefaultExecutionOrder(50)]
[RequireComponent(typeof(Animator))]
public sealed class StanceVariance : MonoBehaviour
{
    private const string AttackLayerName = "Boxing Attacks";
    private const float DefaultArmBlendFraction = 0.15f;
    private const float MinBlendFraction = 0.05f;
    private const float MaxBlendFraction = 0.45f;
    private const float MinDirectionSquared = 0.000001f;
    private const float MinHorizontalAxis = 0.25f;

    [SerializeField] private AnimationEventReceiver animationEvents;
    [SerializeField, Range(0f, 1f)] private float weight = 1f;
    [SerializeField] private StanceVarianceData varianceData = new StanceVarianceData();

    private Animator animator;
    private int attackLayerIndex = -1;

    private Transform swingingHand;
    private bool isSwingingLeft;
    private int startFrame = -1;
    private int activeStateHash;
    private int appliedFrame = -1;

    private float swingArmAngle;
    private float swingArmRoll;

    private AngleVariationSampler armAngleSampler;

    private void Awake()
    {
        ResolveReferences();
    }

    private void OnEnable()
    {
        if (!animationEvents || !animator || attackLayerIndex < 0)
            ResolveReferences();
        if (!ValidateSetup()) return;

        animationEvents.ShootStarted += HandleShootStarted;
        animationEvents.ShootPreparing += HandleShootPreparing;
        animationEvents.AttackEnded += HandleAttackEnded;
    }

    private void OnDisable()
    {
        if (animationEvents)
        {
            animationEvents.ShootStarted -= HandleShootStarted;
            animationEvents.ShootPreparing -= HandleShootPreparing;
            animationEvents.AttackEnded -= HandleAttackEnded;
        }

        ResetStance();
        ResetVariationHistory();
    }

    private void LateUpdate()
    {
        if (!swingingHand || appliedFrame == Time.frameCount) return;

        EvaluateActiveStance();
    }

    private void Reset()
    {
        ResolveReferences();
    }

    private void OnValidate()
    {
        varianceData ??= new StanceVarianceData();
        varianceData.ClampSettings(
            DefaultArmBlendFraction,
            MinBlendFraction,
            MaxBlendFraction
        );

        ResolveReferences();
    }

    private void HandleShootStarted(Transform hand)
    {
        ResetStance();
        if (!animator || attackLayerIndex < 0 || !hand) return;

        bool isLeft = hand == varianceData.leftHand || (animationEvents && hand == animationEvents.LeftHand);
        bool isRight = hand == varianceData.rightHand || (animationEvents && hand == animationEvents.RightHand);
        if (!isLeft && !isRight) return;

        AnimatorStateInfo state = GetLayerState(animator, attackLayerIndex);
        activeStateHash = state.fullPathHash;
        swingingHand = hand;
        isSwingingLeft = isLeft;
        startFrame = Time.frameCount;

        swingArmAngle = armAngleSampler.SampleNext(
            isLeft,
            varianceData.minArmAngle,
            varianceData.maxArmAngle,
            varianceData.minArmAngleDelta
        );
        swingArmRoll = varianceData.maxArmRollAngle > 0f
            ? UnityEngine.Random.Range(-varianceData.maxArmRollAngle, varianceData.maxArmRollAngle)
            : 0f;
    }

    private void HandleShootPreparing(Transform hand)
    {
        if (!swingingHand || appliedFrame == Time.frameCount) return;

        EvaluateActiveStance();
    }

    private void HandleAttackEnded()
    {
        ResetStance();
    }

    private void EvaluateActiveStance()
    {
        if (!TryGetActiveProgress(out float normalizedTime))
        {
            ResetStance();
            return;
        }

        if (weight <= 0f)
        {
            appliedFrame = Time.frameCount;
            return;
        }

        ApplyArmVariance(normalizedTime);
        appliedFrame = Time.frameCount;
    }

    private void ApplyArmVariance(float normalizedTime)
    {
        Transform shoulder = isSwingingLeft ? varianceData.leftShoulder : varianceData.rightShoulder;
        Transform upperArm = isSwingingLeft ? varianceData.leftUpperArm : varianceData.rightUpperArm;
        Transform hand = isSwingingLeft ? varianceData.leftHand : varianceData.rightHand;
        if (!upperArm || !hand) return;

        float smoothed = EvaluateEnvelopeBlend(
            normalizedTime,
            varianceData.armBlendFraction,
            DefaultArmBlendFraction
        ) * weight;
        float angle = swingArmAngle * smoothed;
        float roll = swingArmRoll * smoothed;

        if (Mathf.Approximately(angle, 0f) && Mathf.Approximately(roll, 0f))
            return;

        Vector3 armVector = hand.position - upperArm.position;
        float armLengthSq = armVector.sqrMagnitude;
        if (armLengthSq < MinDirectionSquared) return;

        Vector3 armDirection = armVector / Mathf.Sqrt(armLengthSq);
        // Cross(armDirection, up) yields a left-pointing axis in Unity's left-handed space so positive angles raise the hook.
        Vector3 pitchAxis = Vector3.Cross(armDirection, Vector3.up);
        Quaternion pitchOffset = Quaternion.identity;

        float pitchAxisSq = pitchAxis.sqrMagnitude;
        if (pitchAxisSq >= MinDirectionSquared && !Mathf.Approximately(angle, 0f))
        {
            float axisLength = Mathf.Sqrt(pitchAxisSq);
            float effectiveAngle = angle * Mathf.Clamp01(axisLength / MinHorizontalAxis);
            pitchOffset = Quaternion.AngleAxis(effectiveAngle, pitchAxis / axisLength);
        }

        Vector3 rollAxis = pitchOffset * armDirection;
        Quaternion rollOffset = !Mathf.Approximately(roll, 0f)
            ? Quaternion.AngleAxis(roll, rollAxis)
            : Quaternion.identity;

        float shoulderShare = Mathf.Clamp(varianceData.shoulderPitchShare, 0f, 0.5f);
        Quaternion initialUpperArmRotation = upperArm.rotation;
        if (shoulder && shoulderShare > 0f)
        {
            Quaternion initialShoulderRotation = shoulder.rotation;
            Quaternion shoulderDelta = Quaternion.Slerp(Quaternion.identity, pitchOffset, shoulderShare);
            shoulder.rotation = shoulderDelta * initialShoulderRotation;
        }

        upperArm.rotation = rollOffset * pitchOffset * initialUpperArmRotation;
    }

    private bool TryGetActiveProgress(out float normalizedTime)
    {
        if (!animator || !animator.isActiveAndEnabled || !animationEvents || !animationEvents.isActiveAndEnabled ||
            attackLayerIndex < 0 || animator.GetLayerWeight(attackLayerIndex) <= 0f)
        {
            normalizedTime = 0f;
            return false;
        }

        AnimatorStateInfo state = GetLayerState(animator, attackLayerIndex);
        if (activeStateHash != 0 && state.fullPathHash != activeStateHash)
        {
            normalizedTime = 0f;
            return false;
        }

        normalizedTime = Mathf.Clamp01(state.normalizedTime);
        if (Time.frameCount > startFrame && normalizedTime >= 1f)
            return false;

        return true;
    }

    private void ResolveReferences()
    {
        if (!animationEvents)
            animationEvents = GetComponentInParent<AnimationEventReceiver>();

        animator = animationEvents ? animationEvents.GetComponent<Animator>() : GetComponentInParent<Animator>();
        attackLayerIndex = animator ? animator.GetLayerIndex(AttackLayerName) : -1;
        varianceData.ResolveHumanoidBones(animator);
    }

    private bool ValidateSetup()
    {
        if (!animator || !animationEvents || attackLayerIndex < 0 || !varianceData.IsValid())
        {
            Debug.LogError(
                "StanceVariance requires an Animator with 'Boxing Attacks' layer, AnimationEventReceiver, and mapped arm bones.",
                this
            );
            return false;
        }

        return true;
    }

    private void ResetStance()
    {
        swingingHand = null;
        isSwingingLeft = false;
        startFrame = -1;
        activeStateHash = 0;
        appliedFrame = -1;
        swingArmAngle = 0f;
        swingArmRoll = 0f;
    }

    private void ResetVariationHistory()
    {
        armAngleSampler.Reset();
    }

    private static AnimatorStateInfo GetLayerState(Animator targetAnimator, int layerIndex)
    {
        return targetAnimator.IsInTransition(layerIndex)
            ? targetAnimator.GetNextAnimatorStateInfo(layerIndex)
            : targetAnimator.GetCurrentAnimatorStateInfo(layerIndex);
    }

    private static float EvaluateEnvelopeBlend(float normalizedTime, float blendFraction, float fallbackBlendFraction)
    {
        float effectiveBlend = blendFraction > 0f
            ? Mathf.Max(MinBlendFraction, blendFraction)
            : Mathf.Max(MinBlendFraction, fallbackBlendFraction);
        float blend = Mathf.Clamp01(Mathf.Min(normalizedTime, 1f - normalizedTime) / effectiveBlend);
        return Mathf.SmoothStep(0f, 1f, blend);
    }

    private struct AngleVariationSampler
    {
        private const int CandidateSampleCount = 8;

        private float lastLeftAngle;
        private float lastRightAngle;
        private float lastOverallAngle;
        private bool hasLastLeft;
        private bool hasLastRight;
        private bool hasLastOverall;

        public float SampleNext(bool isLeft, float minAngle, float maxAngle, float minAngleDelta)
        {
            float min = Mathf.Min(minAngle, maxAngle);
            float max = Mathf.Max(minAngle, maxAngle);
            float range = max - min;
            if (range <= Mathf.Epsilon)
                return min;

            float minStep = Mathf.Min(minAngleDelta, range * 0.45f);
            bool hasLastHand = isLeft ? hasLastLeft : hasLastRight;
            float lastHandAngle = isLeft ? lastLeftAngle : lastRightAngle;

            float bestCandidate = UnityEngine.Random.Range(min, max);
            float bestScore = ScoreCandidate(bestCandidate, hasLastHand, lastHandAngle, minStep);

            for (int i = 1; i < CandidateSampleCount; i++)
            {
                float candidate = UnityEngine.Random.Range(min, max);
                float score = ScoreCandidate(candidate, hasLastHand, lastHandAngle, minStep);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestCandidate = candidate;
                }
            }

            if (isLeft)
            {
                lastLeftAngle = bestCandidate;
                hasLastLeft = true;
            }
            else
            {
                lastRightAngle = bestCandidate;
                hasLastRight = true;
            }

            lastOverallAngle = bestCandidate;
            hasLastOverall = true;
            return bestCandidate;
        }

        public void Reset()
        {
            lastLeftAngle = 0f;
            lastRightAngle = 0f;
            lastOverallAngle = 0f;
            hasLastLeft = false;
            hasLastRight = false;
            hasLastOverall = false;
        }

        private float ScoreCandidate(float candidate, bool hasLastHand, float lastHandAngle, float minStep)
        {
            if (!hasLastOverall)
            {
                float neutralSeparation = Mathf.Abs(candidate);
                float firstStep = minStep * 0.5f;
                return neutralSeparation >= firstStep
                    ? firstStep + neutralSeparation * 0.1f
                    : neutralSeparation;
            }

            float handSeparation = hasLastHand ? Mathf.Abs(candidate - lastHandAngle) : float.MaxValue;
            float overallSeparation = Mathf.Abs(candidate - lastOverallAngle);
            float minSeparation = Mathf.Min(handSeparation, overallSeparation);

            // Prefer samples that clear the minimum step from both the previous punch and the same hand.
            return minSeparation >= minStep
                ? minStep + minSeparation * 0.1f
                : minSeparation;
        }
    }
}

[Serializable]
public sealed class StanceVarianceData
{
    [Header("Arm Bones")]
    public Transform leftShoulder;
    public Transform leftUpperArm;
    public Transform leftHand;
    public Transform rightShoulder;
    public Transform rightUpperArm;
    public Transform rightHand;

    [Header("Arm Height & Arc Variation")]
    [Tooltip("Lowest pitch offset in degrees (negative lowers into body hooks).")]
    [Range(-60f, 0f)] public float minArmAngle = -40f;
    [Tooltip("Highest pitch offset in degrees (positive raises into high hooks).")]
    [Range(0f, 60f)] public float maxArmAngle = 42f;
    [Tooltip("Minimum degree difference from recent hooks so consecutive punches vary visibly.")]
    [Range(0f, 45f)] public float minArmAngleDelta = 24f;
    [Tooltip("Fraction of pitch shared with the shoulder/clavicle when mapped.")]
    [Range(0f, 0.5f)] public float shoulderPitchShare = 0.32f;
    [Tooltip("Subtle arm roll variation in degrees around the punch direction.")]
    [Range(0f, 30f)] public float maxArmRollAngle = 18f;
    [Tooltip("Normalized clip fraction used to blend into and out of the arm height offset.")]
    [Range(0.05f, 0.45f)] public float armBlendFraction = 0.15f;

    public bool HasArmBones()
    {
        return leftUpperArm && leftHand && rightUpperArm && rightHand;
    }

    public bool IsValid()
    {
        return HasArmBones();
    }

    public void ResolveHumanoidBones(Animator targetAnimator)
    {
        if (!targetAnimator || !targetAnimator.isHuman) return;

        if (!leftShoulder)
            leftShoulder = targetAnimator.GetBoneTransform(HumanBodyBones.LeftShoulder);
        if (!leftUpperArm)
            leftUpperArm = targetAnimator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        if (!leftHand)
            leftHand = targetAnimator.GetBoneTransform(HumanBodyBones.LeftHand);
        if (!rightShoulder)
            rightShoulder = targetAnimator.GetBoneTransform(HumanBodyBones.RightShoulder);
        if (!rightUpperArm)
            rightUpperArm = targetAnimator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        if (!rightHand)
            rightHand = targetAnimator.GetBoneTransform(HumanBodyBones.RightHand);
    }

    public void ClampSettings(
        float defaultArmBlend,
        float minBlend,
        float maxBlend
    )
    {
        if (minArmAngle > maxArmAngle)
            minArmAngle = maxArmAngle;

        minArmAngleDelta = Mathf.Max(0f, minArmAngleDelta);
        shoulderPitchShare = Mathf.Clamp(shoulderPitchShare, 0f, 0.5f);
        maxArmRollAngle = Mathf.Max(0f, maxArmRollAngle);
        armBlendFraction = armBlendFraction <= 0f
            ? defaultArmBlend
            : Mathf.Clamp(armBlendFraction, minBlend, maxBlend);
    }
}
