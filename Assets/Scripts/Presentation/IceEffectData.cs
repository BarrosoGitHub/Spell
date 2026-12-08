using System;
using UnityEngine;

[Serializable]
public sealed class IceEffectData
{
    [Header("Ice")]
    [Range(0f, 1f)] public float coverage = 1f;
    [ColorUsage(true, true)] public Color iceColor = new Color(0.16f, 0.58f, 0.85f, 1f);
    public Color frostColor = new Color(0.78f, 0.94f, 1f, 1f);
    [Range(0f, 1f)] public float opacity = 0.85f;
    [Range(0f, 1f)] public float frostStrength = 0.65f;
    [Tooltip("Visible shell thickness in world metres. Does not change collision.")]
    [Range(0f, 0.05f)] public float thickness = 0.003f;
    [Range(0f, 1f)] public float smoothness = 0.8f;
    [Range(0f, 1f)] public float lightInfluence = 0.5f;

    [Header("Cracks")]
    [Range(0f, 1f)] public float crackStrength = 0.8f;
    [Min(0.001f)] public float cracksPerMetre = 8f;
    [Range(0.001f, 0.2f)] public float crackWidth = 0.025f;
    [ColorUsage(true, true)] public Color crackColor = new Color(0.2f, 1.1f, 1.8f, 1f);
    [Range(0f, 10f)] public float crackGlow = 1.5f;

    [Header("Frost breakup and rim")]
    [Min(0.001f)] public float noisePerMetre = 20f;
    [Range(0f, 1f)] public float noiseStrength = 0.75f;
    [Range(0.5f, 8f)] public float rimPower = 3f;
    [Range(0f, 3f)] public float rimStrength = 0.4f;
    [Range(0f, 1f)] public float facetStrength = 0.35f;
    [Range(0f, 1f)] public float stylizeStrength = 0.5f;

    [Header("Area")]
    [Tooltip("Optional UV mask: white freezes, black remains unchanged.")]
    public Texture2D maskTexture;
    [Tooltip("Radius in world metres when an area center or hit point is supplied.")]
    [Min(0.001f)] public float radius = 0.25f;
    [Tooltip("Soft edge width in world metres, measured inside the radius.")]
    [Min(0f)] public float feather = 0.08f;

    [Header("Timing (scaled seconds)")]
    [Min(0f)] public float freezeSeconds = 0.25f;
    [Min(0f)] public float thawSeconds = 0.5f;
    [Min(0f)] public float holdSeconds = 0.6f;
    public bool freezeOnEnable;
}
