using System.Collections.Generic;
using UnityEngine;

[ExecuteAlways]
public sealed class IceEffect : MonoBehaviour
{
    private const string DefaultMaterialResource = "IceEffect";
    private static readonly int IceAmount = Shader.PropertyToID("_IceAmount");
    private static readonly int IceColor = Shader.PropertyToID("_IceColor");
    private static readonly int FrostColor = Shader.PropertyToID("_FrostColor");
    private static readonly int FrostStrength = Shader.PropertyToID("_FrostStrength");
    private static readonly int Opacity = Shader.PropertyToID("_Opacity");
    private static readonly int Thickness = Shader.PropertyToID("_Thickness");
    private static readonly int Smoothness = Shader.PropertyToID("_Smoothness");
    private static readonly int LightInfluence = Shader.PropertyToID("_LightInfluence");
    private static readonly int CrackStrength = Shader.PropertyToID("_CrackStrength");
    private static readonly int CrackScale = Shader.PropertyToID("_CrackScale");
    private static readonly int CrackWidth = Shader.PropertyToID("_CrackWidth");
    private static readonly int CrackColor = Shader.PropertyToID("_CrackColor");
    private static readonly int CrackGlow = Shader.PropertyToID("_CrackGlow");
    private static readonly int NoiseScale = Shader.PropertyToID("_NoiseScale");
    private static readonly int NoiseStrength = Shader.PropertyToID("_NoiseStrength");
    private static readonly int RimPower = Shader.PropertyToID("_RimPower");
    private static readonly int RimStrength = Shader.PropertyToID("_RimStrength");
    private static readonly int UseSphereMask = Shader.PropertyToID("_UseSphereMask");
    private static readonly int MaskCenter = Shader.PropertyToID("_MaskCenter");
    private static readonly int MaskRadius = Shader.PropertyToID("_MaskRadius");
    private static readonly int MaskFeather = Shader.PropertyToID("_MaskFeather");
    private static readonly int UseTextureMask = Shader.PropertyToID("_UseTextureMask");
    private static readonly int MaskTexture = Shader.PropertyToID("_MaskTex");

    [SerializeField] private IceEffectData effectData = new IceEffectData();
    [Tooltip("Leave empty to use the included ice material.")]
    [SerializeField] private Material iceMaterial;
    [Tooltip("Leave empty to discover mesh and skinned-mesh renderers below this object once.")]
    [SerializeField] private Renderer[] targetRenderers;
    [Tooltip("Optional sphere center, such as a hand bone. Empty means the whole model.")]
    [SerializeField] private Transform areaCenter;

    private enum AreaMode { Model, Anchor, Point }

    private IceEffectOverlay[] overlays;
    private MaterialPropertyBlock properties;
    private AreaMode areaMode;
    private Transform areaAnchor;
    private Vector3 localAreaPoint;
    private float amount;
    private float targetAmount;
    private float transitionStartAmount;
    private float transitionElapsed;
    private float transitionDuration;
    private float thawAt = float.PositiveInfinity;
    private bool appearanceDirty;

    public float Amount => amount;

    private void OnEnable()
    {
        if (Application.IsPlaying(gameObject) && effectData.freezeOnEnable) Freeze();
    }

    private void LateUpdate()
    {
        if (overlays == null) return;
        if (Application.IsPlaying(gameObject)) UpdateTransition();
        if (appearanceDirty) UpdateProperties();
        if (amount <= 0f) return;
        UpdateArea();
        if (amount <= 0f) return;
        for (int i = 0; i < overlays.Length; i++)
        {
            if (!overlays[i]) continue;
            overlays[i].Synchronize(effectData.thickness);
            overlays[i].SetProperties(properties);
            overlays[i].SetVisible(true);
        }
    }

    private void OnDisable()
    {
        ClearIce();
        ReleaseOverlays();
    }

    private void OnDestroy()
    {
        ReleaseOverlays();
    }

    private void OnValidate()
    {
        appearanceDirty = true;
    }

    [ContextMenu("Freeze")]
    public void Freeze()
    {
        ConfigureArea();
        BeginTransition(1f, effectData.freezeSeconds);
    }

