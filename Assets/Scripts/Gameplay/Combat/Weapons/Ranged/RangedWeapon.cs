using System;
using System.Collections;
using UnityEngine;

public abstract class RangedWeapon : Weapon
{
    private const float MultishotDelaySeconds = 0.1f;

    private static readonly WaitForSeconds MultishotDelay = new WaitForSeconds(MultishotDelaySeconds);

    // Contact returns to this weapon; presentation never dispatches controller attacks.
    public event Action<Vector3, Vector3, float, Func<GameObject, bool>> OnCast;
    public event Action<Transform, int> OnMultishotStarted;

    [SerializeField, Min(1f)] private float projectileSpeed = 80f;
    [SerializeField, Min(0.01f)] private float range = 50f;

    private Vector3 currentAimPoint;
    private float nextCastTime;
    private Controller source;
    private Func<GameObject, bool> contactCallback;
    private bool isPreparingAttack;
    private int preparedExtraShots;

    public override float Range => source != null && source.entity != null
        ? Mathf.Max(0f, source.entity.stats.Range) : range;

    public Vector3 AimPoint => currentAimPoint;
    public bool HasPreparedMultishot => isPreparingAttack && preparedExtraShots > 0;

    private void OnDisable()
    {
        CancelAttack();
    }

    public override bool TryExecuteAttack(Controller attacker, Vector3 aimPoint)
    {
        currentAimPoint = aimPoint;
        if (!isActiveAndEnabled || attacker == null || attacker.entity == null ||
            !attacker.isActiveAndEnabled || attacker.entity.CurrentHealth <= 0f ||
            isPreparingAttack || Time.time < nextCastTime)
            return false;

        if (!attacker.entity.stats.IsInRange(attacker.transform.position, aimPoint)) return false;

        Vector3 direction = aimPoint - transform.position;
        if (direction.sqrMagnitude <= Mathf.Epsilon)
            return false;

        nextCastTime = Time.time + 1f / Mathf.Max(0.01f, attacker.entity.stats.EffectiveAttackSpeed);
        source = attacker;
        contactCallback ??= ConfirmContact;
        preparedExtraShots = RollExtraShots(attacker.entity.stats.MultishotChance);
        isPreparingAttack = true;
        return true;
    }

    public override bool StartAttack(Transform emissionOrigin)
    {
        if (!isPreparingAttack) return false;

        isPreparingAttack = false;
        int extraShots = preparedExtraShots;
        preparedExtraShots = 0;
        Controller attacker = source;
        if (!CanFire(attacker, emissionOrigin) ||
            !attacker.entity.stats.IsInRange(attacker.transform.position, currentAimPoint))
            return false;

        Vector3 direction = currentAimPoint - emissionOrigin.position;
        if (direction.sqrMagnitude <= Mathf.Epsilon) return false;

        OnCast?.Invoke(emissionOrigin.position, direction.normalized * projectileSpeed, Range, contactCallback);
        if (!CanFire(attacker, emissionOrigin)) return true;

        if (extraShots > 0)
        {
            OnMultishotStarted?.Invoke(emissionOrigin, extraShots);
            StartCoroutine(FireExtraShots(attacker, emissionOrigin, extraShots));
        }

        return true;
    }

    public override void CancelPreparedAttack()
    {
        isPreparingAttack = false;
        preparedExtraShots = 0;
    }

    public override void CancelAttack()
    {
        CancelPreparedAttack();
        StopAllCoroutines();
        source = null;
    }

    private static int RollExtraShots(float multishotChance)
    {
        float clampedChance = Mathf.Max(0f, multishotChance);
        int extraShots = Mathf.FloorToInt(clampedChance / 100f);
        float remainingChance = clampedChance % 100f;
        if (remainingChance > 0f && UnityEngine.Random.Range(0f, 100f) < remainingChance)
            extraShots++;

        return extraShots;
    }

    private bool CanFire(Controller attacker, Transform emissionOrigin)
    {
        return isActiveAndEnabled && attacker != null && attacker == source && attacker.isActiveAndEnabled &&
            attacker.entity != null && attacker.entity.CurrentHealth > 0f && emissionOrigin != null;
    }

    private IEnumerator FireExtraShots(Controller attacker, Transform emissionOrigin, int count)
    {
        for (int i = 0; i < count; i++)
        {
            yield return MultishotDelay;
            if (!CanFire(attacker, emissionOrigin)) yield break;

            if (!attacker.entity.stats.IsInRange(attacker.transform.position, currentAimPoint)) continue;

            Vector3 direction = currentAimPoint - emissionOrigin.position;
            if (direction.sqrMagnitude <= Mathf.Epsilon) continue;

            OnCast?.Invoke(emissionOrigin.position, direction.normalized * projectileSpeed, Range, contactCallback);
        }
    }

    private bool ConfirmContact(GameObject other)
    {
        Controller target = other.GetComponentInParent<Controller>();
        if (target != null && target == source) return false;

        if (!isActiveAndEnabled || source == null || !source.isActiveAndEnabled ||
            source.entity == null || source.entity.CurrentHealth <= 0f ||
            target == null || target.entity == null || target.entity.CurrentHealth <= 0f)
            return true;

        if (!source.entity.stats.IsInRange(source.transform.position, target.transform.position)) return true;

        ConfirmAttack(target, new InteractionContext
        {
            Type = InteractionType.Attack,
            FinalValuePercentage = DamageMultiplier
        });
        return true;
    }
}
