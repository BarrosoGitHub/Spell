using System;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Animator))]
public sealed class AnimationEventReceiver : MonoBehaviour
{
    private const string AttackLayerName = "Boxing Attacks";

    public event Action<Transform> ShootStarted;
    public event Action<Transform> ShootRequested;
    public event Action AttackEnded;

    private Animator animator;
    private Transform leftHand;
    private Transform rightHand;
    private int attackLayerIndex = -1;

    public Transform LeftHand => leftHand;
    public Transform RightHand => rightHand;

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

    private void OnDisable()
    {
        AttackEnded?.Invoke();
    }

    public void StartShoot(AnimationEvent animationEvent)
    {
        if (!TryGetHandBone(animationEvent, nameof(StartShoot), out Transform hand)) return;

        ShootStarted?.Invoke(hand);
    }

    public void Shoot(AnimationEvent animationEvent)
    {
        if (!TryGetHandBone(animationEvent, nameof(Shoot), out Transform hand))
        {
            if (IsCurrentAttackEvent(animationEvent))
                AttackEnded?.Invoke();
            return;
        }

        ShootRequested?.Invoke(hand);
    }

    public void EndAttackAnimation(AnimationEvent animationEvent)
    {
        if (!IsCurrentAttackEvent(animationEvent)) return;

        AttackEnded?.Invoke();
    }

    private bool TryGetHandBone(AnimationEvent animationEvent, string eventName, out Transform hand)
    {
        hand = null;
        if (!IsCurrentAttackEvent(animationEvent)) return false;

        string handName = animationEvent.stringParameter;
        if (string.Equals(handName, "Right", StringComparison.OrdinalIgnoreCase))
        {
            hand = rightHand;
            return true;
        }

        if (string.Equals(handName, "Left", StringComparison.OrdinalIgnoreCase))
        {
            hand = leftHand;
            return true;
        }

        Debug.LogError($"{eventName} animation event must specify Right or Left.", this);
        return false;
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
}
