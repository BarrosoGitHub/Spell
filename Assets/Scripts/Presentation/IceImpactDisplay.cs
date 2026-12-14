using UnityEngine;
using UnityEngine.Rendering;

[RequireComponent(typeof(IceProjectileDisplay))]
public sealed class IceImpactDisplay : MonoBehaviour
{
    [SerializeField] private IceProjectileDisplay projectileDisplay;
    [SerializeField, Min(1)] private int maxIcicles = 128;
    [SerializeField, Min(0f)] private float embedDepth = 0.2f;

    [SerializeField, Range(0.1f, 1f)] private float landedSizeMultiplier = 0.225f;
    [Tooltip("Maximum random tilt from the incoming direction, in degrees.")]
    [SerializeField, Range(0f, 30f)] private float angleVariation = 12f;

    [SerializeField] private Material frostMaterial;
    [SerializeField] private Material fragmentMaterial;
    [SerializeField] private Mesh fragmentMesh;

    private ParticleSystem flashes;
    private ParticleSystem fragments;
    private int burstSeed;
    private IceParticleDamage collisionSource;
    private Transform[] icicles;
    private Mesh shardMesh;
    private Material[] shardMaterials;
    private int nextIcicle;
    private Vector3 meshTip;

    private void Start()
    {
        if (projectileDisplay == null) projectileDisplay = GetComponent<IceProjectileDisplay>();
        if (projectileDisplay.ProjectileParticles == null || projectileDisplay.CollisionDamage == null)
        {
            Debug.LogError("IceImpactDisplay requires an initialized IceProjectileDisplay.", this);
            enabled = false;
            return;
        }

        ParticleSystemRenderer shardRenderer = projectileDisplay.ProjectileParticles.GetComponent<ParticleSystemRenderer>();
        meshTip = new Vector3(shardRenderer.mesh.bounds.min.x, 0f, 0f);
        shardMesh = shardRenderer.mesh;
        shardMaterials = shardRenderer.sharedMaterials;
        icicles = new Transform[Mathf.Max(1, maxIcicles)];

        InitializeShatter();
        collisionSource = projectileDisplay.CollisionDamage;
        collisionSource.OnImpact += LeaveIcicle;
    }

    private void OnEnable()
    {
        if (collisionSource != null) collisionSource.OnImpact += LeaveIcicle;
    }

    private void OnDisable()
    {
        if (collisionSource != null) collisionSource.OnImpact -= LeaveIcicle;
        if (flashes) flashes.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (fragments) fragments.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        ClearIcicles();
    }

    private void LeaveIcicle(ParticleCollisionEvent collision)
    {
        Vector3 direction = collision.velocity.sqrMagnitude > Mathf.Epsilon
            ? collision.velocity.normalized : -collision.normal;
        if (direction.sqrMagnitude <= Mathf.Epsilon) return;

        Vector2 tilt = Random.insideUnitCircle * angleVariation;
        Quaternion facing = Quaternion.LookRotation(direction) * Quaternion.Euler(tilt.x, tilt.y, 0f);
        Quaternion rotation = facing * Quaternion.Euler(projectileDisplay.ShardRotationOffset);
        var sizeRange = projectileDisplay.ProjectileParticles.main.startSize;
        float size = Random.Range(sizeRange.constantMin, sizeRange.constantMax) * landedSizeMultiplier;
        Vector3 contact = collision.intersection;
        Vector3 normal = collision.normal.sqrMagnitude > Mathf.Epsilon ? collision.normal.normalized : -direction;
        Transform parent = collision.colliderComponent != null ? collision.colliderComponent.transform : transform;
        if (collision.colliderComponent != null &&
            collision.colliderComponent.TryGetComponent<RagdollHitbox>(out var hitbox) &&
            hitbox.VisibleBone != null)
        {
            // Preserve the hit's limb-local pose on the rendered, blended skeleton.
            Transform bone = hitbox.VisibleBone;
            contact = bone.TransformPoint(parent.InverseTransformPoint(contact));
            Quaternion toVisibleBone = bone.rotation * Quaternion.Inverse(parent.rotation);
            rotation = toVisibleBone * rotation;
            direction = toVisibleBone * direction;
            normal = toVisibleBone * normal;
            parent = bone;
        }

        Shatter(contact, normal, direction);
        if (collision.colliderComponent)
        {
            var glow = collision.colliderComponent.GetComponentInParent<DamageGlow>();
            if (glow) glow.ShowIceHit(parent, contact, frostMaterial);
        }

        Vector3 position = contact - rotation * (meshTip * size) + direction * embedDepth;
        Transform icicle = icicles[nextIcicle];
        if (icicle == null)
        {
            GameObject shard = new GameObject("Embedded Icicle");
            shard.AddComponent<EmbeddedIcicleLifetime>();
            shard.AddComponent<MeshFilter>().sharedMesh = shardMesh;
            var renderer = shard.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = shardMaterials;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            icicle = shard.transform;
            icicles[nextIcicle] = icicle;
        }
        nextIcicle = (nextIcicle + 1) % icicles.Length;
        // Establish world size before parenting so scaled models retain the impact size.
        icicle.SetParent(null, false);
        icicle.SetPositionAndRotation(position, rotation);
        icicle.localScale = Vector3.one * size;
        icicle.SetParent(parent, true);
    }

