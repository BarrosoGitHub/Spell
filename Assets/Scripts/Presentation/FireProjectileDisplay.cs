using System;
using UnityEngine;

[RequireComponent(typeof(FireWeapon))]
public sealed class FireProjectileDisplay : MonoBehaviour
{
    private const int MaxWakeParticles = 1024;
    private const int MaxSamplesPerFrame = 32;
    private const int MaxProjectileParticles = 64;
    private const int CastEmberBurstCount = 6;
    private const float CastEmberVelocityScale = 0.12f;
    private const float CastEmberLifetimeSeconds = 0.28f;

    [SerializeField] private FireWeapon weapon;
    [SerializeField] private ParticleSystem fireBallPrefab;
    [SerializeField] private Material trailMaterial;
    [SerializeField] private Material coreMaterial;
    [SerializeField] private Material plumeMaterial;
    [SerializeField] private Material sparkMaterial;
    [SerializeField, Min(0.01f)] private float effectScale = 0.25f;
    [SerializeField, Min(0.01f)] private float trailLifetime = 0.16f;
    [SerializeField] private LayerMask hitMask = Physics.DefaultRaycastLayers;

    private readonly ParticleSystem.Particle[] projectiles = new ParticleSystem.Particle[MaxProjectileParticles];
    private int wakeSeed;
    private ParticleSystem plume;
    private ParticleSystem sparks;
    private ParticleSystem fireBall;
    private ParticleSystem castEmbers;
    private ProjectileParticleDamage particleDamage;

    public ProjectileParticleDamage CollisionDamage => particleDamage;

    private void Awake()
    {
        if (weapon == null) weapon = GetComponent<FireWeapon>();
        if (fireBallPrefab == null)
        {
            Debug.LogError("FireProjectileDisplay requires ParticlePack's FireBall prefab.", this);
            enabled = false;
            return;
        }

        fireBall = Instantiate(fireBallPrefab, transform);
        fireBall.transform.localPosition = Vector3.zero;
        fireBall.transform.localRotation = Quaternion.identity;
        fireBall.transform.localScale = Vector3.one;
        fireBall.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        foreach (ParticleSystem emitter in fireBall.GetComponentsInChildren<ParticleSystem>(true))
        {
            ParticleSystem.MainModule settings = emitter.main;
            settings.playOnAwake = false;
            settings.prewarm = false;
            settings.loop = false;
            settings.useUnscaledTime = false;
            settings.stopAction = ParticleSystemStopAction.None;
            settings.simulationSpace = ParticleSystemSimulationSpace.World;
            settings.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            settings.startSizeMultiplier *= effectScale;
            settings.startSpeedMultiplier *= effectScale;

            if (emitter != fireBall && castEmbers == null)
                castEmbers = emitter;
        }

        ConfigureProjectileEmitter();
        ConfigureFireVisuals();
        particleDamage = fireBall.gameObject.AddComponent<ProjectileParticleDamage>();
    }

    private void OnEnable()
    {
        if (weapon != null) weapon.OnCast += PlayCast;
    }

    private void OnDisable()
    {
        if (weapon != null) weapon.OnCast -= PlayCast;
        if (fireBall != null) fireBall.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (particleDamage != null) particleDamage.Initialize(null, null);
    }

    private void OnDestroy()
    {
        if (fireBall != null) Destroy(fireBall.gameObject);
    }

    private void PlayCast(Vector3 origin, Vector3 velocity, float range, Func<GameObject, bool> confirmContact)
    {
        particleDamage.Initialize(fireBall, confirmContact);
        fireBall.Play(false);
        fireBall.Emit(new ParticleSystem.EmitParams
        {
            position = origin,
            velocity = velocity,
            startLifetime = range / Mathf.Max(1f, velocity.magnitude)
        }, 1);

        if (plume != null && !plume.isPlaying)
        {
            plume.Play(false);
            sparks.Play(false);
        }

        EmitCastEmbers(origin, velocity);
    }

    private void EmitCastEmbers(Vector3 origin, Vector3 projectileVelocity)
    {
        if (castEmbers == null) return;

        castEmbers.Play(false);
        Vector3 baseVelocity = projectileVelocity * CastEmberVelocityScale;
        for (int i = 0; i < CastEmberBurstCount; i++)
        {
            castEmbers.Emit(new ParticleSystem.EmitParams
            {
                position = origin,
                velocity = baseVelocity + UnityEngine.Random.insideUnitSphere * 2.5f,
                startLifetime = CastEmberLifetimeSeconds * UnityEngine.Random.Range(0.75f, 1.25f)
            }, 1);
        }
    }

    private void ConfigureProjectileEmitter()
    {
        ParticleSystem.MainModule main = fireBall.main;
        main.maxParticles = MaxProjectileParticles;

        ParticleSystem.RotationOverLifetimeModule rotation = fireBall.rotationOverLifetime;
        rotation.enabled = false;
        ParticleSystem.RotationBySpeedModule rotationBySpeed = fireBall.rotationBySpeed;
        rotationBySpeed.enabled = false;
        ParticleSystem.VelocityOverLifetimeModule velocity = fireBall.velocityOverLifetime;
        velocity.enabled = false;
        ParticleSystem.EmissionModule emission = fireBall.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = fireBall.shape;
        shape.enabled = false;

        ParticleSystem.CollisionModule collision = fireBall.collision;
        collision.enabled = true;
        collision.type = ParticleSystemCollisionType.World;
        collision.collidesWith = hitMask;
        collision.sendCollisionMessages = true;
        collision.lifetimeLoss = 1f;
        collision.bounceMultiplier = 0f;

        if (castEmbers != null)
        {
            ParticleSystem.EmissionModule emberEmission = castEmbers.emission;
            emberEmission.enabled = false;
            ParticleSystem.ShapeModule emberShape = castEmbers.shape;
            emberShape.enabled = false;
        }
    }

