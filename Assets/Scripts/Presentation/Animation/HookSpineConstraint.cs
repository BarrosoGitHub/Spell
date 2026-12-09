using System;
using Unity.Burst;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Animations.Rigging;

[DisallowMultipleComponent]
[DefaultExecutionOrder(-50)]
public sealed class HookSpineConstraint : RigConstraint<HookSpineJob, HookSpineData, HookSpineJobBinder>
{
    private const string AttackLayerName = "Boxing Attacks";
    private const float DefaultBlendFraction = 0.18f;
    private const float MinBlendFraction = 0.05f;

    [SerializeField] private AnimationEventReceiver animationEvents;

    private Animator animator;
    private Transform leftHand;
    private Transform rightHand;
    private int attackLayerIndex = -1;
    private Transform swingingHand;
    private int startFrame = -1;
    private int activeStateHash;
    private float swingLean;
    private float swingSideLean;
    private float swingRotation;
    private HookAngleSampler leanSampler;
    private HookAngleSampler sideLeanSampler;
    private HookAngleSampler rotationSampler;

    private void Awake()
    {
        ResolveReferences();
    }

    private void Update()
    {
        if (animator)
            data.referenceRotation = animator.transform.rotation;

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
            ResetSpine();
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
        animationEvents.AttackEnded += ResetSpine;
    }

    private void OnDisable()
    {
        if (animationEvents)
        {
            animationEvents.ShootStarted -= StartHook;
            animationEvents.AttackEnded -= ResetSpine;
        }

        ResetSpine();
        ResetVariationHistory();
    }

    protected override void OnValidate()
    {
        base.OnValidate();

        if (data.minLeanAngle > data.maxLeanAngle)
            data.minLeanAngle = data.maxLeanAngle;

        if (data.minRotationAngle > data.maxRotationAngle)
            data.minRotationAngle = data.maxRotationAngle;

        data.minLeanDelta = Mathf.Max(0f, data.minLeanDelta);
        data.maxSideLeanAngle = Mathf.Max(0f, data.maxSideLeanAngle);
        data.minRotationDelta = Mathf.Max(0f, data.minRotationDelta);
        data.spineShare = Mathf.Max(0f, data.spineShare);
        data.chestShare = Mathf.Max(0f, data.chestShare);
        data.upperChestShare = Mathf.Max(0f, data.upperChestShare);
        data.headStabilization = Mathf.Clamp01(data.headStabilization);

        if (data.blendFraction <= 0f)
            data.blendFraction = DefaultBlendFraction;
        else
            data.blendFraction = Mathf.Clamp(data.blendFraction, MinBlendFraction, 0.45f);

        ResolveHumanoidBones(GetComponentInParent<Animator>());
    }

    private void ResolveReferences()
    {
        if (!animationEvents)
            animationEvents = GetComponentInParent<AnimationEventReceiver>();

        animator = animationEvents ? animationEvents.GetComponent<Animator>() : GetComponentInParent<Animator>();
        attackLayerIndex = animator ? animator.GetLayerIndex(AttackLayerName) : -1;
        if (animator)
            data.referenceRotation = animator.transform.rotation;

        ResolveHumanoidBones(animator);
    }

    private bool ValidateSetup()
    {
        if (!animator || !animationEvents || attackLayerIndex < 0 || !data.IsValid())
        {
            Debug.LogError(
                "HookSpineConstraint requires Animator with 'Boxing Attacks' layer, AnimationEventReceiver, and mapped spine bones.",
                this
            );
            return false;
        }

        return true;
    }

    private void ResolveHumanoidBones(Animator targetAnimator)
    {
        if (!targetAnimator || !targetAnimator.isHuman) return;

        if (!data.spine)
            data.spine = targetAnimator.GetBoneTransform(HumanBodyBones.Spine);
        if (!data.chest)
            data.chest = targetAnimator.GetBoneTransform(HumanBodyBones.Chest);
        if (!data.upperChest)
            data.upperChest = targetAnimator.GetBoneTransform(HumanBodyBones.UpperChest);
        if (!data.head)
            data.head = targetAnimator.GetBoneTransform(HumanBodyBones.Head);
        if (!leftHand)
            leftHand = targetAnimator.GetBoneTransform(HumanBodyBones.LeftHand);
        if (!rightHand)
            rightHand = targetAnimator.GetBoneTransform(HumanBodyBones.RightHand);
    }

