using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.CloudCode;
using Unity.Services.Core;

public sealed class PlayerDataInitializer
{
    public async Task InitializeAsync()
    {
        if (UnityServices.State != ServicesInitializationState.Initialized ||
            !AuthenticationService.Instance.IsSignedIn)
            throw new InvalidOperationException("Sign in before initializing player data.");

        string playerId = AuthenticationService.Instance.PlayerId;
        bool initialized = await CloudCodeService.Instance.CallEndpointAsync<bool>(
            "InitializePlayerData", new Dictionary<string, object>());
        if (!AuthenticationService.Instance.IsSignedIn || AuthenticationService.Instance.PlayerId != playerId)
            throw new InvalidOperationException("The signed-in player changed while initializing player data.");
        if (!initialized)
            throw new InvalidOperationException("Cloud player data initialization was not confirmed.");
    }
}
