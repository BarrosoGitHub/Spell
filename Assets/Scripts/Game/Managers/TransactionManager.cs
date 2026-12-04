using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Unity.Services.Authentication;
using Unity.Services.CloudCode;
using Unity.Services.Core;
using UnityEngine;

public sealed class TransactionManager
{
    public async Task<PersistentStat> SubmitPersistentStatLevelUpAsync(string key)
    {
        TransactionValidation validation = await SubmitAsync(new TransactionContext
        {
            Type = "PersistentStat",
            Data = new Dictionary<string, object>
            {
                { "key", key }
            }
        });

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.Log("[Cloud Stats] ProcessTransaction response: " + JsonConvert.SerializeObject(validation));
#endif
        if (!validation.Validated)
            throw new InvalidOperationException("Level-up rejected: " + validation.Code);

        PersistentStat updated = JsonUtility.FromJson<PersistentStat>((string)validation.Data["LevelsJson"]);
        Stats bonuses = JsonConvert.DeserializeObject<Stats>((string)validation.Data["BonusesJson"]);
        if (updated == null || bonuses == null)
            throw new InvalidOperationException("The cloud response is missing persistent stat data.");

        updated.Name = "Persistent Stats";
        updated.Stats = bonuses;
        return updated;
    }

    private Task<TransactionValidation> SubmitAsync(TransactionContext context)
    {
        if (UnityServices.State != ServicesInitializationState.Initialized ||
            !AuthenticationService.Instance.IsSignedIn)
            throw new InvalidOperationException("Sign in before submitting transactions.");

        return CloudCodeService.Instance.CallEndpointAsync<TransactionValidation>(
            "ProcessTransaction", new Dictionary<string, object>
            {
                { "type", context.Type },
                { "data", context.Data }
            });
    }
}
