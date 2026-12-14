using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Animator))]
public sealed class AnimationEventReceiver : MonoBehaviour
{
    private const string AttackLayerName = "Boxing Attacks";
    private const float ZeroTimeEventEpsilon = 0.0001f;

    public event Action<Transform> ShootStarted;
    public event Action<Transform> ShootPreparing;
    public event Action<Transform> ShootRequested;
    public event Action AttackEnded;

    private readonly Dictionary<AnimationClip, ZeroTimeStartShootEvent> zeroTimeStartShootEvents =
        new Dictionary<AnimationClip, ZeroTimeStartShootEvent>();
    private readonly List<AnimatorClipInfo> clipInfoBuffer = new List<AnimatorClipInfo>(4);

    private Animator animator;
    private Transform leftHand;
    private Transform rightHand;
    private int attackLayerIndex = -1;
    private bool wasAttackLayerActive;
    private int lastAttackStateHash;
    private float lastAttackNormalizedTime;
    private int lastStartShootFrame = -1;
    private int lastStartShootStateHash;
    private bool hasActiveAttackHand;
    private bool activeAttackIsRightHand;

    public Transform LeftHand => leftHand;
    public Transform RightHand => rightHand;

    public void SetActiveAttackHand(bool isRightHand)
    {
        activeAttackIsRightHand = isRightHand;
        hasActiveAttackHand = true;
    }

    private void Awake()
    {
        animator = GetComponent<Animator>();
        attackLayerIndex = animator.GetLayerIndex(AttackLayerName);
        if (animator.isHuman)
        {
            leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        }
        if (!leftHand || !rightHand || attackLayerIndex < 0)
        {
            Debug.LogError("AnimationEventReceiver requires a Humanoid Animator with mapped hands and a Boxing Attacks layer.", this);
            enabled = false;
        }
    }

    private void LateUpdate()
    {
        if (!animator || !animator.isActiveAndEnabled || attackLayerIndex < 0) return;

        if (animator.GetLayerWeight(attackLayerIndex) <= 0f)
        {
            ResetAttackStateTracking();
            return;
        }

        bool inTransition = animator.IsInTransition(attackLayerIndex);
        AnimatorStateInfo state = inTransition
            ? animator.GetNextAnimatorStateInfo(attackLayerIndex)
            : animator.GetCurrentAnimatorStateInfo(attackLayerIndex);

        bool enteredState = !wasAttackLayerActive
            || state.fullPathHash != lastAttackStateHash
            || state.normalizedTime < lastAttackNormalizedTime;

        wasAttackLayerActive = true;
        lastAttackStateHash = state.fullPathHash;
        lastAttackNormalizedTime = state.normalizedTime;

        if (!enteredState) return;
        if (lastStartShootFrame == Time.frameCount && lastStartShootStateHash == state.fullPathHash) return;

        // Unity can skip AnimationEvents placed at time 0 on zero-duration AnyState transitions.
        Transform hand = GetZeroTimeStartShootHand(inTransition);
        if (!hand) return;

        lastStartShootFrame = Time.frameCount;
        lastStartShootStateHash = state.fullPathHash;
        ShootStarted?.Invoke(hand);
    }

    private void OnDisable()
    {
        ResetAttackStateTracking();
        lastStartShootFrame = -1;
        lastStartShootStateHash = 0;
        hasActiveAttackHand = false;
        activeAttackIsRightHand = false;
        AttackEnded?.Invoke();
    }

    public void StartShoot(AnimationEvent animationEvent)
    {
        if (!TryGetHandBone(animationEvent, out Transform hand)) return;

        lastStartShootFrame = Time.frameCount;
        lastStartShootStateHash = animationEvent.animatorStateInfo.fullPathHash;
        ShootStarted?.Invoke(hand);
    }

    public void Shoot(AnimationEvent animationEvent)
    {
        if (!TryGetHandBone(animationEvent, out Transform hand))
        {
            if (IsCurrentAttackEvent(animationEvent))
                AttackEnded?.Invoke();
            return;
        }

        ShootPreparing?.Invoke(hand);
        ShootRequested?.Invoke(hand);
    }

