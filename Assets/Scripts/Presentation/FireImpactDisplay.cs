using UnityEngine;

[RequireComponent(typeof(FireProjectileDisplay))]
public sealed class FireImpactDisplay : MonoBehaviour
{
    private const int FlameCount = 32;
    private const int FlashCount = 6;
    private const int EmberCount = 21;
    private const float MaxEmberLifetimeSeconds = 0.65f;

    [SerializeField] private FireProjectileDisplay projectileDisplay;
    [SerializeField] private ParticleSystem fireExplosionPrefab;
    [SerializeField] private Material wrapMaterial;
    [SerializeField] private Material emberMaterial;
    [SerializeField, Min(1)] private int maxExplosions = 8;
    [SerializeField, Min(0.01f)] private float impactScale = 0.35f;

    private ProjectileParticleDamage collisionSource;
    private ParticleSystem[] explosionPool;
    private int nextExplosionIndex;

    private ParticleSystem flames;
    private ParticleSystem embers;
    private int burstSeed;

    private void Start()
    {
        if (projectileDisplay == null) projectileDisplay = GetComponent<FireProjectileDisplay>();
        if (projectileDisplay == null || projectileDisplay.CollisionDamage == null || fireExplosionPrefab == null)
        {
            Debug.LogError("FireImpactDisplay requires an initialized FireProjectileDisplay and explosion prefab.", this);
            enabled = false;
            return;
        }

        InitializePool();
        InitializeBurst();
        collisionSource = projectileDisplay.CollisionDamage;
        if (isActiveAndEnabled) collisionSource.OnImpact += PlayImpact;
    }

    private void OnEnable()
    {
        if (collisionSource != null) collisionSource.OnImpact += PlayImpact;
    }

    private void OnDisable()
    {
        if (collisionSource != null) collisionSource.OnImpact -= PlayImpact;
        StopAllExplosions();
        if (flames) flames.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (embers) embers.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private void OnDestroy()
    {
        ClearPool();
        if (flames) Destroy(flames.gameObject);
        if (embers) Destroy(embers.gameObject);
    }

    private void InitializePool()
    {
        explosionPool = new ParticleSystem[Mathf.Max(1, maxExplosions)];
        for (int i = 0; i < explosionPool.Length; i++)
        {
            ParticleSystem instance = Instantiate(fireExplosionPrefab, transform);
            ConfigureExplosion(instance);
            explosionPool[i] = instance;
        }
    }

    private void ConfigureExplosion(ParticleSystem instance)
    {
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;
        instance.transform.localScale = Vector3.one;

        foreach (ParticleSystem emitter in instance.GetComponentsInChildren<ParticleSystem>(true))
        {
            ParticleSystem.MainModule main = emitter.main;
            main.playOnAwake = false;
            main.prewarm = false;
            main.loop = false;
            main.useUnscaledTime = false;
            main.stopAction = ParticleSystemStopAction.None;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.startSizeMultiplier *= impactScale;
            main.startSpeedMultiplier *= impactScale;

            if (main.startLifetime.constantMax > MaxEmberLifetimeSeconds)
                main.startLifetimeMultiplier *= MaxEmberLifetimeSeconds / main.startLifetime.constantMax;

            ParticleSystem.ShapeModule shape = emitter.shape;
            if (shape.enabled)
            {
                shape.radius *= impactScale;
                shape.scale *= impactScale;
            }
        }

        instance.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private void InitializeBurst()
    {
        if (!wrapMaterial || !emberMaterial) return;

        flames = CreateEmitter("Impact flame", wrapMaterial, FlameCount);
        var lift = flames.forceOverLifetime;
        lift.enabled = true;
        lift.space = ParticleSystemSimulationSpace.World;
        lift.y = 8f;

        var drag = flames.limitVelocityOverLifetime;
        drag.enabled = true;
        drag.drag = 8f;
        drag.multiplyDragByParticleSize = false;
        drag.multiplyDragByParticleVelocity = false;

        var size = flames.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.48f),
            new Keyframe(0.25f, 1f),
            new Keyframe(1f, 1.36f)
        ));

