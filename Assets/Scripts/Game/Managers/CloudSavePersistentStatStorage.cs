using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.CloudSave;
using Unity.Services.CloudSave.Models.Data.Player;
using UnityEngine;

public sealed class CloudSavePersistentStatStorage : PlayerDataStorage<PersistentStat>
{
    private const string DataKey = "persistentStats";
    private const string BonusesKey = "persistentStatBonuses";

    public override async Task<PersistentStat> LoadAsync()
    {
        GetAuthenticatedPlayerId();

        var items = await CloudSaveService.Instance.Data.Player.LoadAsync(
            new HashSet<string> { DataKey, BonusesKey }, new LoadOptions(new ProtectedReadAccessClassOptions()));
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
        if (!items.TryGetValue(BonusesKey, out var bonusItem))
            throw new InvalidOperationException("Generate the protected persistentStatBonuses record in the cloud first.");
        var bonuses = bonusItem.Value.GetAs<Dictionary<string, float>>();
        if (bonuses == null || bonuses.Count != 13)
            throw new InvalidOperationException("Cloud persistent stat bonuses must contain numeric values.");
        foreach (float value in bonuses.Values)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
                throw new InvalidOperationException("Cloud persistent stat bonuses must be finite.");
        }

        PersistentStat stat = JsonUtility.FromJson<PersistentStat>(item.Value.GetAsString());
        stat.Name = "Persistent Stats";
        stat.Stats = bonusItem.Value.GetAs<Stats>();
        return stat;
    }

}
