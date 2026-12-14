using System;
using UnityEngine;

[CreateAssetMenu(fileName = "HandEffectProfile", menuName = "Effects/Hand Effect Profile")]
public sealed class HandEffectProfile : ScriptableObject
{
    private static readonly int IceAmountId = Shader.PropertyToID("_IceAmount");
    private static readonly int IceColorId = Shader.PropertyToID("_IceColor");
    private static readonly int FrostColorId = Shader.PropertyToID("_FrostColor");
    private static readonly int FrostStrengthId = Shader.PropertyToID("_FrostStrength");
    private static readonly int OpacityId = Shader.PropertyToID("_Opacity");
    private static readonly int ThicknessId = Shader.PropertyToID("_Thickness");
    private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
    private static readonly int LightInfluenceId = Shader.PropertyToID("_LightInfluence");
    private static readonly int CrackStrengthId = Shader.PropertyToID("_CrackStrength");
    private static readonly int CrackScaleId = Shader.PropertyToID("_CrackScale");
    private static readonly int CrackWidthId = Shader.PropertyToID("_CrackWidth");
    private static readonly int CrackColorId = Shader.PropertyToID("_CrackColor");
    private static readonly int CrackGlowId = Shader.PropertyToID("_CrackGlow");
    private static readonly int NoiseScaleId = Shader.PropertyToID("_NoiseScale");
    private static readonly int NoiseStrengthId = Shader.PropertyToID("_NoiseStrength");
    private static readonly int RimPowerId = Shader.PropertyToID("_RimPower");
    private static readonly int RimStrengthId = Shader.PropertyToID("_RimStrength");
    private static readonly int FacetStrengthId = Shader.PropertyToID("_FacetStrength");
    private static readonly int StylizeStrengthId = Shader.PropertyToID("_StylizeStrength");
    private static readonly int UseSphereMaskId = Shader.PropertyToID("_UseSphereMask");
    private static readonly int MaskCenterId = Shader.PropertyToID("_MaskCenter");
    private static readonly int MaskRadiusId = Shader.PropertyToID("_MaskRadius");
    private static readonly int MaskFeatherId = Shader.PropertyToID("_MaskFeather");
    private static readonly int UseTextureMaskId = Shader.PropertyToID("_UseTextureMask");
    private static readonly int MaskTextureId = Shader.PropertyToID("_MaskTex");

    [Header("Material")]
    [Tooltip("Leave empty to use the HandEffect fallback material (IceEffect).")]
    [SerializeField] private Material overlayMaterial;
    [Tooltip("When off, visual shader properties come directly from Overlay Material. Enable to override them from this profile.")]
    [SerializeField] private bool overrideMaterialProperties = true;

    [Header("Surface")]
    [Range(0f, 1f), SerializeField] private float coverage = 1f;
    [ColorUsage(true, true), SerializeField] private Color primaryColor = new Color(0.16f, 0.58f, 0.85f, 1f);
    [SerializeField] private Color secondaryColor = new Color(0.78f, 0.94f, 1f, 1f);
    [Range(0f, 1f), SerializeField] private float secondaryStrength = 0.65f;
    [Range(0f, 1f), SerializeField] private float opacity = 0.9f;
    [Tooltip("Visible shell thickness in world metres.")]
    [Range(0f, 0.05f), SerializeField] private float thickness = 0.005f;
    [Range(0f, 1f), SerializeField] private float smoothness = 0.85f;
    [Range(0f, 1f), SerializeField] private float lightInfluence = 0.45f;

    [Header("Cracks")]
    [Range(0f, 1f), SerializeField] private float crackStrength = 0.85f;
    [Min(0.001f), SerializeField] private float cracksPerMetre = 12f;
    [Range(0.001f, 0.2f), SerializeField] private float crackWidth = 0.025f;
    [ColorUsage(true, true), SerializeField] private Color crackColor = new Color(0.25f, 1.25f, 2f, 1f);
    [Range(0f, 10f), SerializeField] private float crackGlow = 2.2f;

    [Header("Breakup and Rim")]
    [Min(0.001f), SerializeField] private float noisePerMetre = 24f;
    [Range(0f, 1f), SerializeField] private float noiseStrength = 0.75f;
    [Range(0.5f, 8f), SerializeField] private float rimPower = 2.8f;
    [Range(0f, 3f), SerializeField] private float rimStrength = 0.55f;
    [Range(0f, 1f), SerializeField] private float facetStrength = 0.4f;
    [Range(0f, 1f), SerializeField] private float stylizeStrength = 0.6f;

