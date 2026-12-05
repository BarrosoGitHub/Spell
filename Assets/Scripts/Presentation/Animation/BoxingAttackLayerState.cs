using UnityEngine;

public sealed class BoxingAttackLayerState : StateMachineBehaviour
{
    [SerializeField] private bool isAttack;

    public override void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        animator.SetLayerWeight(layerIndex, isAttack ? 1f : 0f);
    }
}
