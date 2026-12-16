using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using UnityEngine;

public sealed class EquippedManager : MonoBehaviour
{
    [SerializeField] private CloudSaveEquippedStorage storage;
    [SerializeField] private InventoryManager inventory;

    public event Action<EquippedData> OnEquippedChanged;
    public event Action<Weapon> OnWeaponChanged;
    public event Action<Stance> OnStanceChanged;
    public event Action<IReadOnlyList<Spell>> OnSkillsChanged;

    private readonly List<Spell> equippedSkills = new();
    private EquippedData equipped = EquippedData.CreateDefault();
    private Weapon equippedWeaponPrefab;
    private Stance equippedStance;
    private PlayerController player;
    private InventoryManager subscribedInventory;
    private Weapon appliedWeaponPrefab;
    private PlayerController appliedWeaponPlayer;
    private bool isLoaded;
    private bool isPending;
    private int stateVersion;
    private string missingEquippedPlayerId;

    public EquippedData Equipped => equipped;
    public Weapon EquippedWeaponPrefab => equippedWeaponPrefab;
    public Stance EquippedStance => equippedStance;
    public IReadOnlyList<Spell> EquippedSkills => equippedSkills;
    public bool IsLoaded => isLoaded;
    public bool IsPending => isPending;

    public bool CanEquipOffline => !isLoaded && !isPending && inventory != null &&
        !inventory.IsLoaded && !inventory.IsPending &&
        (UnityServices.State != ServicesInitializationState.Initialized ||
            !AuthenticationService.Instance.IsSignedIn ||
            (missingEquippedPlayerId != null && inventory.MissingInventoryPlayerId == missingEquippedPlayerId &&
                IsSameSignedInPlayer(missingEquippedPlayerId)));

    private void OnEnable()
    {
        SubscribeInventory();
        ApplyEquipped(notifyEquippedChanged: false);
    }

    private void OnDisable()
    {
        UnsubscribeInventory();
    }

    public void Initialize(CloudSaveEquippedStorage equippedStorage, InventoryManager inventoryManager)
    {
        if (storage == null) storage = equippedStorage;
        if (inventoryManager != null && inventory != inventoryManager)
        {
            UnsubscribeInventory();
            inventory = inventoryManager;
            if (isActiveAndEnabled) SubscribeInventory();
        }
    }

    public void Bind(PlayerController owner)
    {
        if (player != owner)
        {
            appliedWeaponPlayer = null;
            appliedWeaponPrefab = null;
        }

        player = owner;
        ApplyEquipped(notifyEquippedChanged: false);
    }

    public async Task InitializeAsync(PlayerController owner)
    {
        Bind(owner);
        await LoadEquippedAsync();
    }

    public async Task LoadEquippedAsync()
    {
        if (storage == null)
            throw new InvalidOperationException("Assign CloudSaveEquippedStorage on EquippedManager.");

        string playerId = GetAuthenticatedPlayerId();
        int version = stateVersion;
        missingEquippedPlayerId = null;
        EquippedData loaded = await storage.LoadAsync();
        if (this == null || !isActiveAndEnabled || stateVersion != version ||
            !IsSameSignedInPlayer(playerId)) return;

        if (loaded == null)
        {
            missingEquippedPlayerId = playerId;
            Debug.LogWarning("Protected equipped data is missing. Publish InitializePlayerData and SetEquipped, then restart.", this);
            return;
        }

        SetLocalEquipped(loaded, loadedFromCloud: true);
    }

    public bool TryEquipOffline(EquippedData next)
    {
        if (!CanEquipOffline || next == null || !CanEquipLoadout(next)) return false;

        SetLocalEquipped(next, loadedFromCloud: false);
        return true;
    }

    public Task<bool> SelectWeaponAsync(string id)
    {
        if (!IsValidOptionalOwnedWeapon(id)) return Task.FromResult(false);

        return SetEquippedAsync(equipped.WithWeapon(id));
    }

    public Task<bool> SelectStanceAsync(string id)
    {
        if (!IsValidOptionalOwnedStance(id)) return Task.FromResult(false);

        return SetEquippedAsync(equipped.WithStance(id));
    }

