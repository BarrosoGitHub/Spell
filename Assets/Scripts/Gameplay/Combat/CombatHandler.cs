using System;
using UnityEngine;

public class CombatHandler : MonoBehaviour
{
    [SerializeField] private Transform weaponSocket;
    [SerializeField] private Vector3 weaponOffset;
    [SerializeField] private Weapon startingWeapon;
    [SerializeField] private AnimationEventReceiver animationEvents;
    public event Action<Controller, InteractionContext> OnAttackConfirmed;
    public event Action<Weapon> OnWeaponEquipped;
    public event Action<Transform, int> OnMultishotStarted;

    private bool weaponSelectionApplied;

    public Weapon EquippedWeapon { get; private set; }
    public bool IsMultishotPrepared => EquippedWeapon is RangedWeapon ranged && ranged.HasPreparedMultishot;

    private void Start()
    {
        if (!weaponSelectionApplied && startingWeapon != null)
            EquipWeapon(startingWeapon);
    }

    public void EquipWeapon(Weapon weapon)
    {
        weaponSelectionApplied = true;
        UnequipInternal(notify: weapon == null);

        if (weapon == null)
            return;

        Transform attachment = weaponSocket != null ? weaponSocket : transform;

        EquippedWeapon = Instantiate(weapon, attachment, false);
        EquippedWeapon.transform.localPosition = weaponOffset;
        if (isActiveAndEnabled) SubscribeWeaponEvents(EquippedWeapon);
        OnWeaponEquipped?.Invoke(EquippedWeapon);
    }

    public void UnequipWeapon()
    {
        weaponSelectionApplied = true;
        UnequipInternal(notify: true);
    }

    private void UnequipInternal(bool notify)
    {
        if (EquippedWeapon == null)
            return;

        UnsubscribeWeaponEvents(EquippedWeapon);
        EquippedWeapon.CancelAttack();
        Destroy(EquippedWeapon.gameObject);
        EquippedWeapon = null;
        if (notify) OnWeaponEquipped?.Invoke(null);
    }

    public bool TryExecuteAttack(Controller attacker, Vector3 aimPoint)
    {
        if (EquippedWeapon == null)
            return false;

        return EquippedWeapon.TryExecuteAttack(attacker, aimPoint);
    }

    public bool Reload()
    {
        return EquippedWeapon != null && EquippedWeapon.Reload();
    }   

    public void CancelAttack()
    {
        EquippedWeapon?.CancelAttack();
    }

    private void ConfirmAttack(Controller target, InteractionContext context)
    {
        OnAttackConfirmed?.Invoke(target, context);
    }

    private void RelayMultishotStarted(Transform emissionOrigin, int extraShots)
    {
        OnMultishotStarted?.Invoke(emissionOrigin, extraShots);
    }

    private void SubscribeWeaponEvents(Weapon weapon)
    {
        if (weapon == null) return;

        weapon.OnAttackConfirmed += ConfirmAttack;
        if (weapon is RangedWeapon ranged)
            ranged.OnMultishotStarted += RelayMultishotStarted;
    }

    private void UnsubscribeWeaponEvents(Weapon weapon)
    {
        if (weapon == null) return;

        weapon.OnAttackConfirmed -= ConfirmAttack;
        if (weapon is RangedWeapon ranged)
            ranged.OnMultishotStarted -= RelayMultishotStarted;
    }

    private void ExecutePreparedAttack(Transform emissionOrigin)
    {
        EquippedWeapon?.StartAttack(emissionOrigin);
    }

    private void CancelPreparedAttack()
    {
        EquippedWeapon?.CancelPreparedAttack();
    }

    private void OnEnable()
    {
        if (animationEvents)
        {
            animationEvents.ShootRequested += ExecutePreparedAttack;
            animationEvents.AttackEnded += CancelPreparedAttack;
        }
        SubscribeWeaponEvents(EquippedWeapon);
    }

    private void OnDisable()
    {
        if (animationEvents)
        {
            animationEvents.ShootRequested -= ExecutePreparedAttack;
            animationEvents.AttackEnded -= CancelPreparedAttack;
        }
        UnsubscribeWeaponEvents(EquippedWeapon);
        CancelAttack();
    }
}
