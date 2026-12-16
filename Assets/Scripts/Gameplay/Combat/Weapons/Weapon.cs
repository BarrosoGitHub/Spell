using System;
using UnityEngine;

public abstract class Weapon : MonoBehaviour
{
    [SerializeField] private Sprite icon;

    public Sprite Icon => icon;

    [SerializeField] private HandEffectProfile handEffectProfile;

    public HandEffectProfile HandEffectProfile => handEffectProfile;
    public abstract float Range { get; }
    public virtual float DamageMultiplier => 1f;
    public event Action<Controller, InteractionContext> OnAttackConfirmed;

    protected void ConfirmAttack(Controller target, InteractionContext context)
    {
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
