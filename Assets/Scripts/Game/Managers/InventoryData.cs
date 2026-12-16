using System;
using System.Collections.Generic;
using System.Linq;

public sealed class InventoryData
{
    public IReadOnlyList<string> Weapons { get; }
    public IReadOnlyList<string> Stances { get; }
    public IReadOnlyList<string> Skills { get; }

    public InventoryData(IEnumerable<string> weapons, IEnumerable<string> stances, IEnumerable<string> skills)
    {
        Weapons = ReadIds(weapons, "weapons");
        Stances = ReadIds(stances, "stances");
        Skills = ReadIds(skills, "skills");
    }

    public bool HasWeapon(string id)
    {
        return !string.IsNullOrEmpty(id) && Weapons.Contains(id);
    }

    public bool HasStance(string id)
    {
        return !string.IsNullOrEmpty(id) && Stances.Contains(id);
    }

    public bool HasSkill(string id)
    {
        return !string.IsNullOrEmpty(id) && Skills.Contains(id);
    }

    private static IReadOnlyList<string> ReadIds(IEnumerable<string> items, string category)
    {
        if (items == null)
            throw new InvalidOperationException($"Missing inventory.{category}.");

        var ids = new List<string>();
        var unique = new HashSet<string>(StringComparer.Ordinal);
        foreach (string id in items)
        {
            if (string.IsNullOrWhiteSpace(id) || id != id.Trim() || !unique.Add(id))
                throw new InvalidOperationException($"Invalid or duplicate ID in inventory.{category}.");

            ids.Add(id);
        }

        return ids.AsReadOnly();
    }
}
