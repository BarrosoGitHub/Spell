using System;
using UnityEngine;

public enum PersistentStatType
{
    MaxHealth,
    BaseDamage,
    AttackSpeed,
    MovementSpeed,
    Defense,
    CriticalChance,
    CriticalDamage,
    MultishotChance,
    Range,
    MaxHealthPercentage,
    BaseDamagePercentage,
    AttackSpeedPercentage,
    DefensePercentage
}

[Serializable]
public sealed class PersistentStat : StatModifier
{
    [SerializeField] private int maxHealth;
    [SerializeField] private int baseDamage;
    [SerializeField] private int attackSpeed;
    [SerializeField] private int movementSpeed;
    [SerializeField] private int defense;
    [SerializeField] private int criticalChance;
    [SerializeField] private int criticalDamage;
    [SerializeField] private int multishotChance;
    [SerializeField] private int range;
    [SerializeField] private int maxHealthPercentage;
    [SerializeField] private int baseDamagePercentage;
    [SerializeField] private int attackSpeedPercentage;
    [SerializeField] private int defensePercentage;

    public int MaxHealth => maxHealth;
    public int BaseDamage => baseDamage;
    public int AttackSpeed => attackSpeed;
    public int MovementSpeed => movementSpeed;
    public int Defense => defense;
    public int CriticalChance => criticalChance;
    public int CriticalDamage => criticalDamage;
    public int MultishotChance => multishotChance;
    public int Range => range;
    public int MaxHealthPercentage => maxHealthPercentage;
    public int BaseDamagePercentage => baseDamagePercentage;
    public int AttackSpeedPercentage => attackSpeedPercentage;
    public int DefensePercentage => defensePercentage;

}