    private void StartHook(Transform hand)
    {
        ResetSpine();
        if (!animator || attackLayerIndex < 0 || !hand)
            return;

        bool isLeft = hand == leftHand || (animationEvents && hand == animationEvents.LeftHand);
        bool isRight = hand == rightHand || (animationEvents && hand == animationEvents.RightHand);
        if (!isLeft && !isRight)
            return;

        data.referenceRotation = animator.transform.rotation;
        AnimatorStateInfo state = HookAttackHelper.GetLayerState(animator, attackLayerIndex);

        activeStateHash = state.fullPathHash;
        swingingHand = hand;
        startFrame = Time.frameCount;

        swingLean = leanSampler.SampleNext(isLeft, data.minLeanAngle, data.maxLeanAngle, data.minLeanDelta);
        swingSideLean = data.maxSideLeanAngle > 0f
            ? sideLeanSampler.SampleNext(isLeft, -data.maxSideLeanAngle, data.maxSideLeanAngle, data.maxSideLeanAngle * 0.5f)
            : 0f;

        float followThroughSign = isLeft ? 1f : -1f;
        swingRotation = followThroughSign * rotationSampler.SampleNext(
            isLeft,
            data.minRotationAngle,
            data.maxRotationAngle,
            data.minRotationDelta
        );

        float initialProgress = state.normalizedTime >= 1f ? 0f : Mathf.Max(0f, state.normalizedTime);
        ApplyEnvelopeAngles(initialProgress);
    }

    private void ApplyEnvelopeAngles(float normalizedTime)
    {
        float smoothed = HookAttackHelper.EvaluateEnvelopeBlend(normalizedTime, data.blendFraction, DefaultBlendFraction);
        data.leanAngle = swingLean * smoothed;
        data.sideLeanAngle = swingSideLean * smoothed;
        data.rotationAngle = swingRotation * smoothed;
    }

    private void ResetSpine()
    {
        swingingHand = null;
        startFrame = -1;
        activeStateHash = 0;
        swingLean = 0f;
        swingSideLean = 0f;
        swingRotation = 0f;
        data.leanAngle = 0f;
        data.sideLeanAngle = 0f;
        data.rotationAngle = 0f;
    }

    private void ResetVariationHistory()
    {
        leanSampler.Reset();
        sideLeanSampler.Reset();
        rotationSampler.Reset();
    }
}

[Serializable]
public struct HookSpineData : IAnimationJobData
{
    [Header("Bones")]
    [SerializeField] internal Transform spine;
    [SerializeField] internal Transform chest;
    [SerializeField] internal Transform upperChest;
    [SerializeField] internal Transform head;

    [Header("Spine Lean & Rotation Variation")]
    [Tooltip("Minimum forward/back lean in degrees (negative leans slightly back, positive leans forward into the punch).")]
    [SerializeField, Range(-40f, 0f)] internal float minLeanAngle;
    [Tooltip("Maximum forward lean in degrees into the punch.")]
    [SerializeField, Range(0f, 45f)] internal float maxLeanAngle;
    [Tooltip("Minimum lean degree difference between consecutive hooks.")]
    [SerializeField, Range(0f, 30f)] internal float minLeanDelta;
    [Tooltip("Maximum lateral slip/tilt lean in degrees.")]
    [SerializeField, Range(0f, 25f)] internal float maxSideLeanAngle;
    [Tooltip("Minimum torso twist offset relative to the punch follow-through direction (negative keeps hooks compact).")]
    [SerializeField, Range(-45f, 15f)] internal float minRotationAngle;
    [Tooltip("Maximum extra torso twist in degrees along the punch follow-through direction.")]
    [SerializeField, Range(0f, 60f)] internal float maxRotationAngle;
    [Tooltip("Minimum rotation degree difference between consecutive hooks.")]
    [SerializeField, Range(0f, 45f)] internal float minRotationDelta;
    [Tooltip("Normalized clip fraction used to blend into and out of the spine offset.")]
    [SerializeField, Range(0.05f, 0.45f)] internal float blendFraction;

