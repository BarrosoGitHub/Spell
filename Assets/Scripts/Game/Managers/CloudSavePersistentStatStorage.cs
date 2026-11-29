using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.CloudSave;
using Unity.Services.CloudSave.Models.Data.Player;
using Unity.Services.Core;
using UnityEngine;

public sealed class CloudSavePersistentStatStorage : PlayerDataStorage<PersistentStat>
{
    private const string DataKey = "persistentStats";

    public override async Task<PersistentStat> LoadAsync(string playerId)
    {
        ValidatePlayer(playerId);

        var items = await CloudSaveService.Instance.Data.Player.LoadAsync(
            new HashSet<string> { DataKey }, new LoadOptions(new ProtectedReadAccessClassOptions()));
        if (!items.TryGetValue(DataKey, out var item))
            throw new InvalidOperationException("The protected Cloud Save persistentStats key is missing. Provision the player first.");

        // JsonUtility preserves the data class's private serialized fields.
        var levels = item.Value.GetAs<Dictionary<string, int>>();
        if (levels == null)
            throw new InvalidOperationException("Cloud Save persistent stats must be an object of integer levels.");
        foreach (int level in levels.Values)
        {
            if (level < 0)
                throw new InvalidOperationException("Cloud Save persistent stat levels cannot be negative.");
        }
        return JsonUtility.FromJson<PersistentStat>(item.Value.GetAsString());
    }

    private static void ValidatePlayer(string playerId)
    {
        if (string.IsNullOrWhiteSpace(playerId))
            throw new ArgumentException("A player ID is required.", nameof(playerId));
        if (UnityServices.State != ServicesInitializationState.Initialized ||
            !AuthenticationService.Instance.IsSignedIn)
            throw new InvalidOperationException("Sign in before accessing Cloud Save persistent stats.");
        if (!string.Equals(playerId, AuthenticationService.Instance.PlayerId, StringComparison.Ordinal))
            throw new ArgumentException("The player ID must match the authenticated player.", nameof(playerId));
    }
}
