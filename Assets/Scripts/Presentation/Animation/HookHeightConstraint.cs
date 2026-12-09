using System;
using Unity.Burst;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Animations.Rigging;

[DisallowMultipleComponent]
[DefaultExecutionOrder(-50)]
public sealed class HookHeightConstraint : RigConstraint<HookHeightJob, HookHeightData, HookHeightJobBinder>
{
    private const string AttackLayerName = "Boxing Attacks";
    private const float DefaultBlendFraction = 0.15f;
    private const float MinBlendFraction = 0.05f;

    [SerializeField] private AnimationEventReceiver animationEvents;

    private Animator animator;
    private int attackLayerIndex = -1;
    private Transform swingingHand;
    private bool isSwingingLeft;
    private int startFrame = -1;
    private int activeStateHash;
    private float swingAngle;
    private float swingRoll;
    private HookAngleSampler angleSampler;

    private void Awake()
    {
        ResolveReferences();
    }

    private void Update()
    {
        if (!swingingHand) return;

        if (!HookAttackHelper.TryGetActiveProgress(
            animator,
            animationEvents,
            attackLayerIndex,
            activeStateHash,
            startFrame,
            out float normalizedTime
        ))
        {
            ResetHeight();
            return;
        }

        ApplyEnvelopeAngles(normalizedTime);
    }

    private void OnEnable()
    {
        if (!animationEvents || !animator || attackLayerIndex < 0)
            ResolveReferences();
        if (!ValidateSetup()) return;

        animationEvents.ShootStarted += StartHook;
        animationEvents.AttackEnded += ResetHeight;
    }

    private void OnDisable()
    {
        if (animationEvents)
        {
            animationEvents.ShootStarted -= StartHook;
            animationEvents.AttackEnded -= ResetHeight;
        }

        ResetHeight();
        ResetVariationHistory();
    }

    protected override void OnValidate()
    {
        base.OnValidate();

        if (data.minAngle > data.maxAngle)
            data.minAngle = data.maxAngle;

        data.minAngleDelta = Mathf.Max(0f, data.minAngleDelta);
        data.shoulderPitchShare = Mathf.Clamp(data.shoulderPitchShare, 0f, 0.5f);
        data.maxRollAngle = Mathf.Max(0f, data.maxRollAngle);
        if (data.blendFraction <= 0f)
            data.blendFraction = DefaultBlendFraction;
        else
            data.blendFraction = Mathf.Clamp(data.blendFraction, MinBlendFraction, 0.45f);

        ResolveShoulderBones(GetComponentInParent<Animator>());
    }

    private void ResolveReferences()
    {
        if (!animationEvents)
            animationEvents = GetComponentInParent<AnimationEventReceiver>();

        animator = animationEvents ? animationEvents.GetComponent<Animator>() : GetComponentInParent<Animator>();
        attackLayerIndex = animator ? animator.GetLayerIndex(AttackLayerName) : -1;
        ResolveHumanoidBones(animator);
    }

    private bool ValidateSetup()
    {
        if (!animator || !animationEvents || attackLayerIndex < 0 || !data.IsValid())
        {
            Debug.LogError(
                "HookHeightConstraint requires Animator with 'Boxing Attacks' layer, AnimationEventReceiver, and mapped arm/hand bones.",
                this
            );
            return false;
        }

        return true;
    }

    private void ResolveShoulderBones(Animator targetAnimator)
    {
        if (!targetAnimator || !targetAnimator.isHuman) return;

        if (!data.leftShoulder)
            data.leftShoulder = targetAnimator.GetBoneTransform(HumanBodyBones.LeftShoulder);
        if (!data.rightShoulder)
            data.rightShoulder = targetAnimator.GetBoneTransform(HumanBodyBones.RightShoulder);
    }