    [Header("Area Mask")]
    [Tooltip("Optional UV mask: white applies the effect, black leaves surface unchanged.")]
    [SerializeField] private Texture2D maskTexture;
    [Min(0.001f), SerializeField] private float radius = 0.22f;
    [Min(0f), SerializeField] private float feather = 0.09f;

    [Header("Timing (seconds)")]
    [Min(0f), SerializeField] private float fadeInSeconds = 0.2f;
    [Min(0f), SerializeField] private float fadeOutSeconds = 0.5f;

    public event Action OnChanged;

    public Material OverlayMaterial => overlayMaterial;
    public float FadeInSeconds => Mathf.Max(0f, fadeInSeconds);
    public float FadeOutSeconds => Mathf.Max(0f, fadeOutSeconds);

    private void OnValidate()
    {
        OnChanged?.Invoke();
    }

    public bool SupportsOverlayMaterial(Material material)
    {
        return material != null && material.HasProperty(IceAmountId);
    }

    public float GetEffectiveAmount(float normalizedAmount)
    {
        float activeCoverage = overrideMaterialProperties ? Mathf.Clamp01(coverage) : 1f;
        return Mathf.Clamp01(normalizedAmount) * activeCoverage;
    }

    public float GetActiveThickness(Material resolvedMaterial)
    {
        if (overrideMaterialProperties)
        {
            return Mathf.Max(0f, thickness);
        }

        if (resolvedMaterial != null && resolvedMaterial.HasProperty(ThicknessId))
        {
            return Mathf.Max(0f, resolvedMaterial.GetFloat(ThicknessId));
        }

        return Mathf.Max(0f, thickness);
    }

    public void ApplySurfaceProperties(MaterialPropertyBlock properties, float normalizedAmount)
    {
        if (properties == null) return;

        properties.SetFloat(IceAmountId, GetEffectiveAmount(normalizedAmount));
        if (!overrideMaterialProperties) return;

        properties.SetColor(IceColorId, primaryColor);
        properties.SetColor(FrostColorId, secondaryColor);
        properties.SetFloat(FrostStrengthId, Mathf.Clamp01(secondaryStrength));
        properties.SetFloat(OpacityId, Mathf.Clamp01(opacity));
        properties.SetFloat(ThicknessId, Mathf.Max(0f, thickness));
        properties.SetFloat(SmoothnessId, Mathf.Clamp01(smoothness));
        properties.SetFloat(LightInfluenceId, Mathf.Clamp01(lightInfluence));
        properties.SetFloat(CrackStrengthId, Mathf.Clamp01(crackStrength));
        properties.SetFloat(CrackScaleId, Mathf.Max(0.001f, cracksPerMetre));
        properties.SetFloat(CrackWidthId, Mathf.Clamp(crackWidth, 0.001f, 0.2f));
        properties.SetColor(CrackColorId, crackColor);
        properties.SetFloat(CrackGlowId, Mathf.Max(0f, crackGlow));
        properties.SetFloat(NoiseScaleId, Mathf.Max(0.001f, noisePerMetre));
        properties.SetFloat(NoiseStrengthId, Mathf.Clamp01(noiseStrength));
        properties.SetFloat(RimPowerId, Mathf.Max(0.5f, rimPower));
        properties.SetFloat(RimStrengthId, Mathf.Max(0f, rimStrength));
        properties.SetFloat(FacetStrengthId, Mathf.Clamp01(facetStrength));
        properties.SetFloat(StylizeStrengthId, Mathf.Clamp01(stylizeStrength));
        properties.SetTexture(MaskTextureId, maskTexture ? maskTexture : Texture2D.whiteTexture);
        properties.SetFloat(UseTextureMaskId, maskTexture ? 1f : 0f);
    }

    public void ApplyAmount(MaterialPropertyBlock properties, float normalizedAmount)
    {
        if (properties == null) return;

        properties.SetFloat(IceAmountId, GetEffectiveAmount(normalizedAmount));
    }

    public void ApplyAreaMask(MaterialPropertyBlock properties, Vector3 worldCenter)
    {
        if (properties == null) return;

        properties.SetFloat(UseSphereMaskId, 1f);
        properties.SetVector(MaskCenterId, worldCenter);
        if (!overrideMaterialProperties) return;

        properties.SetFloat(MaskRadiusId, Mathf.Max(0.001f, radius));
        properties.SetFloat(MaskFeatherId, Mathf.Max(0f, feather));
    }
}
