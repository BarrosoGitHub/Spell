using System;
using System.Threading.Tasks;
using UnityEngine;

public sealed class PlayerPrefsPersistentStatStorage : PlayerDataStorage<PersistentStatData>
{
    [SerializeField] private string keyPrefix = "PersistentStats.";

    public override Task<PersistentStatData> LoadAsync(string playerId)
    {
        ValidatePlayerId(playerId);
        string json = PlayerPrefs.GetString(keyPrefix + playerId, string.Empty);
        PersistentStatData data = string.IsNullOrEmpty(json)
            ? new PersistentStatData()
            : JsonUtility.FromJson<PersistentStatData>(json);
        return Task.FromResult(data ?? new PersistentStatData());
    }

    private static void ValidatePlayerId(string playerId)
    {
        if (string.IsNullOrWhiteSpace(playerId))
            throw new ArgumentException("A player ID is required.", nameof(playerId));
    }
}