    private void ResolveHumanoidBones(Animator targetAnimator)
    {
        ResolveShoulderBones(targetAnimator);
        if (!targetAnimator || !targetAnimator.isHuman) return;

        if (!data.leftUpperArm)
            data.leftUpperArm = targetAnimator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        if (!data.leftHand)
            data.leftHand = targetAnimator.GetBoneTransform(HumanBodyBones.LeftHand);
        if (!data.rightUpperArm)
            data.rightUpperArm = targetAnimator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        if (!data.rightHand)
            data.rightHand = targetAnimator.GetBoneTransform(HumanBodyBones.RightHand);
    }

    private void StartHook(Transform hand)
    {
        ResetHeight();
        if (!animator || attackLayerIndex < 0 || !hand)
            return;

        bool isLeft = hand == data.leftHand || (animationEvents && hand == animationEvents.LeftHand);
        bool isRight = hand == data.rightHand || (animationEvents && hand == animationEvents.RightHand);
        if (!isLeft && !isRight)
            return;

        AnimatorStateInfo state = HookAttackHelper.GetLayerState(animator, attackLayerIndex);

        activeStateHash = state.fullPathHash;
        swingingHand = hand;
        isSwingingLeft = isLeft;
        startFrame = Time.frameCount;
        swingAngle = angleSampler.SampleNext(isLeft, data.minAngle, data.maxAngle, data.minAngleDelta);
        swingRoll = data.maxRollAngle > 0f
            ? UnityEngine.Random.Range(-data.maxRollAngle, data.maxRollAngle)
            : 0f;

        float initialProgress = state.normalizedTime >= 1f ? 0f : Mathf.Max(0f, state.normalizedTime);
        ApplyEnvelopeAngles(initialProgress);
    }

    private void ApplyEnvelopeAngles(float normalizedTime)
    {
        float smoothed = HookAttackHelper.EvaluateEnvelopeBlend(normalizedTime, data.blendFraction, DefaultBlendFraction);
        float angle = swingAngle * smoothed;
        float roll = swingRoll * smoothed;

        data.leftAngle = isSwingingLeft ? angle : 0f;
        data.rightAngle = isSwingingLeft ? 0f : angle;
        data.leftRoll = isSwingingLeft ? roll : 0f;
        data.rightRoll = isSwingingLeft ? 0f : roll;
    }

    private void ResetHeight()
    {
        swingingHand = null;
        isSwingingLeft = false;
        startFrame = -1;
        activeStateHash = 0;
        swingAngle = 0f;
        swingRoll = 0f;
        data.leftAngle = 0f;
        data.rightAngle = 0f;
        data.leftRoll = 0f;
        data.rightRoll = 0f;
    }

    private void ResetVariationHistory()
    {
        angleSampler.Reset();
    }
}

[Serializable]
public struct HookHeightData : IAnimationJobData
{
    [Header("Bones")]
    [SerializeField] internal Transform leftShoulder;
    [SerializeField] internal Transform leftUpperArm;
    [SerializeField] internal Transform leftHand;
    [SerializeField] internal Transform rightShoulder;
    [SerializeField] internal Transform rightUpperArm;
    [SerializeField] internal Transform rightHand;

    [Header("Height & Arc Variation")]
    [Tooltip("Lowest pitch offset in degrees (negative lowers into body hooks).")]
    [SerializeField, Range(-60f, 0f)] internal float minAngle;
    [Tooltip("Highest pitch offset in degrees (positive raises into high hooks).")]
    [SerializeField, Range(0f, 60f)] internal float maxAngle;
    [Tooltip("Minimum degree difference from recent hooks so consecutive punches vary visibly.")]
    [SerializeField, Range(0f, 45f)] internal float minAngleDelta;
    [Tooltip("Fraction of pitch shared with the shoulder/clavicle when mapped.")]
    [SerializeField, Range(0f, 0.5f)] internal float shoulderPitchShare;
    [Tooltip("Subtle arm roll variation in degrees around the punch direction.")]
    [SerializeField, Range(0f, 30f)] internal float maxRollAngle;
    [Tooltip("Normalized clip fraction used to blend into and out of the height offset.")]
    [SerializeField, Range(0.05f, 0.45f)] internal float blendFraction;

