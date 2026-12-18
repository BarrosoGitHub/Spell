using UnityEngine;

public sealed class FireWeaponSpell : WeaponSpell
{
    [SerializeField] private BuffDefinition burn;

    protected override void Apply(Controller attacker, EnemyController enemy)
    {
        Buff stack = enemy.AddBuff(burn, independentExpiry: true);
        if (stack != null && enemy.HasBuff(stack))
            enemy.StartCoroutine(TickBurn(enemy, stack, attacker));
    }

    private static System.Collections.IEnumerator TickBurn(Controller target, Buff burn, Controller attacker)
    {
        const int TickCount = 4;
        const float HealthFraction = 0.01f;
        float damage = target.entity.stats.MaxHealth * HealthFraction / TickCount;
        float start = Time.time;
        for (int tick = 1; tick <= TickCount; tick++)
        {
            float due = start + burn.Duration * tick / TickCount;
            while (Time.time < due) yield return null;
            if (!target.HasBuff(burn)) yield break;
            EntityManager.Instance.ApplyBurnDamage(attacker, target, damage);
        }

        target.ExpireStack(burn);
    }
}
