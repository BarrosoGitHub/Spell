using System;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;

public sealed class PlayerAuthentication
{
    private readonly PlayerDataInitializer dataInitializer = new PlayerDataInitializer();
    private Task signInTask;
    private string initializedPlayerId;

    internal static bool HasSignedInPlayer => UnityServices.State == ServicesInitializationState.Initialized &&
        AuthenticationService.Instance.IsSignedIn;

    public bool IsSignedIn => HasSignedInPlayer;

    public string PlayerId => IsSignedIn ? AuthenticationService.Instance.PlayerId : null;

    internal static string RequirePlayerId(string errorMessage)
    {
        if (!HasSignedInPlayer) throw new InvalidOperationException(errorMessage);

        return AuthenticationService.Instance.PlayerId;
    }

    internal static bool IsCurrentPlayer(string playerId)
    {
        return HasSignedInPlayer && AuthenticationService.Instance.PlayerId == playerId;
    }

    public Task SignInAsync()
    {
        if (signInTask != null && !signInTask.IsCompleted)
            return signInTask;

        if (IsSignedIn && initializedPlayerId == PlayerId)
            return Task.CompletedTask;

        signInTask = SignInCoreAsync();
        return signInTask;
    }

    private async Task SignInCoreAsync()
    {
        await UnityServices.InitializeAsync();

        if (!AuthenticationService.Instance.IsSignedIn)
            await AuthenticationService.Instance.SignInAnonymouslyAsync();

        await dataInitializer.InitializeAsync();
        initializedPlayerId = PlayerId;
    }
}