    [Header("Runtime Output")]
    [SerializeField] internal float leftAngle;
    [SerializeField] internal float rightAngle;
    [SerializeField] internal float leftRoll;
    [SerializeField] internal float rightRoll;

    public bool IsValid()
    {
        return leftUpperArm && leftHand && rightUpperArm && rightHand;
    }

    public void SetDefaultValues()
    {
        leftShoulder = null;
        leftUpperArm = null;
        leftHand = null;
        rightShoulder = null;
        rightUpperArm = null;
        rightHand = null;
        minAngle = -40f;
        maxAngle = 42f;
        minAngleDelta = 24f;
        shoulderPitchShare = 0.32f;
        maxRollAngle = 18f;
        blendFraction = 0.15f;
        leftAngle = 0f;
        rightAngle = 0f;
        leftRoll = 0f;
        rightRoll = 0f;
    }
}

[BurstCompile]
public struct HookHeightJob : IWeightedAnimationJob
{
    internal const int ParameterCount = 5;
    internal const int LeftAngleIndex = 0;
    internal const int RightAngleIndex = 1;
    internal const int LeftRollIndex = 2;
    internal const int RightRollIndex = 3;
    internal const int ShoulderShareIndex = 4;

    private const float MinDirectionSquared = 0.000001f;
    private const float MinHorizontalAxis = 0.25f;

    public ReadWriteTransformHandle leftShoulder;
    public ReadWriteTransformHandle leftUpperArm;
    public ReadOnlyTransformHandle leftHand;
    public ReadWriteTransformHandle rightShoulder;
    public ReadWriteTransformHandle rightUpperArm;
    public ReadOnlyTransformHandle rightHand;
    [ReadOnly] public NativeArray<float> parameters;
    public FloatProperty jobWeight { get; set; }

    public void ProcessRootMotion(AnimationStream stream)
    {
    }

    public void ProcessAnimation(AnimationStream stream)
    {
        float weight = jobWeight.Get(stream);
        if (!parameters.IsCreated || parameters.Length < ParameterCount || weight <= 0f)
        {
            PassThroughArm(stream, leftShoulder, leftUpperArm);
            PassThroughArm(stream, rightShoulder, rightUpperArm);
            return;
        }

        float shoulderShare = Mathf.Clamp(parameters[ShoulderShareIndex], 0f, 0.5f);
        ApplyHeight(
            stream,
            leftShoulder,
            leftUpperArm,
            leftHand,
            parameters[LeftAngleIndex] * weight,
            parameters[LeftRollIndex] * weight,
            shoulderShare
        );
        ApplyHeight(
            stream,
            rightShoulder,
            rightUpperArm,
            rightHand,
            parameters[RightAngleIndex] * weight,
            parameters[RightRollIndex] * weight,
            shoulderShare
        );
    }

    private static void PassThroughArm(
        AnimationStream stream,
        ReadWriteTransformHandle shoulder,
        ReadWriteTransformHandle upperArm
    )
    {
        if (shoulder.IsValid(stream)) AnimationRuntimeUtils.PassThrough(stream, shoulder);
        if (upperArm.IsValid(stream)) AnimationRuntimeUtils.PassThrough(stream, upperArm);
    }

