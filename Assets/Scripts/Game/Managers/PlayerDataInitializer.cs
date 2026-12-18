using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.CloudCode;

public sealed class PlayerDataInitializer
{
    public async Task InitializeAsync()
    {
        string playerId = PlayerAuthentication.RequirePlayerId("Sign in before initializing player data.");
        bool initialized = await CloudCodeService.Instance.CallEndpointAsync<bool>(
            "InitializePlayerData", new Dictionary<string, object>());
        if (!PlayerAuthentication.IsCurrentPlayer(playerId))
            throw new InvalidOperationException("The signed-in player changed while initializing player data.");
        if (!initialized)
            throw new InvalidOperationException("Cloud player data initialization was not confirmed.");
    }
}