        embers = CreateEmitter("Impact embers", emberMaterial, EmberCount);
        var streaks = embers.GetComponent<ParticleSystemRenderer>();
        streaks.renderMode = ParticleSystemRenderMode.Stretch;
        streaks.velocityScale = 0.031f;
        streaks.lengthScale = 1.3f;
        streaks.sortingOrder = 1;
    }

    private ParticleSystem CreateEmitter(string label, Material material, int burstSize)
    {
        var child = new GameObject(label);
        child.layer = gameObject.layer;
        child.transform.SetParent(transform, false);
        var system = child.AddComponent<ParticleSystem>();
        system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = system.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = MaxEmberLifetimeSeconds;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.maxParticles = Mathf.Max(1, maxExplosions) * burstSize;
        var emission = system.emission;
        emission.enabled = false;
        var shape = system.shape;
        shape.enabled = false;
        var fade = system.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.88f, 0.26f), new GradientAlphaKey(0f, 1f) }
        );
        fade.color = gradient;
        var renderer = system.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.sortMode = ParticleSystemSortMode.Distance;
        return system;
    }

    private bool TryBurst(ParticleCollisionEvent collision)
    {
        if (!flames || collision.colliderComponent is not Collider hit) return false;

        var enemy = hit.GetComponentInParent<EnemyController>();
        if (!enemy) return false;

        Vector3 normal = collision.normal.sqrMagnitude > Mathf.Epsilon ? collision.normal.normalized : Vector3.up;
        PlayBurst(collision.intersection, normal, collision.velocity.normalized);
        return true;
    }

    private void PlayBurst(Vector3 point, Vector3 normal, Vector3 incoming)
    {
        // Keep the initial flash at contact, then let the hot gas fan out along the surface.
        Vector3 origin = point + normal * (impactScale * 0.16f);
        Vector3 deflection = Vector3.ProjectOnPlane(incoming, normal);
        if (!flames.isPlaying) flames.Play(false);
        if (!embers.isPlaying) embers.Play(false);

        var randomState = Random.state;
        Random.InitState(++burstSeed);
        for (int i = 0; i < FlameCount; i++)
        {
            Vector3 tangent = Vector3.ProjectOnPlane(Random.insideUnitSphere, normal);
            Vector3 spread = tangent + deflection * 0.45f;
            bool flash = i < FlashCount;
            float outward = Random.Range(-0.08f, 0.3f);
            if (!flash && i % 3 == 0)
                spread = spread * 0.38f + Vector3.up * 0.18f;
            flames.Emit(new ParticleSystem.EmitParams
            {
                position = origin + tangent * (impactScale * 0.28f),
                velocity = (spread + normal * outward) * (impactScale * (flash ? 4f : 11f)),
                startSize = impactScale * Random.Range(0.78f, 1.62f),
                rotation = Random.Range(0f, 360f),
                angularVelocity = Random.Range(-170f, 170f),
                startLifetime = flash ? Random.Range(0.055f, 0.105f) : Random.Range(0.26f, 0.56f)
            }, 1);
        }

        for (int i = 0; i < EmberCount; i++)
        {
            Vector3 spray = Random.insideUnitSphere + normal * 0.48f + Vector3.up * 0.32f;
            embers.Emit(new ParticleSystem.EmitParams
            {
                position = origin,
                velocity = (spray + deflection * 0.55f) * (impactScale * Random.Range(7f, 19f)),
                startSize = impactScale * Random.Range(0.045f, 0.12f),
                startLifetime = Random.Range(0.14f, 0.39f)
            }, 1);
        }
        Random.state = randomState;
    }

    private void PlayImpact(ParticleCollisionEvent collision)
    {
        if (TryBurst(collision) || explosionPool == null || explosionPool.Length == 0) return;

        ParticleSystem explosion = explosionPool[nextExplosionIndex];
        nextExplosionIndex = (nextExplosionIndex + 1) % explosionPool.Length;
        if (explosion == null) return;

        Vector3 normal = collision.normal.sqrMagnitude > Mathf.Epsilon ? collision.normal.normalized : Vector3.up;
        Quaternion rotation = Quaternion.LookRotation(normal) * Quaternion.AngleAxis(Random.Range(0f, 360f), Vector3.forward);

        explosion.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        explosion.transform.SetPositionAndRotation(collision.intersection, rotation);
        explosion.Play(true);
    }

    private void StopAllExplosions()
    {
        if (explosionPool == null) return;

        for (int i = 0; i < explosionPool.Length; i++)
        {
            if (explosionPool[i] != null)
                explosionPool[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        nextExplosionIndex = 0;
    }

    private void ClearPool()
    {
        if (explosionPool == null) return;

        for (int i = 0; i < explosionPool.Length; i++)
        {
            if (explosionPool[i] != null)
                Destroy(explosionPool[i].gameObject);
            explosionPool[i] = null;
        }
    }
}
