using System;
using System.Collections.Generic;
using UnityEngine;

public class Entity
{
    public Stats stats { get; private set; }
    private readonly StatProfile statProfile;
    private readonly List<StatModifier> statModifiers = new List<StatModifier>();

    public event Action<float> OnHealthChanged;
    public event Action OnEntityDied;
    public event Action OnStatsChanged;

    public float CurrentHealth { get; private set; }
    public int Level { get; private set; } = 1;
    public float CurrentExperience { get; private set; }
    public float LevelUpExperience => Level * 2f;

    public Entity(StatProfile controllerStats = null)
    {
        if (controllerStats == null)
            throw new ArgumentNullException(nameof(controllerStats), "Assign a ControllerStats asset before creating an Entity.");

        this.statProfile = controllerStats;
    
        UpdateStats();
        RestoreHealth();
    }
    public float AddHealth(float amount)
    {
        float previousHealth = CurrentHealth;
        CurrentHealth = Mathf.Clamp(CurrentHealth + amount, 0f, Mathf.Max(0f, stats.MaxHealth));
        if (CurrentHealth <= 0f && previousHealth > 0f)
            OnEntityDied?.Invoke();
        if (previousHealth != CurrentHealth)
            OnHealthChanged?.Invoke(CurrentHealth);
        return CurrentHealth;
    }

    public void RestoreHealth() => AddHealth(stats.MaxHealth - CurrentHealth);

    public bool AddExperience(float amount)
    {
        if (amount <= 0f) return false;
        CurrentExperience += amount;
        if (CurrentExperience < LevelUpExperience) return false;
        SetLevel(Level + 1);
        return true;
    }

    public void SetLevel(int level)
    {
        Level = Mathf.Max(1, level);
        CurrentExperience = 0f;
        UpdateStats();
    }

    public void ResetLevel() => SetLevel(1);

    

    public void AddStatModifier(StatModifier modifier)
    {
        if (modifier == null) return;
        if (!statModifiers.Contains(modifier))
            statModifiers.Add(modifier);
        UpdateStats();
    }

    public void RemoveStatModifier(StatModifier modifier)
    {
        if (statModifiers.Remove(modifier)) UpdateStats();
    }

    public Stance EquippedStance { get; private set; }

    internal void SetStance(Stance stance)
    {
        if (EquippedStance == stance) return;

        float previousMax = stats.MaxHealth;
        EquippedStance = stance;
        UpdateStats();

        // Preserve the health fraction when switching styles, including at zero health.
        if (previousMax > 0f && stats.MaxHealth != previousMax)
            AddHealth(CurrentHealth / previousMax * stats.MaxHealth - CurrentHealth);
    }

    public (Stats Base, Stats WithPermanent, Stats BeforeStance) GetStatBreakdown()
    {
        Stats baseline = GetLevelStats();
        Stats permanent = baseline;
        foreach (StatModifier modifier in statModifiers)
        {
            if (modifier is PersistentStat)
                permanent = permanent.Add(modifier.Stats);
        }

        return (baseline, permanent, ApplyModifiers(baseline));
    }

    private Stats GetLevelStats() => statProfile.CreateBaseStats().Add(statProfile.GetBonus(Level));

    private Stats ApplyModifiers(Stats total)
    {
        foreach (StatModifier modifier in statModifiers)
            total = total.Add(modifier.Stats);

        return total;
    }

    private void UpdateStats()
    {
        Stats total = ApplyModifiers(GetLevelStats());
        stats = EquippedStance ? EquippedStance.Apply(total) : total;
        OnStatsChanged?.Invoke();
    }
}
