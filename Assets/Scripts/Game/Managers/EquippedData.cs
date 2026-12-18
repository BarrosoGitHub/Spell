using System;
using System.Collections.Generic;
using System.Linq;

public sealed class EquippedData
{
    public string Weapon { get; }
    public string Stance { get; }
    public IReadOnlyList<string> Skills { get; }

    public EquippedData(string weapon, string stance, IEnumerable<string> skills)
    {
        Weapon = ReadOptionalId(weapon, "weapon");
        Stance = ReadOptionalId(stance, "stance");
        Skills = ItemIds.ReadUnique(skills, "equipped.skills");
    }

    public static EquippedData CreateDefault()
    {
        return new EquippedData("ice", "boxing", new[] { "iceSpike", "slow" });
    }

    public bool HasSkill(string id)
    {
        return !string.IsNullOrEmpty(id) && Skills.Contains(id);
    }

    public EquippedData WithWeapon(string weaponId)
    {
        return new EquippedData(weaponId, Stance, Skills);
    }

    public EquippedData WithStance(string stanceId)
    {
        return new EquippedData(Weapon, stanceId, Skills);
    }

    public EquippedData WithSkills(IEnumerable<string> skillIds)
    {
        return new EquippedData(Weapon, Stance, skillIds);
    }

    public bool Matches(EquippedData other)
    {
        if (other == null) return false;
        if (!string.Equals(Weapon, other.Weapon, StringComparison.Ordinal)) return false;
        if (!string.Equals(Stance, other.Stance, StringComparison.Ordinal)) return false;
        if (Skills.Count != other.Skills.Count) return false;

        for (int i = 0; i < Skills.Count; i++)
        {
            if (!string.Equals(Skills[i], other.Skills[i], StringComparison.Ordinal))
                return false;
        }

        return true;
    }

    private static string ReadOptionalId(string id, string field)
    {
        if (id == null) return null;
        if (!ItemIds.IsValid(id))
            throw new InvalidOperationException($"Invalid ID in equipped.{field}.");

        return id;
    }
}