    public void FreezeAt(Vector3 worldPosition)
    {
        areaMode = AreaMode.Point;
        areaAnchor = null;
        localAreaPoint = transform.InverseTransformPoint(worldPosition);
        BeginTransition(1f, effectData.freezeSeconds);
    }

    public void FreezeAt(Transform anchor)
    {
        if (!anchor)
        {
            Debug.LogError("FreezeAt requires an area anchor, such as a hand bone.", this);
            return;
        }
        areaMode = AreaMode.Anchor;
        areaAnchor = anchor;
        BeginTransition(1f, effectData.freezeSeconds);
    }

    [ContextMenu("Thaw")]
    public void Thaw()
    {
        BeginTransition(0f, effectData.thawSeconds);
    }

    [ContextMenu("Play Ice Pulse")]
    public void Play()
    {
        Freeze();
        ScheduleThaw();
    }

    public void PlayAt(Vector3 worldPosition)
    {
        FreezeAt(worldPosition);
        ScheduleThaw();
    }

    public void SetAmount(float value)
    {
        ConfigureArea();
        BeginTransition(Mathf.Clamp01(value), 0f);
    }

    [ContextMenu("Clear Ice")]
    public void ClearIce()
    {
        amount = 0f;
        targetAmount = 0f;
        transitionStartAmount = 0f;
        transitionElapsed = 0f;
        transitionDuration = 0f;
        thawAt = float.PositiveInfinity;
        areaAnchor = null;
        localAreaPoint = Vector3.zero;
        areaMode = AreaMode.Model;
        if (overlays == null) return;
        for (int i = 0; i < overlays.Length; i++)
            if (overlays[i]) overlays[i].SetVisible(false);
    }

    public void RefreshAppearance()
    {
        appearanceDirty = true;
        if (!Application.IsPlaying(gameObject)) ConfigureArea();
        if (overlays == null) return;
        UpdateProperties();
    }

    [ContextMenu("Rebuild Ice Renderers")]
    public void RebuildRenderers()
    {
        ReleaseOverlays();
        if (amount <= 0f || !EnsureOverlays()) return;
        UpdateProperties();
        UpdateVisibility();
    }

    private void ConfigureArea()
    {
        areaAnchor = areaCenter;
        areaMode = areaCenter ? AreaMode.Anchor : AreaMode.Model;
    }

    private void BeginTransition(float value, float duration)
    {
        if (!isActiveAndEnabled || !EnsureOverlays()) return;
        thawAt = float.PositiveInfinity;
        transitionStartAmount = amount;
        transitionElapsed = 0f;
        transitionDuration = Application.IsPlaying(gameObject) ? Mathf.Max(0f, duration) : 0f;
        targetAmount = value;
        if (transitionDuration <= 0f) amount = targetAmount;
        UpdateProperties();
        UpdateVisibility();
    }

    private void ScheduleThaw()
    {
        if (!Application.IsPlaying(gameObject)) return;
        thawAt = Time.time + transitionDuration + Mathf.Max(0f, effectData.holdSeconds);
    }

    private void UpdateTransition()
    {
        if (Time.time >= thawAt) Thaw();
        if (amount == targetAmount) return;
        transitionElapsed += Time.deltaTime;
        float progress = transitionDuration > 0f ? Mathf.Clamp01(transitionElapsed / transitionDuration) : 1f;
        amount = Mathf.Lerp(transitionStartAmount, targetAmount, Mathf.SmoothStep(0f, 1f, progress));
        properties.SetFloat(IceAmount, amount * Mathf.Clamp01(effectData.coverage));
        UpdateVisibility();
    }

    private void UpdateVisibility()
    {
        for (int i = 0; i < overlays.Length; i++)
            if (overlays[i]) overlays[i].SetVisible(amount > 0f);
    }

