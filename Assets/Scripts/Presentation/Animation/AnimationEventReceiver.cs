using System;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Animator))]
public sealed class AnimationEventReceiver : MonoBehaviour
{
    public event Action<Transform> ShootRequested;
    public event Action AttackEnded;

    private Animator animator;
    private Transform leftHand;
    private Transform rightHand;
    private int attackLayerIndex;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        attackLayerIndex = animator.GetLayerIndex("Boxing Attacks");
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

    public void Shoot(AnimationEvent animationEvent)
    {
        if (!IsCurrentAttackEvent(animationEvent)) return;
        string hand = animationEvent.stringParameter;
        if (string.Equals(hand, "Right", StringComparison.OrdinalIgnoreCase)) ShootRequested?.Invoke(rightHand);
        else if (string.Equals(hand, "Left", StringComparison.OrdinalIgnoreCase)) ShootRequested?.Invoke(leftHand);
        else
        {
            Debug.LogError("Shoot animation event must specify Right or Left.", this);
            AttackEnded?.Invoke();
        }
    }

    public void EndAttackAnimation(AnimationEvent animationEvent)
    {
        if (!IsCurrentAttackEvent(animationEvent)) return;
        AttackEnded?.Invoke();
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

    private void OnDisable()
    {
        AttackEnded?.Invoke();
    }
}
