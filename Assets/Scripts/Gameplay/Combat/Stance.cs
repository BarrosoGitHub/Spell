using UnityEngine;

[CreateAssetMenu(fileName = "Stance", menuName = "Combat/Stance")]
public sealed class Stance : ScriptableObject
{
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

    public string Id => id;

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
            multishotChance: total.MultishotChance * multishotChance,
            range: total.Range * range,
            maxHealthPerc: total.MaxHealthPerc,
            baseDamagePerc: total.BaseDamagePerc,
            attackSpeedPerc: total.AttackSpeedPerc,
            defensePerc: total.DefensePerc
        );
    }
}
