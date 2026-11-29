using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.CloudSave;
using Unity.Services.CloudSave.Models.Data.Player;

public sealed class CloudSaveCurrencyStorage : PlayerDataStorage<CurrencyData>
{
    private const string DataKey = "currencies";

    public override async Task<CurrencyData> LoadAsync()
    {
        GetAuthenticatedPlayerId();

        var items = await CloudSaveService.Instance.Data.Player.LoadAsync(
            new HashSet<string> { DataKey }, new LoadOptions(new ProtectedReadAccessClassOptions()));
        if (!items.TryGetValue(DataKey, out var item))
            throw new InvalidOperationException("The protected Cloud Save currencies key is missing. Provision the player's balances first.");

        var balances = item.Value.GetAs<Dictionary<string, int>>();
        if (balances == null || !balances.TryGetValue("essence", out int essence) || essence < 0 ||
            !balances.TryGetValue("aether", out int aether) || aether < 0)
            throw new InvalidOperationException("Cloud currencies must contain non-negative integer essence and aether balances.");

        CurrencyData data = new CurrencyData();
        data.Essence.Balance = essence;
        data.Aether.Balance = aether;
        return data;
    }

}
