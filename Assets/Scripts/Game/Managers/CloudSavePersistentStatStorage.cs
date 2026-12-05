using System.Collections.Generic;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Unity.Services.CloudCode;
using UnityEngine;

public sealed class CloudSavePersistentStatStorage : PlayerDataStorage<PersistentStat>
{
    public override async Task<PersistentStat> LoadAsync()
    {
        GetAuthenticatedPlayerId();

        // Load saved levels and the shared profile together, then derive the in-memory modifier.
        var response = await CloudCodeService.Instance.CallEndpointAsync<JToken>(
            "GetPersistentStats", new Dictionary<string, object>());
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.Log("[Cloud Stats] GetPersistentStats raw response:\n" +
            (response?.ToString(Formatting.Indented) ?? "null"), this);
#endif
        var snapshot = response as JObject;
        PersistentStat stat = PersistentStatSnapshot.Read(snapshot?["Levels"], snapshot?["Profile"]);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        string customId = snapshot["RulesCustomId"]?.ToString();
        Debug.Log($"[Cloud Stats] Loaded protected player key persistentStatLevel and shared profile {customId ?? "the cloud"}/persistentStatProfile (Private Game Data).\n" +
            "Computed bonuses (in memory): " + JsonConvert.SerializeObject(stat.Stats), this);
#endif
        return stat;
    }

}