    [Header("Distribution")]
    [SerializeField, Range(0f, 1f)] internal float spineShare;
    [SerializeField, Range(0f, 1f)] internal float chestShare;
    [SerializeField, Range(0f, 1f)] internal float upperChestShare;
    [Tooltip("Keeps a fraction of head gaze stabilized toward the aim direction during torso lean and twist.")]
    [SerializeField, Range(0f, 1f)] internal float headStabilization;

    [Header("Runtime Output")]
    [SerializeField] internal float leanAngle;
    [SerializeField] internal float sideLeanAngle;
    [SerializeField] internal float rotationAngle;

    [NonSerialized] internal Quaternion referenceRotation;

    public bool IsValid()
    {
        return spine || chest || upperChest;
    }

    public void SetDefaultValues()
    {
        spine = null;
        chest = null;
        upperChest = null;
        head = null;
        minLeanAngle = -14f;
        maxLeanAngle = 24f;
        minLeanDelta = 12f;
        maxSideLeanAngle = 10f;
        minRotationAngle = -16f;
        maxRotationAngle = 30f;
        minRotationDelta = 16f;
        blendFraction = 0.18f;
        spineShare = 0.25f;
        chestShare = 0.35f;
        upperChestShare = 0.40f;
        headStabilization = 0.35f;
        leanAngle = 0f;
        sideLeanAngle = 0f;
        rotationAngle = 0f;
        referenceRotation = Quaternion.identity;
    }
}

[BurstCompile]
public struct HookSpineJob : IWeightedAnimationJob
{
    internal const int ParameterCount = 11;
    internal const int LeanAngleIndex = 0;
    internal const int SideLeanAngleIndex = 1;
    internal const int RotationAngleIndex = 2;
    internal const int SpineShareIndex = 3;
    internal const int ChestShareIndex = 4;
    internal const int UpperChestShareIndex = 5;
    internal const int HeadStabilizationIndex = 6;
    internal const int RootRotXIndex = 7;
    internal const int RootRotYIndex = 8;
    internal const int RootRotZIndex = 9;
    internal const int RootRotWIndex = 10;

    private const float MinShareEpsilon = 0.0001f;
    private const float MinQuaternionSq = 0.000001f;

