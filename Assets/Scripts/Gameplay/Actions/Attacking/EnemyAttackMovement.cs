using UnityEngine;

internal static class EnemyAttackMovement
{
    public static void Stop(EnemyController controller)
    {
        controller.navMeshAgent.isStopped = true;
        controller.navMeshAgent.velocity = Vector3.zero;
        controller.navMeshAgent.updateRotation = false;
    }

    public static void FaceTarget(EnemyController controller)
    {
        if (controller.Target == null) return;

        Vector3 direction = (controller.Target.transform.position - controller.transform.position).normalized;
        direction.y = 0f;
        if (direction != Vector3.zero)
            controller.transform.rotation = Quaternion.LookRotation(direction);
    }

    public static void Resume(EnemyController controller)
    {
        if (controller.navMeshAgent.enabled && controller.navMeshAgent.isOnNavMesh)
        {
            controller.navMeshAgent.isStopped = false;
            controller.navMeshAgent.updateRotation = true;
        }

        controller.State = controller.Target != null ? controller.pursuingState : controller.idlingState;
    }
}
