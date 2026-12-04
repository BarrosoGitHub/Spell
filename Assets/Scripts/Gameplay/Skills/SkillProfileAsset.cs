using UnityEngine;

[System.Serializable]
public sealed class SkillProfileData
{
    public string id;
    [Tooltip("Fraction of attack damage: 0.1 means 10%.")]
    [Min(0f)] public float baseDamageMultiplier;
    [Tooltip("Added multiplier per level above level 1: 0.02 adds two percentage points.")]
    [Min(0f)] public float damageGainPerLevel;
    [Min(1)] public int maxLevel = 1;
}

[CreateAssetMenu(fileName = "SkillProfile", menuName = "Skills/Profile")]
public sealed class SkillProfileAsset : ScriptableObject
{
    [SerializeField] private SkillProfileData data = new SkillProfileData();
    public SkillProfileData Data => data;
}