    private void ConfigureFireVisuals()
    {
        if (coreMaterial == null || plumeMaterial == null || sparkMaterial == null)
        {
            ConfigureTrailRenderer();
            return;
        }

        var trails = fireBall.trails;
        trails.enabled = false;
        var sheet = fireBall.textureSheetAnimation;
        sheet.enabled = false;
        var renderer = fireBall.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = coreMaterial;
        renderer.sortingOrder = 2;

        plume = CreateWakeEmitter("Flame and smoke", plumeMaterial);
        var size = plume.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.62f, 1f, 1.8f));

        sparks = CreateWakeEmitter("Gold streaks", sparkMaterial);
        var streaks = sparks.GetComponent<ParticleSystemRenderer>();
        streaks.renderMode = ParticleSystemRenderMode.Stretch;
        streaks.velocityScale = 0.026f;
        streaks.lengthScale = 1.5f;
        streaks.sortingOrder = 1;
    }

    private ParticleSystem CreateWakeEmitter(string label, Material material)
    {
        var child = new GameObject(label);
        child.layer = fireBall.gameObject.layer;
        child.transform.SetParent(fireBall.transform, false);
        var system = child.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = system.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.maxParticles = MaxWakeParticles;
        var emission = system.emission;
        emission.enabled = false;
        var shape = system.shape;
        shape.enabled = false;
        var fade = system.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) }
        );
        fade.color = gradient;
        var renderer = system.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.sortMode = ParticleSystemSortMode.YoungestInFront;
        return system;
    }

    private void LateUpdate()
    {
        if (!plume || Time.deltaTime <= 0f || !plume.isPlaying) return;
        if (fireBall.particleCount == 0)
        {
            plume.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            sparks.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            return;
        }

        int count = fireBall.GetParticles(projectiles);
        // Visual scatter must not advance the global gameplay random sequence.
        var randomState = UnityEngine.Random.state;
        UnityEngine.Random.InitState(++wakeSeed);
        for (int i = 0; i < count; i++)
            EmitWake(projectiles[i], Time.deltaTime);
        UnityEngine.Random.state = randomState;
    }

    private void EmitWake(ParticleSystem.Particle projectile, float deltaTime)
    {
        Vector3 velocity = projectile.velocity;
        float speed = velocity.magnitude;
        if (speed < 0.001f) return;

        // Sample by distance so fast shots leave a continuous wake at lower frame rates.
        float spacing = effectScale * 0.85f;
        float age = projectile.startLifetime - projectile.remainingLifetime;
        int end = Mathf.FloorToInt(age * speed / spacing);
        int start = Mathf.FloorToInt((age - deltaTime) * speed / spacing) + 1;
        start = Mathf.Max(0, Mathf.Max(start, end - MaxSamplesPerFrame + 1));
        for (int i = start; i <= end; i++)
        {
            float lag = age - i * spacing / speed;
            Vector3 position = projectile.position - velocity * lag;
            float life = Mathf.Clamp01(1f - lag / trailLifetime);
            var puff = new ParticleSystem.EmitParams
            {
                position = position,
                velocity = (UnityEngine.Random.insideUnitSphere * 10f + Vector3.up * 4f) * effectScale,
                startSize = effectScale * UnityEngine.Random.Range(3.2f, 5.2f),
                rotation = UnityEngine.Random.Range(0f, 360f),
                startLifetime = Mathf.Max(0.001f, trailLifetime - lag),
                startColor = new Color(1f, 1f, 1f, life)
            };
            plume.Emit(puff, 1);

            if (i % 2 != 0) continue;

            // Mix long glints close to the head with slower, scattered flecks.
            bool glint = i % 6 == 0;
            Vector3 scatter = UnityEngine.Random.insideUnitSphere * effectScale;

            sparks.Emit(new ParticleSystem.EmitParams
            {
                position = position,
                velocity = glint ? velocity * 0.38f + scatter * 24f : scatter * 26f,
                startSize = effectScale * UnityEngine.Random.Range(0.09f, 0.21f),
                startLifetime = trailLifetime * UnityEngine.Random.Range(0.55f, 1.8f)
            }, 1);
        }
    }

    private void ConfigureTrailRenderer()
    {
        ParticleSystem.TrailModule trails = fireBall.trails;
        trails.enabled = true;
        trails.mode = ParticleSystemTrailMode.PerParticle;
        trails.lifetime = trailLifetime;
        trails.minVertexDistance = 0.1f;
        trails.dieWithParticles = true;
        trails.sizeAffectsWidth = true;
        trails.inheritParticleColor = false;
        trails.widthOverTrail = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.7f),
            new Keyframe(1f, 0.05f)
        ));

        Gradient colorOverTrail = new Gradient();
        colorOverTrail.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.92f, 0.55f), 0f),
                new GradientColorKey(new Color(1f, 0.42f, 0.06f), 0.45f),
                new GradientColorKey(new Color(0.75f, 0.12f, 0.02f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0.95f, 0f),
                new GradientAlphaKey(0.65f, 0.45f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        trails.colorOverTrail = colorOverTrail;

        ParticleSystemRenderer particleRenderer = fireBall.GetComponent<ParticleSystemRenderer>();
        particleRenderer.alignment = ParticleSystemRenderSpace.View;
        if (trailMaterial != null)
            particleRenderer.trailMaterial = trailMaterial;
        else if (particleRenderer.trailMaterial == null)
            particleRenderer.trailMaterial = particleRenderer.sharedMaterial;
    }
}