    private void InitializeShatter()
    {
        if (!fragmentMaterial || !fragmentMesh) return;

        flashes = CreateEmitter("Ice contact flashes", 16);
        fragments = CreateEmitter("Ice splinters", 256);
        var main = fragments.main;
        main.startRotation3D = true;
        main.gravityModifier = 1.35f;
        var renderer = fragments.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = fragmentMesh;
        renderer.alignment = ParticleSystemRenderSpace.World;
    }

    private ParticleSystem CreateEmitter(string label, int capacity)
    {
        var child = new GameObject(label);
        child.transform.SetParent(transform, false);
        var system = child.AddComponent<ParticleSystem>();
        system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = system.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 0.5f;
        main.maxParticles = capacity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape;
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
        renderer.sharedMaterial = fragmentMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return system;
    }

    private void Shatter(Vector3 contact, Vector3 normal, Vector3 incoming)
    {
        if (!fragments) return;
        if (!flashes.isPlaying) flashes.Play(false);
        if (!fragments.isPlaying) fragments.Play(false);

        Vector3 point = contact + normal * 0.045f;
        flashes.Emit(new ParticleSystem.EmitParams
        {
            position = point,
            velocity = Vector3.zero,
            startColor = Color.black,
            startSize = 0.69f,
            startLifetime = 0.085f
        }, 1);

        Vector3 deflection = Vector3.ProjectOnPlane(incoming, normal);
        var randomState = Random.state;
        Random.InitState(++burstSeed);
        for (int i = 0; i < 16; i++)
        {
            Vector3 tangent = Vector3.ProjectOnPlane(Random.insideUnitSphere, normal);
            Vector3 spray = normal * Random.Range(0.22f, 0.94f) + tangent + deflection * 0.62f;
            fragments.Emit(new ParticleSystem.EmitParams
            {
                position = point,
                velocity = spray * Random.Range(1.7f, 4.6f) + Vector3.up * 0.95f,
                startColor = Color.white,
                startSize = Random.Range(0.045f, 0.17f),
                rotation3D = Random.rotation.eulerAngles,
                angularVelocity3D = Random.insideUnitSphere * 780f,
                startLifetime = Random.Range(0.16f, 0.41f)
            }, 1);
        }
        Random.state = randomState;
    }

    private void ClearIcicles()
    {
        if (icicles == null) return;
        for (int i = 0; i < icicles.Length; i++)
        {
            if (icicles[i] != null) Destroy(icicles[i].gameObject);
            icicles[i] = null;
        }
        nextIcicle = 0;
    }

    private void OnDestroy()
    {
        if (flashes) Destroy(flashes.gameObject);
        if (fragments) Destroy(fragments.gameObject);
        ClearIcicles();
    }
}

// Remove attachments when a pooled target is disabled, before its next spawn.
internal sealed class EmbeddedIcicleLifetime : MonoBehaviour
{
    private void OnDisable()
    {
        Destroy(gameObject);
    }
}
