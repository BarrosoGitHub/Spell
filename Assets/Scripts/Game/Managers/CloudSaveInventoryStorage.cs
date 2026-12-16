using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Unity.Services.CloudSave;
using Unity.Services.CloudSave.Models.Data.Player;

public sealed class CloudSaveInventoryStorage : PlayerDataStorage<InventoryData>
{
    private const string DataKey = "inventory";

    public async Task<Dictionary<string, StanceProfile>> LoadStanceProfilesAsync()
    {
        const string key = "stanceProfiles";
        var items = await CloudSaveService.Instance.Data.Custom.LoadAsync("stanceRules", new HashSet<string> { key });
        if (!items.TryGetValue(key, out var item)) return null;

        return item.Value.GetAs<Dictionary<string, StanceProfile>>();
    }

    public override async Task<InventoryData> LoadAsync()
    {
        string playerId = GetAuthenticatedPlayerId();
        var items = await CloudSaveService.Instance.Data.Player.LoadAsync(
            new HashSet<string> { DataKey },
            new LoadOptions(new ProtectedReadAccessClassOptions())
        );
        if (playerId != GetAuthenticatedPlayerId())
            throw new InvalidOperationException("The signed-in player changed while loading inventory.");
        if (!items.TryGetValue(DataKey, out var item))
            return null;

        var inventory = item.Value.GetAs<JObject>();
        return new InventoryData(
            ReadCategory(inventory, "weapons"),
            ReadCategory(inventory, "stances"),
            ReadCategory(inventory, "skills")
        );
    }

    private static IEnumerable<string> ReadCategory(JObject inventory, string category)
    {
        if (inventory?[category] is not JArray items)
            throw new InvalidOperationException($"Expected an array at inventory.{category}.");

        foreach (JToken item in items)
        {
            if (item.Type != JTokenType.String)
                throw new InvalidOperationException($"Expected a string ID at inventory.{category}.");

            yield return (string)item;
        }
    }
}
