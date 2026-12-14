using System;
using System.Collections.Generic;
using System.Linq;

public sealed class InventoryData
{
    public IReadOnlyList<string> Weapons { get; }
    public IReadOnlyList<string> Stances { get; }
    public IReadOnlyList<string> Spells { get; }

    public InventoryData(IEnumerable<string> weapons, IEnumerable<string> stances, IEnumerable<string> spells)
    {
        Weapons = ReadIds(weapons, "weapons");
        Stances = ReadIds(stances, "stances");
        Spells = ReadIds(spells, "spells");
    }

    public bool HasWeapon(string id) => Weapons.Contains(id);

    public bool HasStance(string id) => Stances.Contains(id);

    public bool HasSpell(string id) => Spells.Contains(id);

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
