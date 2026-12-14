using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(IceEffect))]
public sealed class AttackHandIceEffect : AttackHandEffectBase
{
    protected override bool ShouldRespondToWeapon(Weapon equippedWeapon)
    {
        return !(equippedWeapon is FireWeapon);
    }
}