    private void UpdateProperties()
    {
        appearanceDirty = false;
        properties.SetFloat(IceAmount, amount * Mathf.Clamp01(effectData.coverage));
        properties.SetColor(IceColor, effectData.iceColor);
        properties.SetColor(FrostColor, effectData.frostColor);
        properties.SetFloat(FrostStrength, Mathf.Clamp01(effectData.frostStrength));
        properties.SetFloat(Opacity, Mathf.Clamp01(effectData.opacity));
        properties.SetFloat(Thickness, Mathf.Max(0f, effectData.thickness));
        properties.SetFloat(Smoothness, Mathf.Clamp01(effectData.smoothness));
        properties.SetFloat(LightInfluence, Mathf.Clamp01(effectData.lightInfluence));
        properties.SetFloat(CrackStrength, Mathf.Clamp01(effectData.crackStrength));
        properties.SetFloat(CrackScale, Mathf.Max(0.001f, effectData.cracksPerMetre));
        properties.SetFloat(CrackWidth, Mathf.Clamp(effectData.crackWidth, 0.001f, 0.2f));
        properties.SetColor(CrackColor, effectData.crackColor);
        properties.SetFloat(CrackGlow, Mathf.Max(0f, effectData.crackGlow));
        properties.SetFloat(NoiseScale, Mathf.Max(0.001f, effectData.noisePerMetre));
        properties.SetFloat(NoiseStrength, Mathf.Clamp01(effectData.noiseStrength));
        properties.SetFloat(RimPower, Mathf.Max(0.5f, effectData.rimPower));
        properties.SetFloat(RimStrength, Mathf.Max(0f, effectData.rimStrength));
        properties.SetTexture(MaskTexture, effectData.maskTexture ? effectData.maskTexture : Texture2D.whiteTexture);
        properties.SetFloat(UseTextureMask, effectData.maskTexture ? 1f : 0f);
        UpdateArea();
        for (int i = 0; i < overlays.Length; i++)
            if (overlays[i]) overlays[i].SetProperties(properties);
    }

    private void UpdateArea()
    {
        if (areaMode == AreaMode.Anchor && !areaAnchor)
        {
            ClearIce();
            return;
        }
        Vector3 center = areaMode == AreaMode.Anchor ? areaAnchor.position : transform.TransformPoint(localAreaPoint);
        properties.SetFloat(UseSphereMask, areaMode == AreaMode.Model ? 0f : 1f);
        properties.SetVector(MaskCenter, center);
        properties.SetFloat(MaskRadius, Mathf.Max(0.001f, effectData.radius));
        properties.SetFloat(MaskFeather, Mathf.Max(0f, effectData.feather));
    }

    private bool EnsureOverlays()
    {
        if (overlays != null) return overlays.Length > 0;
        if (!gameObject.scene.IsValid())
        {
            Debug.LogWarning("Preview IceEffect on a scene instance or an open prefab, not a prefab asset in the Project window.", this);
            return false;
        }
        Material material = iceMaterial ? iceMaterial : Resources.Load<Material>(DefaultMaterialResource);
        if (!material || !material.HasProperty(IceAmount))
        {
            Debug.LogError("IceEffect requires the supplied IceEffect material or a material using Spell/Ice Effect.", this);
            return false;
        }
        Renderer[] sources = targetRenderers != null && targetRenderers.Length > 0
            ? targetRenderers : GetComponentsInChildren<Renderer>(true);
        List<IceEffectOverlay> created = new List<IceEffectOverlay>(sources.Length);
        HashSet<Renderer> unique = new HashSet<Renderer>();
        for (int i = 0; i < sources.Length; i++)
        {
            Renderer source = sources[i];
            if (!source || source.GetComponent<IceEffectOverlay>() || !unique.Add(source)) continue;
            IceEffectOverlay overlay = IceEffectOverlay.Create(source, material);
            if (overlay) created.Add(overlay);
        }
        overlays = created.ToArray();
        properties = new MaterialPropertyBlock();
        if (overlays.Length == 0)
            Debug.LogError("IceEffect needs at least one MeshRenderer with a MeshFilter, or a SkinnedMeshRenderer.", this);
        return overlays.Length > 0;
    }

    private void ReleaseOverlays()
    {
        if (overlays == null) return;
        for (int i = 0; i < overlays.Length; i++)
        {
            if (!overlays[i]) continue;
            overlays[i].Release();
            GameObject overlayObject = overlays[i].gameObject;
            if (Application.IsPlaying(gameObject)) Destroy(overlayObject);
            else DestroyImmediate(overlayObject);
        }
        overlays = null;
        properties = null;
        appearanceDirty = false;
    }
}
