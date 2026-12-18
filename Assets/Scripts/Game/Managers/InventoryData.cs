using System.Collections.Generic;
using System.Linq;

public sealed class InventoryData
{
    public IReadOnlyList<string> Weapons { get; }
    public IReadOnlyList<string> Stances { get; }
    public IReadOnlyList<string> Skills { get; }

    public InventoryData(IEnumerable<string> weapons, IEnumerable<string> stances, IEnumerable<string> skills)
    {
        Weapons = ItemIds.ReadUnique(weapons, "inventory.weapons");
        Stances = ItemIds.ReadUnique(stances, "inventory.stances");
        Skills = ItemIds.ReadUnique(skills, "inventory.skills");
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
}
