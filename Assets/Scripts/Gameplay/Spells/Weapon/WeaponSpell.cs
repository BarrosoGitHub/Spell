using UnityEngine;

public abstract class WeaponSpell : Spell
{
    [SerializeField, Range(0f, 1f)] private float chance;

    public sealed override SpellType Type => SpellType.Weapon;

    internal void TryApply(Controller attacker, Controller target)
    {
        if (target is EnemyController enemy && enemy != null && enemy.isActiveAndEnabled &&
            enemy.entity.CurrentHealth > 0f && (chance >= 1f || Random.value < chance))
            Apply(attacker, enemy);
    }

    protected abstract void Apply(Controller attacker, EnemyController enemy);
}
