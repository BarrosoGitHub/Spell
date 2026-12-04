using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Unity.Services.CloudCode;
using UnityEngine;

public sealed class CloudSavePersistentStatStorage : PlayerDataStorage<PersistentStat>
{
    public override async Task<PersistentStat> LoadAsync()
    {
        GetAuthenticatedPlayerId();

        // The server derives bonuses from player levels and the current global gains on each load.
        var snapshot = await CloudCodeService.Instance.CallEndpointAsync<Dictionary<string, string>>(
            "GetPersistentStats", new Dictionary<string, object>());
        if (snapshot == null || !snapshot.TryGetValue("LevelsJson", out string levelsJson) ||
            !snapshot.TryGetValue("BonusesJson", out string bonusesJson))
            throw new InvalidOperationException("The cloud response is missing persistent stat data.");

        // JsonUtility preserves the level model's private serialized fields.
        PersistentStat stat = JsonUtility.FromJson<PersistentStat>(levelsJson);
        Stats bonuses = JsonConvert.DeserializeObject<Stats>(bonusesJson);
        if (stat == null || bonuses == null)
            throw new InvalidOperationException("The cloud response contains invalid persistent stat data.");
        stat.Name = "Persistent Stats";
        stat.Stats = bonuses;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        snapshot.TryGetValue("RulesCustomId", out string customId);
        snapshot.TryGetValue("ProfileJson", out string profileJson);
        snapshot.TryGetValue("UpgradePricesJson", out string pricesJson);
        Debug.Log($"[Cloud Stats] GetPersistentStats loaded. Custom ID: {customId ?? "not returned; republish GetPersistentStats"} (Private)\n" +
            $"persistentStatProfile: {profileJson ?? "not returned; republish GetPersistentStats and check the profile key"}\n" +
            $"persistentStatUpgradePrices: {pricesJson ?? "not returned; check the prices key and republish GetPersistentStats"}\n" +
            $"Player levels: {levelsJson}\nComputed bonuses: {bonusesJson}", this);
#endif
        return stat;
    }

}
