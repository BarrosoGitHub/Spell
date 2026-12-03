using System.Threading.Tasks;
using UnityEngine;

public sealed class PlayerPrefsPersistentStatStorage : PlayerDataStorage<PersistentStat>
{
    [SerializeField] private string keyPrefix = "PersistentStats.";

    public override Task<PersistentStat> LoadAsync()
    {
        string playerId = GetAuthenticatedPlayerId();
        string json = PlayerPrefs.GetString(keyPrefix + playerId, string.Empty);
        PersistentStat data = string.IsNullOrEmpty(json)
            ? new PersistentStat()
            : JsonUtility.FromJson<PersistentStat>(json);
        return Task.FromResult(data ?? new PersistentStat());
    }

}
