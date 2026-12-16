using System;
using System.Threading.Tasks;
using System.Collections.Generic;
using Unity.Services.Authentication;
using Unity.Services.Core;
using UnityEngine;

public sealed class InventoryManager : MonoBehaviour
{
    [SerializeField] private CloudSaveInventoryStorage storage;
    [SerializeField] private InventoryCatalog catalog = new();

    public event Action<InventoryData> OnInventoryChanged;

    private readonly Dictionary<string, Stance> configuredStances = new();
    private InventoryData owned = CreateDefaultInventory();
    private bool isLoaded;
    private bool isPending;

    internal string MissingInventoryPlayerId { get; private set; }
    public InventoryData Owned => owned;
    public bool IsLoaded => isLoaded;
    public bool IsPending => isPending;

    public void Initialize(CloudSaveInventoryStorage inventoryStorage, InventoryCatalog itemCatalog)
    {
        if (storage == null) storage = inventoryStorage;
        if (itemCatalog != null) catalog = itemCatalog;
    }

    public async Task LoadInventoryAsync()
    {
        if (storage == null)
            throw new InvalidOperationException("Assign CloudSaveInventoryStorage on InventoryManager.");

        string playerId = GetAuthenticatedPlayerId();
        MissingInventoryPlayerId = null;
        isPending = true;
        try
        {
            InventoryData loaded = await storage.LoadAsync();
            if (this == null || !isActiveAndEnabled || !IsSameSignedInPlayer(playerId)) return;
            if (loaded == null)
            {
                MissingInventoryPlayerId = playerId;
                Debug.LogWarning("Protected inventory is missing. Publish the updated InitializePlayerData in this environment.", this);
                return;
            }

            var profiles = await LoadProfilesAsync();
            if (this == null || !isActiveAndEnabled || !IsSameSignedInPlayer(playerId)) return;

            ConfigureStances(loaded, profiles);
            Load(loaded);
        }
        finally
        {
            isPending = false;
        }
    }

    internal void Load(InventoryData inventory)
    {
        owned = inventory ?? throw new ArgumentNullException(nameof(inventory));
        isLoaded = true;
        OnInventoryChanged?.Invoke(owned);
    }

    public bool HasWeapon(string id) => owned.HasWeapon(id);

    public bool HasStance(string id) => owned.HasStance(id);

    public bool HasSkill(string id) => owned.HasSkill(id);

    public Weapon GetOwnedWeapon(string id)
    {
        if (!owned.HasWeapon(id) || catalog == null) return null;

        return catalog.GetWeapon(id);
    }

    public Stance GetOwnedStance(string id)
    {
        if (!owned.HasStance(id) || catalog == null) return null;

        return configuredStances.TryGetValue(id, out Stance stance) ? stance : catalog.GetStance(id);
    }

    public Spell GetOwnedSkill(string id)
    {
        if (!owned.HasSkill(id) || catalog == null) return null;

        return catalog.GetSkill(id);
    }

    private async Task<Dictionary<string, StanceProfile>> LoadProfilesAsync()
    {
        try
        {
            return await storage.LoadStanceProfilesAsync();
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"Using local stance settings. Cloud Save stanceRules/stanceProfiles failed: {exception.Message}", this);
            return null;
        }
    }

    private void ConfigureStances(InventoryData inventory, Dictionary<string, StanceProfile> profiles)
    {
        ClearStances();
        if (profiles == null || catalog == null) return;

        foreach (string id in inventory.Stances)
        {
            Stance asset = catalog.GetStance(id);
            if (!asset || !profiles.TryGetValue(id, out StanceProfile profile)) continue;
            if (profile == null || !profile.IsValid())
            {
                Debug.LogWarning($"Invalid stance profile for {id}. Using local settings.", this);
                continue;
            }

            configuredStances.Add(id, asset.CreateConfiguredCopy(profile));
        }
    }

    private void OnDestroy() => ClearStances();

    private void ClearStances()
    {
        foreach (Stance stance in configuredStances.Values)
            Destroy(stance);

        configuredStances.Clear();
    }

    private static InventoryData CreateDefaultInventory()
    {
        return new InventoryData(
            new[] { "ice", "fire" },
            new[] { "boxing" },
            new[] { "iceSpike", "slow" }
        );
    }

    private static string GetAuthenticatedPlayerId()
    {
        if (UnityServices.State != ServicesInitializationState.Initialized ||
            !AuthenticationService.Instance.IsSignedIn)
            throw new InvalidOperationException("Sign in before loading inventory.");

        return AuthenticationService.Instance.PlayerId;
    }

    private static bool IsSameSignedInPlayer(string playerId)
    {
        return UnityServices.State == ServicesInitializationState.Initialized &&
            AuthenticationService.Instance.IsSignedIn &&
            AuthenticationService.Instance.PlayerId == playerId;
    }
}
