using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerController))]
public sealed class IceSpikeDisplay : MonoBehaviour
{
    private static readonly int Phase = Shader.PropertyToID("_Phase");

    [SerializeField] private IceSpikeSpell spell;
    [SerializeField] private Mesh wave;
    [SerializeField] private Material crystal;
    [SerializeField] private Material frost;

    private PlayerController player;
    private MeshRenderer display;
    private MaterialPropertyBlock properties;
    private float startTime;
    private float duration;
    private bool preparing;

    private void Awake()
    {
        player = GetComponent<PlayerController>();
        if (!spell || !wave || !crystal || !frost)
        {
            Debug.LogError("IceSpikeDisplay needs the spell, wave mesh and both materials.", this);
            enabled = false;
            return;
        }

        // Keep the eruption fixed in the world while the caster moves.
        var root = new GameObject("Ice Spike Wave");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, gameObject.scene);
        root.AddComponent<MeshFilter>().sharedMesh = wave;
        display = root.AddComponent<MeshRenderer>();
        display.sharedMaterials = new[] { crystal, frost };
        display.shadowCastingMode = ShadowCastingMode.Off;
        display.receiveShadows = false;
        display.enabled = false;
        properties = new MaterialPropertyBlock();
    }

    private void OnEnable()
    {
        spell.OnPrepareArea += Prepare;
        spell.OnErupt += Erupt;
    }

    private void OnDisable()
    {
        if (spell)
        {
            spell.OnPrepareArea -= Prepare;
            spell.OnErupt -= Erupt;
        }

        if (display) display.enabled = false;
    }

    private void OnDestroy()
    {
        if (display) Destroy(display.gameObject);
    }

    private void Update()
    {
        if (!display.enabled) return;

        float progress = (Time.time - startTime) / duration;
        if (!player.isActiveAndEnabled || progress >= 1f)
        {
            display.enabled = false;
            return;
        }

        SetPhase(preparing ? progress - 1f : progress);
    }

    private void Prepare(Controller caster, Vector3 center, float radius, float delay)
    {
        if (caster == player) Begin(center, radius, delay, true);
    }

    private void Erupt(Controller caster, Vector3 center, float radius, float lifetime)
    {
        if (caster == player) Begin(center, radius, lifetime, false);
    }

    private void Begin(Vector3 center, float radius, float seconds, bool isPreparing)
    {
        startTime = Time.time;
        duration = Mathf.Max(0.001f, seconds);
        preparing = isPreparing;
        Vector3 direction = Vector3.ProjectOnPlane(center - transform.position, Vector3.up);
        if (direction.sqrMagnitude < 0.0001f) direction = transform.forward;
        if (!isPreparing && display.enabled && spell.EruptDelay > 0f)
            direction = display.transform.forward;

        display.transform.SetPositionAndRotation(center + Vector3.up * 0.025f, Quaternion.LookRotation(direction));
        display.transform.localScale = Vector3.one * radius;
        display.enabled = true;
        SetPhase(preparing ? -1f : 0f);
    }

    private void SetPhase(float phase)
    {
        properties.SetFloat(Phase, phase);
        display.SetPropertyBlock(properties);
    }
}
