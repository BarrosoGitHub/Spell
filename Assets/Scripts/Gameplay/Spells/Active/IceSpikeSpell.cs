using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "IceSpikeSpell", menuName = "Spells/Active/Ice Spike")]
public sealed class IceSpikeSpell : ActiveSpell
{
    public event Action<Controller, Vector3, float, float> OnPrepareArea;
    public event Action<Controller, Vector3, float, float> OnErupt;

    private const int MaxRetainedQuerySize = 512;
    private const float GroundProbeHeight = 2f;
    private const float GroundProbeDistance = 10f;

    [Header("Area & Targeting")]
    [SerializeField, Min(0.1f)] private float areaRadius = 2.5f;
    [SerializeField, Min(0f)] private float castRange = 12f;
    [SerializeField, Min(0f)] private float fallbackDistance = 4f;
    [SerializeField] private LayerMask targetMask = ~0;
    [SerializeField] private LayerMask groundMask = Physics.DefaultRaycastLayers;

    [Header("Timing & Damage")]
    [SerializeField, Min(0f)] private float eruptDelay = 0.45f;
    [SerializeField, Min(0.05f)] private float spikeDuration = 0.85f;
    [Tooltip("Fraction of attack damage dealt to targets inside the area (1 = 100%, 1.5 = 150%).")]
    [SerializeField, Min(0f)] private float damagePercentage = 1.5f;
    [SerializeField] private bool applyOnHitEffects = false;

    [NonSerialized] private readonly Dictionary<Controller, List<Sequence>> pendingEruptions = new();
    [NonSerialized] private readonly HashSet<Controller> hitControllers = new();
    [NonSerialized] private readonly List<Controller> targetsBuffer = new();
    [NonSerialized] private Collider[] overlapBuffer = new Collider[64];
    [NonSerialized] private RaycastHit[] groundHits = new RaycastHit[16];

    public float AreaRadius => areaRadius;
    public float CastRange => castRange;
    public float FallbackDistance => fallbackDistance;
    public float EruptDelay => eruptDelay;
    public float SpikeDuration => spikeDuration;
    public float DamagePercentage => damagePercentage;

    protected override void OnEnable()
    {
        base.OnEnable();
        ClearPendingState();
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        ClearPendingState();
    }

    public override void Disable(Controller controller)
    {
        base.Disable(controller);
        CancelPendingEruptions(controller);
    }

    public override void Cast(Controller controller)
    {
        if (!IsAliveCaster(controller))
            return;

        Vector3 areaCenter = ResolveAreaCenter(controller);
        Debug.Log($"[{name}] Cast at {areaCenter}.", controller);
        if (eruptDelay <= 0f)
        {
            EruptAt(controller, areaCenter);
            return;
        }

        OnPrepareArea?.Invoke(controller, areaCenter, areaRadius, eruptDelay);
        ScheduleEruption(controller, areaCenter);
    }

    private Vector3 ResolveAreaCenter(Controller caster)
    {
        Vector3 casterPosition = caster.transform.position;
        Vector3 targetPoint;

        if (IsValidTarget(caster, caster.Target))
        {
            Vector3 targetPosition = caster.Target.transform.position;
            Vector3 horizontalOffset = targetPosition - casterPosition;
            horizontalOffset.y = 0f;

            if (castRange > 0f && horizontalOffset.sqrMagnitude > castRange * castRange)
                horizontalOffset = horizontalOffset.normalized * castRange;

            targetPoint = new Vector3(
                casterPosition.x + horizontalOffset.x,
                targetPosition.y,
                casterPosition.z + horizontalOffset.z
            );
        }
        else
        {
            Vector3 forward = caster.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude <= Mathf.Epsilon)
                forward = Vector3.forward;
            else
                forward.Normalize();

            float distance = castRange > 0f ? Mathf.Min(fallbackDistance, castRange) : fallbackDistance;
            targetPoint = casterPosition + forward * distance;
        }

