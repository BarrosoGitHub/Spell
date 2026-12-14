using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(IceEffect))]
public sealed class AttackHandFireEffect : AttackHandEffectBase
{
    [SerializeField] private IceEffectData fireOverlayData = CreateDefaultFireOverlayData();

    protected override bool ShouldRespondToWeapon(Weapon equippedWeapon)
    {
        return equippedWeapon is FireWeapon;
    }

    protected override void OnWeaponStateChanged(bool active)
    {
        if (!iceEffect) return;

        if (active)
            iceEffect.SetAppearanceOverride(fireOverlayData);
        else
            iceEffect.ClearAppearanceOverride();
    }

    protected override void OnStartHandEffect(Transform hand)
    {
        if (iceEffect)
            iceEffect.SetAppearanceOverride(fireOverlayData);
    }

    protected override void ClearEffect()
    {
        base.ClearEffect();
        if (iceEffect)
            iceEffect.ClearAppearanceOverride();
    }

    private static IceEffectData CreateDefaultFireOverlayData()
    {
        return new IceEffectData
        {
            coverage = 1f,
            iceColor = new Color(1.35f, 0.28f, 0.04f, 1f),
            frostColor = new Color(1.75f, 0.62f, 0.12f, 1f),
            opacity = 0.88f,
            frostStrength = 0.55f,
            thickness = 0.004f,
            smoothness = 0.25f,
            lightInfluence = 0.35f,
            crackStrength = 0.9f,
            cracksPerMetre = 12f,
            crackWidth = 0.025f,
            crackColor = new Color(2.8f, 1.15f, 0.18f, 1f),
            crackGlow = 3.2f,
            noisePerMetre = 24f,
            noiseStrength = 0.75f,
            rimPower = 2.6f,
            rimStrength = 0.7f,
            facetStrength = 0.3f,
            stylizeStrength = 0.55f,
            radius = 0.22f,
            feather = 0.09f,
            freezeSeconds = 0.15f,
            thawSeconds = 0.4f,
            holdSeconds = 0.4f,
            freezeOnEnable = false
        };
    }
}