    public Task<bool> SelectSkillAsync(string id)
    {
        if (!IsValidOwnedSkill(id)) return Task.FromResult(false);
        if (equipped.HasSkill(id))
        {
            ApplyEquipped(notifyEquippedChanged: false);
            return Task.FromResult(true);
        }

        var nextSkills = new List<string>(equipped.Skills.Count + 1);
        for (int i = 0; i < equipped.Skills.Count; i++)
            nextSkills.Add(equipped.Skills[i]);

        nextSkills.Add(id);
        return SetEquippedAsync(equipped.WithSkills(nextSkills));
    }

    public Task<bool> DeselectSkillAsync(string id)
    {
        if (string.IsNullOrEmpty(id) || !equipped.HasSkill(id)) return Task.FromResult(false);

        var nextSkills = new List<string>(equipped.Skills.Count);
        for (int i = 0; i < equipped.Skills.Count; i++)
        {
            if (equipped.Skills[i] != id) nextSkills.Add(equipped.Skills[i]);
        }

        return SetEquippedAsync(equipped.WithSkills(nextSkills));
    }

    public Task<bool> ToggleSkillAsync(string id)
    {
        return equipped.HasSkill(id) ? DeselectSkillAsync(id) : SelectSkillAsync(id);
    }

    public Task<bool> SetSkillsAsync(IEnumerable<string> skillIds)
    {
        if (skillIds == null) return Task.FromResult(false);

        try
        {
            return SetEquippedAsync(equipped.WithSkills(skillIds));
        }
        catch (InvalidOperationException)
        {
            return Task.FromResult(false);
        }
    }

    public Task<bool> SetEquippedAsync(string weaponId, string stanceId, IEnumerable<string> skillIds)
    {
        if (skillIds == null) return Task.FromResult(false);

        try
        {
            return SetEquippedAsync(new EquippedData(weaponId, stanceId, skillIds));
        }
        catch (InvalidOperationException)
        {
            return Task.FromResult(false);
        }
    }

    public async Task<bool> SetEquippedAsync(EquippedData next)
    {
        if (next == null || isPending || storage == null || !CanEquipLoadout(next))
            return false;

        if (missingEquippedPlayerId != null || inventory.MissingInventoryPlayerId != null)
            return false;

        if (isLoaded && equipped.Matches(next))
        {
            ApplyEquipped(notifyEquippedChanged: false);
            return true;
        }

        string playerId = GetAuthenticatedPlayerId();
        isPending = true;
        try
        {
            EquippedSaveResult result = await storage.SaveAsync(next);
            if (this == null || !isActiveAndEnabled || !IsSameSignedInPlayer(playerId))
                return false;

            if (!result.Validated)
            {
                if (result.Equipped != null)
                    SetLocalEquipped(result.Equipped, loadedFromCloud: true);

                Debug.LogWarning($"Equipped update rejected: {result.Code}", this);
                return false;
            }

            SetLocalEquipped(result.Equipped ?? next, loadedFromCloud: true);
            return true;
        }
        finally
        {
            isPending = false;
        }
    }

    private void SubscribeInventory()
    {
        if (inventory == null || subscribedInventory == inventory) return;

        UnsubscribeInventory();
        subscribedInventory = inventory;
        subscribedInventory.OnInventoryChanged += HandleInventoryChanged;
    }

    private void UnsubscribeInventory()
    {
        if (subscribedInventory == null) return;

        subscribedInventory.OnInventoryChanged -= HandleInventoryChanged;
        subscribedInventory = null;
    }

    private void HandleInventoryChanged(InventoryData owned)
    {
        ApplyEquipped(notifyEquippedChanged: false);
    }

    private void SetLocalEquipped(EquippedData next, bool loadedFromCloud)
    {
        stateVersion++;
        bool changed = !equipped.Matches(next);
        equipped = next;
        if (loadedFromCloud) isLoaded = true;
        ApplyEquipped(notifyEquippedChanged: changed);
    }

