using UnityEngine;

[System.Serializable]
public sealed class StanceProfile
{
    public float maxHealth = 1f;
    public float damage = 1f;
    public float attackSpeed = 1f;
    public float movementSpeed = 1f;
    public float defense = 1f;
    public float criticalChance = 1f;
    public float criticalDamage = 1f;
    public float multishotChance = 1f;
    public float multishotBonus;
    public float range = 1f;

    public bool IsValid()
    {
        return maxHealth >= 0.01f && attackSpeed >= 0.01f &&
            Valid(maxHealth) && Valid(damage) && Valid(attackSpeed) && Valid(movementSpeed) &&
            Valid(defense) && Valid(criticalChance) && Valid(criticalDamage) &&
            Valid(multishotChance) && Valid(multishotBonus) && Valid(range);
    }

    private static bool Valid(float value) => value >= 0f && !float.IsInfinity(value);
}

[CreateAssetMenu(fileName = "Stance", menuName = "Combat/Stance")]
public sealed class Stance : ScriptableObject
{
    [SerializeField] private Sprite icon;

    public Sprite Icon => icon;

    [Tooltip("Stable ID used by the account inventory.")]
    [SerializeField] private string id;

    [Header("Stat multipliers (1 = unchanged)")]
    [SerializeField, Min(0.01f)] private float maxHealth = 1f;
    [SerializeField, Min(0f)] private float damage = 1f;
    [SerializeField, Min(0.01f)] private float attackSpeed = 1f;
    [SerializeField, Min(0f)] private float movementSpeed = 1f;
    [SerializeField, Min(0f)] private float defense = 1f;
    [SerializeField, Min(0f)] private float criticalChance = 1f;
    [SerializeField, Min(0f)] private float criticalDamage = 1f;
    [SerializeField, Min(0f)] private float multishotChance = 1f;
    [SerializeField, Min(0f)] private float range = 1f;

    [Header("Additive bonuses")]
    [Tooltip("Percentage points added after the multishot multiplier.")]
    [SerializeField, Min(0f)] private float multishotBonus;

    public string Id => id;

    internal Stance CreateConfiguredCopy(StanceProfile profile)
    {
        Stance copy = Instantiate(this);
        copy.maxHealth = profile.maxHealth;
        copy.damage = profile.damage;
        copy.attackSpeed = profile.attackSpeed;
        copy.movementSpeed = profile.movementSpeed;
        copy.defense = profile.defense;
        copy.criticalChance = profile.criticalChance;
        copy.criticalDamage = profile.criticalDamage;
        copy.multishotChance = profile.multishotChance;
        copy.multishotBonus = profile.multishotBonus;
        copy.range = profile.range;
        return copy;
    }

    public Stats Apply(Stats total)
    {
        // Scale the combined values once. Existing percentage bonuses still apply normally.
        return new Stats(
            maxHealth: total.MaxHealth * maxHealth,
            baseDamage: total.BaseDamage * damage,
            attackSpeed: total.AttackSpeed * attackSpeed,
            movementSpeed: total.MovementSpeed * movementSpeed,
            defense: total.Defense * defense,
            criticalChance: total.CriticalChance * criticalChance,
            criticalDamage: total.CriticalDamage * criticalDamage,
            multishotChance: total.MultishotChance * multishotChance + multishotBonus,
            range: total.Range * range,
            maxHealthPerc: total.MaxHealthPerc,
            baseDamagePerc: total.BaseDamagePerc,
            attackSpeedPerc: total.AttackSpeedPerc,
            defensePerc: total.DefensePerc
        );
    }
}
