using UnityEngine;

public sealed class EarthWeaponSpell : WeaponSpell
{
    private const float KnockbackDistance = 1f;

    protected override void Apply(Controller attacker, EnemyController enemy)
    {
        var agent = enemy.navMeshAgent;
        if (agent == null || !agent.isActiveAndEnabled || !agent.isOnNavMesh) return;

        Vector3 away = enemy.transform.position - attacker.transform.position;
        away.y = 0f;
        agent.Move(away.normalized * KnockbackDistance);
    }
}