        return SnapToGround(targetPoint);
    }

    private Vector3 SnapToGround(Vector3 point)
    {
        Vector3 origin = point + Vector3.up * GroundProbeHeight;
        RaycastHit[] hits;
        int count;

        while (true)
        {
            count = Physics.RaycastNonAlloc(
                origin,
                Vector3.down,
                groundHits,
                GroundProbeDistance,
                groundMask,
                QueryTriggerInteraction.Ignore
            );
            if (count < groundHits.Length)
            {
                hits = groundHits;
                break;
            }
            if (groundHits.Length >= MaxRetainedQuerySize)
            {
                hits = Physics.RaycastAll(
                    origin,
                    Vector3.down,
                    GroundProbeDistance,
                    groundMask,
                    QueryTriggerInteraction.Ignore
                );
                count = hits.Length;
                break;
            }
            Array.Resize(ref groundHits, groundHits.Length * 2);
        }

        float closestDistance = float.PositiveInfinity;
        Vector3 snapped = point;
        for (int i = 0; i < count; i++)
        {
            Collider hitCollider = hits[i].collider;
            if (hitCollider == null || hitCollider.GetComponentInParent<Controller>() != null)
                continue;
            if (hits[i].distance >= closestDistance)
                continue;

            closestDistance = hits[i].distance;
            snapped = hits[i].point;
        }

        Array.Clear(groundHits, 0, groundHits.Length);
        return snapped;
    }

    private void ScheduleEruption(Controller caster, Vector3 areaCenter)
    {
        Sequence sequence = new Sequence();
        RegisterPendingEruption(caster, sequence);
        sequence.AppendInterval(eruptDelay).AppendCallback(() =>
        {
            UnregisterPendingEruption(caster, sequence);
            if (!IsAliveCaster(caster))
                return;

            EruptAt(caster, areaCenter);
        });
        caster.StartCoroutine(sequence.ExecuteActions());
    }

    private void EruptAt(Controller caster, Vector3 areaCenter)
    {
        OnErupt?.Invoke(caster, areaCenter, areaRadius, spikeDuration);
        ApplyAreaDamage(caster, areaCenter);
    }

    private void ApplyAreaDamage(Controller caster, Vector3 areaCenter)
    {
        if (areaRadius <= 0f || !IsAliveCaster(caster))
            return;

        Collider[] candidates;
        int count;

        while (true)
        {
            count = Physics.OverlapSphereNonAlloc(
                areaCenter,
                areaRadius,
                overlapBuffer,
                targetMask,
                QueryTriggerInteraction.Ignore
            );
            if (count < overlapBuffer.Length)
            {
                candidates = overlapBuffer;
                break;
            }
            if (overlapBuffer.Length >= MaxRetainedQuerySize)
            {
                candidates = Physics.OverlapSphere(
                    areaCenter,
                    areaRadius,
                    targetMask,
                    QueryTriggerInteraction.Ignore
                );
                count = candidates.Length;
                break;
            }
            Array.Resize(ref overlapBuffer, overlapBuffer.Length * 2);
        }

        hitControllers.Clear();
        targetsBuffer.Clear();

        for (int i = 0; i < count; i++)
        {
            Collider candidate = candidates[i];
            if (candidate == null)
                continue;

            Controller target = candidate.GetComponentInParent<Controller>();
            if (!IsValidTarget(caster, target) || !hitControllers.Add(target))
                continue;

            targetsBuffer.Add(target);
        }

        Array.Clear(overlapBuffer, 0, overlapBuffer.Length);
        hitControllers.Clear();

        int hitCount = 0;
        try
        {
            for (int i = 0; i < targetsBuffer.Count; i++)
            {
                Controller target = targetsBuffer[i];
                if (!IsValidTarget(caster, target))
                    continue;

                hitCount++;
                caster.AttackController(target, new InteractionContext
                {
                    Type = InteractionType.Attack,
                    ApplyOnHitEffects = applyOnHitEffects,
                    FinalValuePercentage = damagePercentage
                });
            }

            Debug.Log(
                hitCount > 0
                    ? $"[{name}] Hit {hitCount} target(s) at {areaCenter}."
                    : $"[{name}] Erupted at {areaCenter} with 0 targets in range.",
                caster
            );
        }
        finally
        {
            targetsBuffer.Clear();
        }
    }

    private void RegisterPendingEruption(Controller caster, Sequence sequence)
    {
        if (!pendingEruptions.TryGetValue(caster, out List<Sequence> active))
        {
            active = new List<Sequence>();
            pendingEruptions[caster] = active;
        }
        active.Add(sequence);
    }

    private void UnregisterPendingEruption(Controller caster, Sequence sequence)
    {
        if (caster == null || !pendingEruptions.TryGetValue(caster, out List<Sequence> active))
            return;

        active.Remove(sequence);
        if (active.Count == 0)
            pendingEruptions.Remove(caster);
    }

    private void CancelPendingEruptions(Controller caster)
    {
        if (caster == null || !pendingEruptions.Remove(caster, out List<Sequence> active))
            return;

        for (int i = 0; i < active.Count; i++)
            active[i].Cancel();
        active.Clear();
    }

    private void ClearPendingState()
    {
        foreach (List<Sequence> active in pendingEruptions.Values)
        {
            for (int i = 0; i < active.Count; i++)
                active[i].Cancel();
            active.Clear();
        }
        pendingEruptions.Clear();
        hitControllers.Clear();
        targetsBuffer.Clear();
        Array.Clear(overlapBuffer, 0, overlapBuffer.Length);
        Array.Clear(groundHits, 0, groundHits.Length);
    }

    private static bool IsAliveCaster(Controller caster)
    {
        return caster != null && caster.isActiveAndEnabled &&
            caster.entity != null && caster.entity.CurrentHealth > 0f;
    }

    private static bool IsValidTarget(Controller caster, Controller target)
    {
        if (target == null || target == caster || !target.isActiveAndEnabled ||
            target.entity == null || target.entity.CurrentHealth <= 0f)
            return false;

        return !(caster is EnemyController && target is EnemyController);
    }
}
