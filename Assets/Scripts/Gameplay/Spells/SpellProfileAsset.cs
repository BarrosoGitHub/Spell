using UnityEngine;

[System.Serializable]
public sealed class SpellProfileData
{
    public string id;
    [Tooltip("Fraction of attack damage: 0.1 means 10%.")]
    [Min(0f)] public float baseDamageMultiplier;
    [Tooltip("Added multiplier per level above level 1: 0.02 adds two percentage points.")]
    [Min(0f)] public float damageGainPerLevel;
    [Min(1)] public int maxLevel = 1;
}

[CreateAssetMenu(fileName = "SpellProfile", menuName = "Spells/Profile")]
public sealed class SpellProfileAsset : ScriptableObject
{
    [SerializeField] private Sprite icon;

    public Sprite Icon => icon;

    [SerializeField] private SpellProfileData data = new SpellProfileData();
    public SpellProfileData Data => data;
}
