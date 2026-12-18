using System;
using UnityEngine;

public abstract class Weapon : MonoBehaviour
{
    [SerializeField] private Sprite icon;

    [SerializeField] private WeaponSpell weaponSpell;

    public WeaponSpell WeaponSpell => weaponSpell;
    public Sprite Icon => icon;

    [SerializeField] private HandEffectProfile handEffectProfile;

    public HandEffectProfile HandEffectProfile => handEffectProfile;
    public abstract float Range { get; }
    public virtual float DamageMultiplier => 1f;
    public event Action<Controller, InteractionContext> OnAttackConfirmed;

    protected void ConfirmAttack(Controller target, InteractionContext context)
    {
        context.WeaponSpell = weaponSpell;
        OnAttackConfirmed?.Invoke(target, context);
    }

    public virtual bool Reload() => false;

    public virtual bool StartAttack(Transform emissionOrigin) => false;

    public virtual void CancelPreparedAttack() { }

    public abstract bool TryExecuteAttack(
        Controller attacker,
        Vector3 aimPoint
    );

    public abstract void CancelAttack();
}
