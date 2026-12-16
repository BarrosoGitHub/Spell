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
        Skills = ReadSkillIds(skills);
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
        if (string.IsNullOrWhiteSpace(id) || id != id.Trim())
            throw new InvalidOperationException($"Invalid ID in equipped.{field}.");

        return id;
    }

    private static IReadOnlyList<string> ReadSkillIds(IEnumerable<string> items)
    {
        if (items == null)
            throw new InvalidOperationException("Missing equipped.skills.");

        var ids = new List<string>();
        var unique = new HashSet<string>(StringComparer.Ordinal);
        foreach (string id in items)
        {
            if (string.IsNullOrWhiteSpace(id) || id != id.Trim() || !unique.Add(id))
                throw new InvalidOperationException("Invalid or duplicate ID in equipped.skills.");

            ids.Add(id);
        }

        return ids.AsReadOnly();
    }
}