    public void EndAttackAnimation(AnimationEvent animationEvent)
    {
        if (!IsCurrentAttackEvent(animationEvent)) return;

        hasActiveAttackHand = false;
        AttackEnded?.Invoke();
    }

    private bool TryGetHandBone(AnimationEvent animationEvent, out Transform hand)
    {
        hand = null;
        if (!IsCurrentAttackEvent(animationEvent)) return false;

        hand = ResolveAttackHand(animationEvent.stringParameter);
        return hand != null;
    }

    private Transform ResolveAttackHand(string handParameter)
    {
        if (!string.IsNullOrWhiteSpace(handParameter))
        {
            if (string.Equals(handParameter, "Right", StringComparison.OrdinalIgnoreCase))
                return rightHand;

            if (string.Equals(handParameter, "Left", StringComparison.OrdinalIgnoreCase))
                return leftHand;
        }

        if (hasActiveAttackHand)
            return activeAttackIsRightHand ? rightHand : leftHand;

        return DetectExtendedAttackHand();
    }

    private Transform DetectExtendedAttackHand()
    {
        if (!animator || !leftHand || !rightHand)
            return rightHand ? rightHand : leftHand;

        Vector3 rootPosition = animator.transform.position;
        Vector3 rootForward = animator.transform.forward;
        float rightReach = Vector3.Dot(rightHand.position - rootPosition, rootForward);
        float leftReach = Vector3.Dot(leftHand.position - rootPosition, rootForward);
        return leftReach > rightReach ? leftHand : rightHand;
    }

    private bool IsCurrentAttackEvent(AnimationEvent animationEvent)
    {
        if (!isActiveAndEnabled || !animator || !animator.isActiveAndEnabled || attackLayerIndex < 0 ||
            animationEvent == null || !animationEvent.isFiredByAnimator) return false;
        AnimatorStateInfo state = animator.IsInTransition(attackLayerIndex)
            ? animator.GetNextAnimatorStateInfo(attackLayerIndex)
            : animator.GetCurrentAnimatorStateInfo(attackLayerIndex);
        return animationEvent.animatorStateInfo.fullPathHash == state.fullPathHash;
    }

    private Transform GetZeroTimeStartShootHand(bool inTransition)
    {
        clipInfoBuffer.Clear();
        if (inTransition)
            animator.GetNextAnimatorClipInfo(attackLayerIndex, clipInfoBuffer);
        else
            animator.GetCurrentAnimatorClipInfo(attackLayerIndex, clipInfoBuffer);

        if (clipInfoBuffer.Count == 0) return null;

        AnimationClip clip = clipInfoBuffer[0].clip;
        if (!clip) return null;

        if (!zeroTimeStartShootEvents.TryGetValue(clip, out ZeroTimeStartShootEvent startEvent))
        {
            startEvent = FindZeroTimeStartShootEvent(clip);
            zeroTimeStartShootEvents[clip] = startEvent;
        }

        return startEvent.HasEvent ? ResolveAttackHand(startEvent.HandParameter) : null;
    }

    private ZeroTimeStartShootEvent FindZeroTimeStartShootEvent(AnimationClip clip)
    {
        AnimationEvent[] events = clip.events;
        for (int i = 0; i < events.Length; i++)
        {
            AnimationEvent evt = events[i];
            if (!string.Equals(evt.functionName, nameof(StartShoot), StringComparison.Ordinal)) continue;
            if (evt.time > ZeroTimeEventEpsilon) continue;

            return new ZeroTimeStartShootEvent(true, evt.stringParameter);
        }

        return default;
    }

    private readonly struct ZeroTimeStartShootEvent
    {
        public readonly bool HasEvent;
        public readonly string HandParameter;

        public ZeroTimeStartShootEvent(bool hasEvent, string handParameter)
        {
            HasEvent = hasEvent;
            HandParameter = handParameter;
        }
    }

    private void ResetAttackStateTracking()
    {
        wasAttackLayerActive = false;
        lastAttackStateHash = 0;
        lastAttackNormalizedTime = 0f;
    }
}
