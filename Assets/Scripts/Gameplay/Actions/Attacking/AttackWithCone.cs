using UnityEngine;

public class AttackWithCone : ActionInstance
{
    private readonly EnemyController controller;
    private readonly float range;
    private readonly float halfAngleDeg;

    public AttackWithCone(EnemyController controller, float preparingTime, float executingTime, float range = 5f, float halfAngleDeg = 30f)
    {
        this.controller = controller;
        this.actionStats.preparingTime = preparingTime;
        this.actionStats.executingTime = executingTime;
        this.range = Mathf.Max(0f, range);
        this.halfAngleDeg = Mathf.Clamp(halfAngleDeg, 1f, 89f);

        InitializeStates();
    }

    public override void Preparing()
    {
        EnemyAttackMovement.Stop(controller);
        EnemyAttackMovement.FaceTarget(controller);
    }

    public override void Executing()
    {
        if (IsTargetInRange())
            controller.AttackController(controller.Target);
    }

    public override void Complete()
    {
        EnemyAttackMovement.Resume(controller);
    }

    public override void Cancel()
    {
        Complete();
    }

    private bool IsTargetInRange()
    {
        if (controller == null || controller.Target == null)
        {
            return false;
        }

        Vector3 toTarget = controller.Target.transform.position - controller.transform.position;
        toTarget.y = 0f;

        float sqrDistance = toTarget.sqrMagnitude;
        if (sqrDistance > range * range)
        {
            return false;
        }

        if (sqrDistance <= Mathf.Epsilon)
        {
            return true;
        }

        Vector3 flatForward = controller.transform.forward;
        flatForward.y = 0f;

        if (flatForward.sqrMagnitude <= Mathf.Epsilon)
        {
            return true;
        }

        float dot = Vector3.Dot(flatForward.normalized, toTarget.normalized);
        float minDot = Mathf.Cos(halfAngleDeg * Mathf.Deg2Rad);
        return dot >= minDot;
    }
}