    public ReadWriteTransformHandle spine;
    public ReadWriteTransformHandle chest;
    public ReadWriteTransformHandle upperChest;
    public ReadWriteTransformHandle head;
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
            PassThroughAll(stream);
            return;
        }

        float lean = parameters[LeanAngleIndex] * weight;
        float sideLean = parameters[SideLeanAngleIndex] * weight;
        float rotation = parameters[RotationAngleIndex] * weight;
        if (Mathf.Approximately(lean, 0f) && Mathf.Approximately(sideLean, 0f) && Mathf.Approximately(rotation, 0f))
        {
            PassThroughAll(stream);
            return;
        }

        bool hasSpine = spine.IsValid(stream);
        bool hasChest = chest.IsValid(stream);
        bool hasUpperChest = upperChest.IsValid(stream);
        bool hasHead = head.IsValid(stream);
        if (!hasSpine && !hasChest && !hasUpperChest)
        {
            if (hasHead) AnimationRuntimeUtils.PassThrough(stream, head);
            return;
        }

        float spineShare = hasSpine ? Mathf.Max(0f, parameters[SpineShareIndex]) : 0f;
        float chestShare = hasChest ? Mathf.Max(0f, parameters[ChestShareIndex]) : 0f;
        float upperChestShare = hasUpperChest ? Mathf.Max(0f, parameters[UpperChestShareIndex]) : 0f;
        float totalShare = spineShare + chestShare + upperChestShare;

        if (totalShare <= MinShareEpsilon)
        {
            spineShare = hasSpine ? 1f : 0f;
            chestShare = hasChest ? 1f : 0f;
            upperChestShare = hasUpperChest ? 1f : 0f;
            totalShare = spineShare + chestShare + upperChestShare;
        }

        Quaternion rootRotation = NormalizeOrIdentity(
            parameters[RootRotXIndex],
            parameters[RootRotYIndex],
            parameters[RootRotZIndex],
            parameters[RootRotWIndex]
        );
        Vector3 rootRight = rootRotation * Vector3.right;
        Vector3 rootUp = rootRotation * Vector3.up;
        Vector3 rootForward = rootRotation * Vector3.forward;

        // Read all initial stream rotations before writing so parent edits do not compound onto child base poses.
        Quaternion initialSpine = hasSpine ? spine.GetRotation(stream) : Quaternion.identity;
        Quaternion initialChest = hasChest ? chest.GetRotation(stream) : Quaternion.identity;
        Quaternion initialUpperChest = hasUpperChest ? upperChest.GetRotation(stream) : Quaternion.identity;
        Quaternion initialHead = hasHead ? head.GetRotation(stream) : Quaternion.identity;

        float cumulative = 0f;
        if (hasSpine)
        {
            cumulative += spineShare / totalShare;
            Quaternion delta = BuildSpineDelta(
                lean * cumulative,
                sideLean * cumulative,
                rotation * cumulative,
                rootRight,
                rootForward,
                rootUp
            );
            spine.SetRotation(stream, delta * initialSpine);
        }

        if (hasChest)
        {
            cumulative += chestShare / totalShare;
            Quaternion delta = BuildSpineDelta(
                lean * cumulative,
                sideLean * cumulative,
                rotation * cumulative,
                rootRight,
                rootForward,
                rootUp
            );
            chest.SetRotation(stream, delta * initialChest);
        }

        if (hasUpperChest)
        {
            cumulative += upperChestShare / totalShare;
            Quaternion delta = BuildSpineDelta(
                lean * cumulative,
                sideLean * cumulative,
                rotation * cumulative,
                rootRight,
                rootForward,
                rootUp
            );
            upperChest.SetRotation(stream, delta * initialUpperChest);
        }

        if (!hasHead)
            return;

        float stabilization = Mathf.Clamp01(parameters[HeadStabilizationIndex]);
        if (stabilization <= MinShareEpsilon)
        {
            AnimationRuntimeUtils.PassThrough(stream, head);
            return;
        }

        float headFollow = 1f - stabilization;
        Quaternion headDelta = BuildSpineDelta(
            lean * headFollow,
            sideLean * headFollow,
            rotation * headFollow,
            rootRight,
            rootForward,
            rootUp
        );
        head.SetRotation(stream, headDelta * initialHead);
    }

    private void PassThroughAll(AnimationStream stream)
    {
        if (spine.IsValid(stream)) AnimationRuntimeUtils.PassThrough(stream, spine);
        if (chest.IsValid(stream)) AnimationRuntimeUtils.PassThrough(stream, chest);
        if (upperChest.IsValid(stream)) AnimationRuntimeUtils.PassThrough(stream, upperChest);
        if (head.IsValid(stream)) AnimationRuntimeUtils.PassThrough(stream, head);
    }

    private static Quaternion BuildSpineDelta(
        float lean,
        float sideLean,
        float rotation,
        Vector3 rootRight,
        Vector3 rootForward,
        Vector3 rootUp
    )
    {
        Quaternion yawRot = !Mathf.Approximately(rotation, 0f)
            ? Quaternion.AngleAxis(rotation, rootUp)
            : Quaternion.identity;
        Quaternion leanRot = !Mathf.Approximately(lean, 0f)
            ? Quaternion.AngleAxis(lean, rootRight)
            : Quaternion.identity;
        Quaternion sideRot = !Mathf.Approximately(sideLean, 0f)
            ? Quaternion.AngleAxis(sideLean, rootForward)
            : Quaternion.identity;

        return sideRot * leanRot * yawRot;
    }

    private static Quaternion NormalizeOrIdentity(float x, float y, float z, float w)
    {
        float sq = x * x + y * y + z * z + w * w;
        if (sq < MinQuaternionSq)
            return Quaternion.identity;

        float invLen = 1f / Mathf.Sqrt(sq);
        return new Quaternion(x * invLen, y * invLen, z * invLen, w * invLen);
    }
}

