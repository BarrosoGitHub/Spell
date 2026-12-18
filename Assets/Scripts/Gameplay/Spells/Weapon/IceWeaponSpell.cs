using UnityEngine;

public sealed class IceWeaponSpell : WeaponSpell
{
    [SerializeField] private BuffDefinition slow;

    protected override void Apply(Controller attacker, EnemyController enemy)
    {
        enemy.AddBuff(slow);
    }
}
