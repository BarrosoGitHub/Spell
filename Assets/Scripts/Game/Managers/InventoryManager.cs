using System;
using UnityEngine;

[Serializable]
public sealed class InventoryManager
{
    [Serializable]
    private sealed class WeaponEntry
    {
        public string id = string.Empty;
        public Weapon prefab = null;
    }

    [Serializable]
    private sealed class SpellEntry
    {
        public string id = string.Empty;
        public Spell spell = null;
    }

    [SerializeField] private WeaponEntry[] weapons = Array.Empty<WeaponEntry>();
    [SerializeField] private Stance[] stances = Array.Empty<Stance>();
    [SerializeField] private SpellEntry[] spells = Array.Empty<SpellEntry>();

    private PlayerController player;
    private Stance selectedStance;

    public InventoryData Owned { get; private set; } = new InventoryData(
        new[] { "ice", "fire" }, new[] { "boxing" }, new[] { "iceSpike", "slow" }
    );

    public Stance EquippedStance => selectedStance;
    public bool IsLoaded { get; private set; }
    public event Action OnInventoryChanged;
    public event Action<Stance> OnStanceChanged;

    internal void Bind(PlayerController owner)
    {
        player = owner;
        ApplyStance();
    }

    internal void Load(InventoryData inventory)
    {
        Owned = inventory ?? throw new ArgumentNullException(nameof(inventory));
        IsLoaded = true;
        ApplyStance();
        OnInventoryChanged?.Invoke();
    }

    public Weapon GetOwnedWeapon(string id)
    {
        if (!Owned.HasWeapon(id)) return null;
        foreach (WeaponEntry entry in weapons)
            if (entry.id == id) return entry.prefab;

        return null;
    }

    public Spell GetOwnedSpell(string id)
    {
        if (!Owned.HasSpell(id)) return null;
        foreach (SpellEntry entry in spells)
            if (entry.id == id) return entry.spell;

        return null;
    }

    public bool TryEquipWeapon(string id)
    {
        Weapon weapon = GetOwnedWeapon(id);
        if (!weapon || !player || !player.TryGetComponent<CombatHandler>(out var combat)) return false;

        combat.EquipWeapon(weapon);
        return true;
    }

    public bool TryRegisterActiveSpell(string id)
    {
        if (!player || GetOwnedSpell(id) is not ActiveSpell spell) return false;

        player.AddActiveSpell(spell);
        return true;
    }

    public bool TryEquipStance(string id)
    {
        if (!Owned.HasStance(id)) return false;
        foreach (Stance stance in stances)
        {
            if (!stance || stance.Id != id) continue;

            SetStance(stance);
            return true;
        }

        return false;
    }

    private void ApplyStance()
    {
        if (selectedStance && TryEquipStance(selectedStance.Id)) return;
        if (TryEquipStance("boxing")) return;

        foreach (string id in Owned.Stances)
            if (TryEquipStance(id)) return;

        SetStance(null);
    }

    private void SetStance(Stance stance)
    {
        bool changed = selectedStance != stance;
        selectedStance = stance;
        if (player && player.entity != null)
            player.entity.SetStance(stance);
        if (changed) OnStanceChanged?.Invoke(stance);
    }
}
