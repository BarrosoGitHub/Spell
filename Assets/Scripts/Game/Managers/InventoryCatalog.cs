using System;
using UnityEngine;
using UnityEngine.Serialization;

[Serializable]
public sealed class InventoryCatalog
{
    [Serializable]
    private sealed class WeaponEntry
    {
        public string id = string.Empty;
        public Weapon prefab = null;
    }

    [Serializable]
    private sealed class SkillEntry
    {
        public string id = string.Empty;
        [FormerlySerializedAs("spell")]
        public ControllerSpell skill = null;
    }

    [SerializeField] private WeaponEntry[] weapons = Array.Empty<WeaponEntry>();
    [SerializeField] private Stance[] stances = Array.Empty<Stance>();
    [FormerlySerializedAs("spells")]
    [SerializeField] private SkillEntry[] skills = Array.Empty<SkillEntry>();

    public Weapon GetWeapon(string id)
    {
        if (string.IsNullOrEmpty(id) || weapons == null) return null;

        foreach (WeaponEntry entry in weapons)
        {
            if (entry != null && entry.id == id) return entry.prefab;
        }

        return null;
    }

    public Stance GetStance(string id)
    {
        if (string.IsNullOrEmpty(id) || stances == null) return null;

        foreach (Stance stance in stances)
        {
            if (stance != null && stance.Id == id) return stance;
        }

        return null;
    }

    public ControllerSpell GetSkill(string id)
    {
        if (string.IsNullOrEmpty(id) || skills == null) return null;

        foreach (SkillEntry entry in skills)
        {
            if (entry != null && entry.id == id) return entry.skill;
        }

        return null;
    }
}