    private static void ApplyHeight(
        AnimationStream stream,
        ReadWriteTransformHandle shoulder,
        ReadWriteTransformHandle upperArm,
        ReadOnlyTransformHandle hand,
        float angle,
        float roll,
        float shoulderShare
    )
    {
        bool hasShoulder = shoulder.IsValid(stream);
        bool hasUpperArm = upperArm.IsValid(stream);
        if (!hasUpperArm || !hand.IsValid(stream))
        {
            PassThroughArm(stream, shoulder, upperArm);
            return;
        }

        if (Mathf.Approximately(angle, 0f) && Mathf.Approximately(roll, 0f))
        {
            PassThroughArm(stream, shoulder, upperArm);
            return;
        }

        Vector3 armVector = hand.GetPosition(stream) - upperArm.GetPosition(stream);
        float armLengthSq = armVector.sqrMagnitude;
        if (armLengthSq < MinDirectionSquared)
        {
            PassThroughArm(stream, shoulder, upperArm);
            return;
        }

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

        Quaternion initialUpperArmRotation = upperArm.GetRotation(stream);
        if (hasShoulder && shoulderShare > 0f)
        {
            Quaternion initialShoulderRotation = shoulder.GetRotation(stream);
            Quaternion shoulderDelta = Quaternion.Slerp(Quaternion.identity, pitchOffset, shoulderShare);
            shoulder.SetRotation(stream, shoulderDelta * initialShoulderRotation);
            upperArm.SetRotation(stream, rollOffset * pitchOffset * initialUpperArmRotation);
            return;
        }

        if (hasShoulder) AnimationRuntimeUtils.PassThrough(stream, shoulder);
        upperArm.SetRotation(stream, rollOffset * pitchOffset * initialUpperArmRotation);
    }
}

public sealed class HookHeightJobBinder : AnimationJobBinder<HookHeightJob, HookHeightData>
{
    public override HookHeightJob Create(Animator animator, ref HookHeightData data, Component component)
    {
        Transform leftShoulder = data.leftShoulder;
        Transform rightShoulder = data.rightShoulder;
        Transform leftUpperArm = data.leftUpperArm;
        Transform leftHand = data.leftHand;
        Transform rightUpperArm = data.rightUpperArm;
        Transform rightHand = data.rightHand;

        if (animator && animator.isHuman)
        {
            if (!leftShoulder) leftShoulder = animator.GetBoneTransform(HumanBodyBones.LeftShoulder);
            if (!rightShoulder) rightShoulder = animator.GetBoneTransform(HumanBodyBones.RightShoulder);
            if (!leftUpperArm) leftUpperArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            if (!leftHand) leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            if (!rightUpperArm) rightUpperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            if (!rightHand) rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        }

        NativeArray<float> parameters = new NativeArray<float>(HookHeightJob.ParameterCount, Allocator.Persistent);
        WriteParameters(parameters, ref data);

        return new HookHeightJob
        {
            leftShoulder = leftShoulder ? ReadWriteTransformHandle.Bind(animator, leftShoulder) : default,
            leftUpperArm = leftUpperArm ? ReadWriteTransformHandle.Bind(animator, leftUpperArm) : default,
            leftHand = leftHand ? ReadOnlyTransformHandle.Bind(animator, leftHand) : default,
            rightShoulder = rightShoulder ? ReadWriteTransformHandle.Bind(animator, rightShoulder) : default,
            rightUpperArm = rightUpperArm ? ReadWriteTransformHandle.Bind(animator, rightUpperArm) : default,
            rightHand = rightHand ? ReadOnlyTransformHandle.Bind(animator, rightHand) : default,
            parameters = parameters
        };
    }

    public override void Update(HookHeightJob job, ref HookHeightData data)
    {
        if (!job.parameters.IsCreated || job.parameters.Length < HookHeightJob.ParameterCount)
            return;

        WriteParameters(job.parameters, ref data);
    }

    public override void Destroy(HookHeightJob job)
    {
        if (job.parameters.IsCreated)
            job.parameters.Dispose();
    }

    private static void WriteParameters(NativeArray<float> parameters, ref HookHeightData data)
    {
        parameters[HookHeightJob.LeftAngleIndex] = data.leftAngle;
        parameters[HookHeightJob.RightAngleIndex] = data.rightAngle;
        parameters[HookHeightJob.LeftRollIndex] = data.leftRoll;
        parameters[HookHeightJob.RightRollIndex] = data.rightRoll;
        parameters[HookHeightJob.ShoulderShareIndex] = Mathf.Clamp(data.shoulderPitchShare, 0f, 0.5f);
    }
}
