using UnityEngine;

public class AttackDirectional : ActionInstance
{
    private readonly EnemyController controller;
    private readonly float range;
    private readonly float halfAngleDeg;

    public float Range => range;
    public float HalfAngleDeg => halfAngleDeg;

    public AttackDirectional(EnemyController controller, float preparingTime, float executingTime, float range = 3f, float halfAngleDeg = 10f)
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

        Vector3 localTarget = controller.transform.InverseTransformPoint(controller.Target.transform.position);
        if (localTarget.z < 0f || localTarget.z > range)
        {
            return false;
        }

        float halfWidth = Mathf.Tan(halfAngleDeg * Mathf.Deg2Rad) * range;
        return Mathf.Abs(localTarget.x) <= halfWidth;
    }
}
