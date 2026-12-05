using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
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

        if (validation.Data == null || !validation.Data.TryGetValue("Levels", out object levels) || levels == null ||
            !validation.Data.TryGetValue("Profile", out object profile) || profile == null)
            throw new InvalidOperationException("ProcessTransaction must return Levels and Profile objects. Republish the updated endpoint.");

        PersistentStat updated = PersistentStatSnapshot.Read(JToken.FromObject(levels), JToken.FromObject(profile));
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        Debug.Log("[Cloud Stats] Computed upgraded bonuses (in memory): " + JsonConvert.SerializeObject(updated.Stats));
#endif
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
