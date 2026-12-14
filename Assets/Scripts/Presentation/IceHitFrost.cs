using UnityEngine;

[DisallowMultipleComponent, DefaultExecutionOrder(150)]
public sealed class IceHitFrost : MonoBehaviour
{
    private const int Capacity = 3;
    private const float LifetimeSeconds = 1.15f;
    private static readonly int Hits = Shader.PropertyToID("_FrostHits");

    private struct Hit
    {
        public Transform bone;
        public Vector3 localPoint;
        public float time;
    }

    private readonly Hit[] hits = new Hit[Capacity];
    private readonly Vector4[] centers = new Vector4[Capacity];
    private IceEffectOverlay[] overlays;
    private MaterialPropertyBlock block;
    private int next;

    public void Initialize(Renderer[] sources, Material frost)
    {
        block = new MaterialPropertyBlock();
        overlays = new IceEffectOverlay[sources.Length];
        for (int i = 0; i < sources.Length; i++)
        {
            Renderer source = sources[i];
            if (source && !source.GetComponent<IceEffectOverlay>())
                overlays[i] = IceEffectOverlay.Create(source, frost);
        }
    }

    public void Show(Transform bone, Vector3 contact)
    {
        hits[next] = new Hit
        {
            bone = bone,
            localPoint = bone.InverseTransformPoint(contact),
            time = Time.time
        };
        next = (next + 1) % Capacity;
        enabled = true;
    }

    private void LateUpdate()
    {
        bool active = false;
        for (int i = 0; i < hits.Length; i++)
        {
            Hit hit = hits[i];
            float age = (Time.time - hit.time) / LifetimeSeconds;
            if (!hit.bone || !hit.bone.gameObject.activeInHierarchy || age >= 1f)
            {
                hits[i] = default;
                centers[i] = new Vector4(0f, 0f, 0f, 1f);
                continue;
            }

            Vector3 point = hit.bone.TransformPoint(hit.localPoint);
            centers[i] = new Vector4(point.x, point.y, point.z, age);
            active = true;
        }

        if (!active)
        {
            enabled = false;
            return;
        }

        block.SetVectorArray(Hits, centers);
        foreach (IceEffectOverlay overlay in overlays)
        {
            if (!overlay) continue;
            overlay.Synchronize(0.002f);
            overlay.SetProperties(block);
            overlay.SetVisible(true);
        }
    }

    private void OnDisable()
    {
        System.Array.Clear(hits, 0, hits.Length);
        next = 0;
        if (overlays == null) return;
        foreach (IceEffectOverlay overlay in overlays)
            if (overlay) overlay.SetVisible(false);
    }

    private void OnDestroy()
    {
        if (overlays == null) return;
        foreach (IceEffectOverlay overlay in overlays)
        {
            if (!overlay) continue;
            overlay.Release();
            Destroy(overlay.gameObject);
        }
    }
}