    private void ApplyEquipped(bool notifyEquippedChanged)
    {
        Weapon nextWeapon = inventory != null ? inventory.GetOwnedWeapon(equipped.Weapon) : null;
        Stance nextStance = inventory != null ? inventory.GetOwnedStance(equipped.Stance) : null;
        var nextSkills = ResolveSkills();

        bool weaponChanged = equippedWeaponPrefab != nextWeapon;
        bool stanceChanged = equippedStance != nextStance;
        bool skillsChanged = !AreSpellListsEqual(equippedSkills, nextSkills);

        equippedWeaponPrefab = nextWeapon;
        equippedStance = nextStance;
        equippedSkills.Clear();
        equippedSkills.AddRange(nextSkills);

        ApplyToPlayer(nextWeapon, nextStance, equippedSkills);

        if (weaponChanged) OnWeaponChanged?.Invoke(equippedWeaponPrefab);
        if (stanceChanged) OnStanceChanged?.Invoke(equippedStance);
        if (skillsChanged) OnSkillsChanged?.Invoke(equippedSkills);
        if (notifyEquippedChanged) OnEquippedChanged?.Invoke(equipped);
    }

    private List<Spell> ResolveSkills()
    {
        var resolved = new List<Spell>(equipped.Skills.Count);
        if (inventory == null) return resolved;

        for (int i = 0; i < equipped.Skills.Count; i++)
        {
            Spell skill = inventory.GetOwnedSkill(equipped.Skills[i]);
            if (skill != null && !resolved.Contains(skill))
                resolved.Add(skill);
        }

        return resolved;
    }

    private void ApplyToPlayer(Weapon weaponPrefab, Stance stance, IReadOnlyList<Spell> skills)
    {
        if (!player) return;

        if (player.TryGetComponent<CombatHandler>(out var combat))
        {
            bool needsWeaponSync = appliedWeaponPlayer != player ||
                appliedWeaponPrefab != weaponPrefab ||
                (weaponPrefab != null && combat.EquippedWeapon == null) ||
                (weaponPrefab == null && combat.EquippedWeapon != null);
            if (needsWeaponSync)
            {
                if (weaponPrefab != null)
                    combat.EquipWeapon(weaponPrefab);
                else
                    combat.UnequipWeapon();

                appliedWeaponPlayer = player;
                appliedWeaponPrefab = weaponPrefab;
            }
        }

        if (player.entity != null)
            EntityManager.Instance.AddStance(player, stance);

        player.SetSpells(skills);
    }

    private bool CanEquipLoadout(EquippedData loadout)
    {
        if (inventory == null) return false;
        if (!IsValidOptionalOwnedWeapon(loadout.Weapon)) return false;
        if (!IsValidOptionalOwnedStance(loadout.Stance)) return false;

        for (int i = 0; i < loadout.Skills.Count; i++)
        {
            if (!IsValidOwnedSkill(loadout.Skills[i])) return false;
        }

        return true;
    }

    private bool IsValidOptionalOwnedWeapon(string id)
    {
        if (id == null) return true;
        if (string.IsNullOrWhiteSpace(id) || id != id.Trim() || inventory == null) return false;

        return inventory.GetOwnedWeapon(id) != null;
    }

    private bool IsValidOptionalOwnedStance(string id)
    {
        if (id == null) return true;
        if (string.IsNullOrWhiteSpace(id) || id != id.Trim() || inventory == null) return false;

        return inventory.GetOwnedStance(id) != null;
    }

    private bool IsValidOwnedSkill(string id)
    {
        if (string.IsNullOrWhiteSpace(id) || id != id.Trim() || inventory == null) return false;

        return inventory.GetOwnedSkill(id) != null;
    }

    private static bool AreSpellListsEqual(IReadOnlyList<Spell> current, IReadOnlyList<Spell> next)
    {
        if (current.Count != next.Count) return false;

        for (int i = 0; i < current.Count; i++)
        {
            if (current[i] != next[i]) return false;
        }

        return true;
    }

    private static string GetAuthenticatedPlayerId()
    {
        if (UnityServices.State != ServicesInitializationState.Initialized ||
            !AuthenticationService.Instance.IsSignedIn)
            throw new InvalidOperationException("Sign in before updating equipped items.");

        return AuthenticationService.Instance.PlayerId;
    }

    private static bool IsSameSignedInPlayer(string playerId)
    {
        return UnityServices.State == ServicesInitializationState.Initialized &&
            AuthenticationService.Instance.IsSignedIn &&
            AuthenticationService.Instance.PlayerId == playerId;
    }
}
