using System;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class IceEffectOverlay : MonoBehaviour
{
    private Renderer source;
    private Renderer overlay;
    private MeshFilter sourceFilter;
    private MeshFilter overlayFilter;
    private SkinnedMeshRenderer sourceSkin;
    private SkinnedMeshRenderer overlaySkin;
    private Material material;
    private Mesh currentMesh;
    private Material[] materialSlots = Array.Empty<Material>();
    private int blendShapeCount;
    private bool visible;

    private LODGroup lodGroup;
    private LODGroup previewLodGroup;
    private EntityId overlayEntityId;

    public Renderer Source => source;

    private void OnDestroy()
    {
        Release();
    }

    public static IceEffectOverlay Create(Renderer source, Material material)
    {
        if (!source || !material) return null;
        SkinnedMeshRenderer skin = source as SkinnedMeshRenderer;
        MeshFilter filter = source is MeshRenderer ? source.GetComponent<MeshFilter>() : null;
        if (!skin && !filter) return null;

        GameObject overlayObject = new GameObject(source.name + " Ice Overlay");
        overlayObject.hideFlags = HideFlags.DontSave;
        overlayObject.transform.SetParent(source.transform, false);

        IceEffectOverlay result = overlayObject.AddComponent<IceEffectOverlay>();
        result.source = source;
        result.material = material;
        result.sourceSkin = skin;
        result.sourceFilter = filter;
        if (skin)
        {
            result.overlaySkin = overlayObject.AddComponent<SkinnedMeshRenderer>();
            result.overlay = result.overlaySkin;
        }
        else
        {
            result.overlayFilter = overlayObject.AddComponent<MeshFilter>();
            result.overlay = overlayObject.AddComponent<MeshRenderer>();
        }

        result.overlay.enabled = false;
        result.overlay.shadowCastingMode = ShadowCastingMode.Off;
        result.overlay.receiveShadows = false;
        result.overlay.lightProbeUsage = LightProbeUsage.Off;
        result.overlay.reflectionProbeUsage = ReflectionProbeUsage.Off;
        result.overlay.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        result.overlayEntityId = result.overlay.GetEntityId();
        result.Synchronize(0f);
        result.AddToLodGroup();
        return result;
    }

    public void Synchronize(float thicknessWorld)
    {
        if (!source || !overlay || (!sourceSkin && !sourceFilter))
        {
            SetVisible(false);
            return;
        }

        Mesh mesh = sourceSkin ? sourceSkin.sharedMesh : sourceFilter.sharedMesh;
        int slotCount = mesh ? mesh.subMeshCount : 0;
        if (mesh != currentMesh || materialSlots.Length != slotCount)
            UpdateMesh(mesh);
        if (sourceSkin && currentMesh)
        {
            overlaySkin.rootBone = sourceSkin.rootBone;
            overlaySkin.quality = sourceSkin.quality;
            overlaySkin.updateWhenOffscreen = sourceSkin.updateWhenOffscreen;
            for (int i = 0; i < blendShapeCount; i++)
                overlaySkin.SetBlendShapeWeight(i, sourceSkin.GetBlendShapeWeight(i));
        }

        gameObject.layer = source.gameObject.layer;
        overlay.sortingLayerID = source.sortingLayerID;
        overlay.sortingOrder = source.sortingOrder;
        overlay.renderingLayerMask = source.renderingLayerMask;
        overlay.allowOcclusionWhenDynamic = source.allowOcclusionWhenDynamic;
        UpdateBounds(Mathf.Max(0f, thicknessWorld));
        UpdateVisibility();
    }

    public void SetVisible(bool visible)
    {
        this.visible = visible;
        UpdateVisibility();
    }

    public void SetProperties(MaterialPropertyBlock block)
    {
        if (overlay) overlay.SetPropertyBlock(block);
    }

    public void Release()
    {
        SetVisible(false);
        RemoveFromLodGroup();
        previewLodGroup = null;
    }

    private void UpdateMesh(Mesh mesh)
    {
        currentMesh = mesh;
        blendShapeCount = mesh ? mesh.blendShapeCount : 0;
        if (overlaySkin)
        {
            overlaySkin.sharedMesh = mesh;
            overlaySkin.bones = sourceSkin.bones;
        }
        else
        {
            overlayFilter.sharedMesh = mesh;
        }

        int slotCount = mesh ? mesh.subMeshCount : 0;
        if (materialSlots.Length != slotCount)
            materialSlots = new Material[slotCount];
        for (int i = 0; i < materialSlots.Length; i++)
            materialSlots[i] = material;
        overlay.sharedMaterials = materialSlots;
    }

    private void UpdateBounds(float thicknessWorld)
    {
        // A world-space shell must remain inside local bounds even under nonuniform scale.
        Matrix4x4 inverse = source.transform.worldToLocalMatrix;
        Vector3 expansion = Abs(inverse.MultiplyVector(Vector3.right * thicknessWorld))
            + Abs(inverse.MultiplyVector(Vector3.up * thicknessWorld))
            + Abs(inverse.MultiplyVector(Vector3.forward * thicknessWorld));
        Bounds bounds = source.localBounds;
        bounds.Expand(expansion * 2f);
        overlay.localBounds = bounds;
    }

    private static Vector3 Abs(Vector3 value)
    {
        return new Vector3(Mathf.Abs(value.x), Mathf.Abs(value.y), Mathf.Abs(value.z));
    }

    private void UpdateVisibility()
    {
        if (!overlay) return;
        overlay.enabled = visible && source && currentMesh && source.enabled &&
            source.gameObject.activeInHierarchy && !source.forceRenderingOff;
#if UNITY_EDITOR
        if (previewLodGroup && !Application.IsPlaying(gameObject))
            overlay.enabled &= source.isVisible;
#endif
    }

    private void AddToLodGroup()
    {
        LODGroup group = source.GetComponentInParent<LODGroup>(true);
        if (!group) return;
#if UNITY_EDITOR
        // DontSave preview renderers must never enter serialized scene LOD arrays.
        if (!Application.IsPlaying(gameObject))
        {
            previewLodGroup = group;
            return;
        }
#endif

        LOD[] lods = group.GetLODs();
        bool changed = false;
        for (int i = 0; i < lods.Length; i++)
        {
            Renderer[] renderers = lods[i].renderers;
            if (renderers == null) continue;
            bool containsSource = false;
            for (int j = 0; j < renderers.Length; j++)
            {
                if (renderers[j] == source) containsSource = true;
            }
            if (!containsSource) continue;

            Renderer[] expanded = new Renderer[renderers.Length + 1];
            Array.Copy(renderers, expanded, renderers.Length);
            expanded[renderers.Length] = overlay;
            lods[i].renderers = expanded;
            changed = true;
        }
        if (!changed) return;
        lodGroup = group;
        lodGroup.SetLODs(lods);
        lodGroup.RecalculateBounds();
    }

    private void RemoveFromLodGroup()
    {
        if (!lodGroup)
        {
            lodGroup = null;
            return;
        }

        LOD[] lods = lodGroup.GetLODs();
        bool changed = false;
        for (int i = 0; i < lods.Length; i++)
        {
            Renderer[] renderers = lods[i].renderers;
            if (renderers == null) continue;
            int retained = 0;
            for (int j = 0; j < renderers.Length; j++)
            {
                if (!IsOwnedRenderer(renderers[j])) retained++;
            }
            if (retained == renderers.Length) continue;

            Renderer[] remaining = new Renderer[retained];
            int next = 0;
            for (int j = 0; j < renderers.Length; j++)
            {
                if (!IsOwnedRenderer(renderers[j])) remaining[next++] = renderers[j];
            }
            lods[i].renderers = remaining;
            changed = true;
        }
        if (changed)
        {
            lodGroup.SetLODs(lods);
            lodGroup.RecalculateBounds();
        }
        lodGroup = null;
    }

    private bool IsOwnedRenderer(Renderer renderer)
    {
        return ReferenceEquals(renderer, overlay) ||
            renderer && renderer.GetEntityId() == overlayEntityId;
    }
}
