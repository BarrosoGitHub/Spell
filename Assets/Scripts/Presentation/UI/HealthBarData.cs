using System;
using UnityEngine;

[Serializable]
public sealed class HealthBarData
{
    [Header("Enemy Buffs")]
    public Sprite defaultBadge;
    [Min(1f)] public float badgeSize = 64f;
    [Min(0f)] public float badgeGap = 7f;
    [Min(1)] public int stackFontSize = 38;
    [Min(0f)] public float stackOutline = 4f;

    [Header("Delayed Catch-Up")]
    [Tooltip("Seconds to wait after the most recent damage hit before the trailing bar follows down.")]
    [Min(0f)] public float followDelaySeconds = 0.45f;

    [Tooltip("Normalized fill per second at which the trailing bar catches up.")]
    [Min(0.01f)] public float followSpeedPerSecond = 1.4f;

    [Header("Colors")]
    public Color backgroundColor = new Color(0.08f, 0.08f, 0.1f, 0.88f);
    public Color foregroundColor = new Color(0.86f, 0.18f, 0.18f, 1f);
    public Color trailingColor = new Color(1f, 0.88f, 0.35f, 0.95f);
}