public sealed class HookSpineJobBinder : AnimationJobBinder<HookSpineJob, HookSpineData>
{
    public override HookSpineJob Create(Animator animator, ref HookSpineData data, Component component)
    {
        Transform spine = data.spine;
        Transform chest = data.chest;
        Transform upperChest = data.upperChest;
        Transform head = data.head;

        if (animator && animator.isHuman)
        {
            if (!spine) spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            if (!chest) chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            if (!upperChest) upperChest = animator.GetBoneTransform(HumanBodyBones.UpperChest);
            if (!head) head = animator.GetBoneTransform(HumanBodyBones.Head);
        }

        if (animator && IsZeroQuaternion(data.referenceRotation))
            data.referenceRotation = animator.transform.rotation;

        NativeArray<float> parameters = new NativeArray<float>(HookSpineJob.ParameterCount, Allocator.Persistent);
        WriteParameters(parameters, ref data);

        return new HookSpineJob
        {
            spine = spine ? ReadWriteTransformHandle.Bind(animator, spine) : default,
            chest = chest ? ReadWriteTransformHandle.Bind(animator, chest) : default,
            upperChest = upperChest ? ReadWriteTransformHandle.Bind(animator, upperChest) : default,
            head = head ? ReadWriteTransformHandle.Bind(animator, head) : default,
            parameters = parameters
        };
    }

    public override void Update(HookSpineJob job, ref HookSpineData data)
    {
        if (!job.parameters.IsCreated || job.parameters.Length < HookSpineJob.ParameterCount)
            return;

        WriteParameters(job.parameters, ref data);
    }

    public override void Destroy(HookSpineJob job)
    {
        if (job.parameters.IsCreated)
            job.parameters.Dispose();
    }

    private static bool IsZeroQuaternion(Quaternion rotation)
    {
        return Mathf.Approximately(rotation.x, 0f)
            && Mathf.Approximately(rotation.y, 0f)
            && Mathf.Approximately(rotation.z, 0f)
            && Mathf.Approximately(rotation.w, 0f);
    }

    private static void WriteParameters(NativeArray<float> parameters, ref HookSpineData data)
    {
        Quaternion reference = IsZeroQuaternion(data.referenceRotation)
            ? Quaternion.identity
            : data.referenceRotation;

        parameters[HookSpineJob.LeanAngleIndex] = data.leanAngle;
        parameters[HookSpineJob.SideLeanAngleIndex] = data.sideLeanAngle;
        parameters[HookSpineJob.RotationAngleIndex] = data.rotationAngle;
        parameters[HookSpineJob.SpineShareIndex] = Mathf.Max(0f, data.spineShare);
        parameters[HookSpineJob.ChestShareIndex] = Mathf.Max(0f, data.chestShare);
        parameters[HookSpineJob.UpperChestShareIndex] = Mathf.Max(0f, data.upperChestShare);
        parameters[HookSpineJob.HeadStabilizationIndex] = Mathf.Clamp01(data.headStabilization);
        parameters[HookSpineJob.RootRotXIndex] = reference.x;
        parameters[HookSpineJob.RootRotYIndex] = reference.y;
        parameters[HookSpineJob.RootRotZIndex] = reference.z;
        parameters[HookSpineJob.RootRotWIndex] = reference.w;
    }
}
